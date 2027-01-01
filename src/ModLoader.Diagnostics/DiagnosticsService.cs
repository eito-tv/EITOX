using System.Text.RegularExpressions;
using ModLoader.Backup;
using ModLoader.Core;
using ModLoader.Install;
using ModLoader.Library;
using ModLoader.Logging;
using ModLoader.Vpk;

namespace ModLoader.Diagnostics;

public enum Severity
{
    Info,
    Warning,
    Error,
}

/// <summary>What the check-up looks at, as the player would name it.</summary>
public enum HealthArea
{
    /// <summary>The files of the game EITOX works with.</summary>
    Game,

    /// <summary>The package of mods inside the game.</summary>
    Package,
    Mods,

    /// <summary>Changes left half done and EITOX's own notes.</summary>
    Changes,
    Computer,
    Crashes,
}

/// <summary>A finding. When <see cref="Repair"/> is set, <see cref="RequiresConfirmation"/> tells the UI whether to ask first.</summary>
public sealed record DiagnosticIssue(
    string Id,
    Severity Severity,
    string Title,
    string Detail,
    string? RepairLabel = null,
    Action? Repair = null,
    bool RequiresConfirmation = true,
    string? Confirmation = null)
{
    /// <summary>Taken from the first part of <see cref="Id"/>; a kind nobody placed counts against the game, never in silence.</summary>
    public HealthArea Area => Id.Split(':')[0] switch
    {
        "mount" => HealthArea.Package,
        "vpk" or "model" or "conflict" => HealthArea.Mods,
        "tx" or "tx-abandoned" or "records" or "library" => HealthArea.Changes,
        "env" => HealthArea.Computer,
        "crash" => HealthArea.Crashes,
        _ => HealthArea.Game,
    };

    /// <summary>
    /// «Arreglar todo» does it: it can be undone and takes nothing the player may have put. The rest is asked one by one.
    /// </summary>
    public bool IsEasy => Repair is not null && Severity is not Severity.Info && (!RequiresConfirmation || Id.StartsWith("tx:", StringComparison.Ordinal) || Id == "addonlist:orphans");
}

public sealed record DiagnosticReport(DateTimeOffset At, IReadOnlyList<DiagnosticIssue> Issues)
{
    public bool Healthy => Issues.All(i => i.Severity == Severity.Info);

    /// <summary><see cref="Severity.Info"/> when there is nothing to fix in the area.</summary>
    public Severity Worst(HealthArea area) => Issues.Where(i => i.Area == area).Select(i => i.Severity).DefaultIfEmpty(Severity.Info).Max();
}

/// <summary>Health checks over the game folder and ModLoader's own state, each with an optional, reversible repair.</summary>
public sealed partial class DiagnosticsService(
    GameInstallation game,
    InstallEngine engine,
    TransactionJournal journal,
    BackupStore backups,
    LibraryScanner scanner,
    IGameProcessMonitor monitor,
    IOperationLog log,
    LibraryStore? library = null)
{
    /// <param name="library">An already scanned library (avoids a second scan); scanned here when null.</param>
    public DiagnosticReport Run(IReadOnlyList<ModRecord>? library = null)
    {
        var issues = new List<DiagnosticIssue>();
        CheckDamagedRecords(issues);
        CheckInterrupted(issues);
        CheckAbandoned(issues);
        CheckGameInfo(issues);
        CheckAddonList(issues);
        CheckInfectedVision(issues);
        var mods = library ?? scanner.Scan(game);
        CheckVpks(issues, mods);
        CheckConflicts(issues, mods);
        CheckRejectedModels(issues, mods);
        CheckEnvironment(issues);
        issues.AddRange(CrashAnalyzer.Analyze(game));
        log.Info("diagnostics", $"Diagnóstico: {issues.Count(i => i.Severity == Severity.Error)} error(es), {issues.Count(i => i.Severity == Severity.Warning)} aviso(s).");
        return new DiagnosticReport(DateTimeOffset.Now, issues);
    }

    public void Repair(DiagnosticIssue issue, bool userConfirmed)
    {
        ArgumentNullException.ThrowIfNull(issue);
        if (issue.Repair is null)
        {
            throw new ModLoaderException(ErrorCode.Unsupported, "Este problema no tiene reparación automática.");
        }

        if (issue.RequiresConfirmation && !userConfirmed)
        {
            throw new ModLoaderException(ErrorCode.Cancelled, "La reparación requiere confirmación del usuario.");
        }

        issue.Repair();
        log.Info("repair", $"Reparado: {LogName(issue)}");
    }

    /// <summary>
    /// «Arreglar todo»: every <see cref="DiagnosticIssue.IsEasy"/>, looking again after each one because a repair can solve or
    /// uncover another. One that fails is left for the player, and the rest go on.
    /// </summary>
    /// <returns>How many were repaired.</returns>
    public int RepairEasy(Func<IReadOnlyList<ModRecord>> scan)
    {
        ArgumentNullException.ThrowIfNull(scan);
        var (tried, repaired) = (new HashSet<string>(StringComparer.Ordinal), 0);
        while (Run(scan()).Issues.FirstOrDefault(i => i.IsEasy && !tried.Contains(i.Id)) is { } issue)
        {
            tried.Add(issue.Id);
            try
            {
                Repair(issue, userConfirmed: true);
                repaired++;
            }
            catch (Exception ex) when (ex is ModLoaderException { Code: not ErrorCode.GameRunning } or IOException or UnauthorizedAccessException)
            {
                log.Error("repair", LogName(issue), ex);
            }
        }

        return repaired;
    }

    /// <summary>The log does not depend on the language EITOX is shown in.</summary>
    private static string LogName(DiagnosticIssue issue) => Lang.IsEnglish ? issue.Id : issue.Title;

    private void CheckInterrupted(List<DiagnosticIssue> issues)
    {
        foreach (var tx in journal.FindInterrupted())
        {
            issues.Add(new DiagnosticIssue(
                $"tx:{tx.Id}", Severity.Error, Lang.F($"Un cambio quedó a medias: {Lang.Show(tx.Name)}"),
                Lang.F($"Se detuvo en '{Lang.Show(tx.CurrentStep) ?? Lang.T("inicio")}' ({tx.StartedAt:g}). Al volver atrás, todo queda como estaba."),
                Lang.T("Volver atrás"), () => journal.Rollback(tx)));
        }
    }

    /// <summary>EITOX's own records damaged on disk (#26): an error while they block game operations, a warning for the favourites.</summary>
    private void CheckDamagedRecords(List<DiagnosticIssue> issues)
    {
        if (engine.DamagedRecords.Count > 0)
        {
            issues.Add(new DiagnosticIssue(
                "records:damaged", Severity.Error, Lang.T("EITOX perdió parte de sus notas"),
                Lang.F($"No se pudo leer {string.Join(", ", engine.DamagedRecords.Keys.Select(Path.GetFileName))} (copia en {string.Join(", ", engine.DamagedRecords.Values)}). ") +
                Lang.T("Hasta arreglarlo no puedes poner ni quitar mods. «Reconstruir registro» empieza esas notas de nuevo y reconoce tu paquete si lo hizo EITOX; ") +
                Lang.T("lo demás que puso EITOX sigue en su sitio."),
                Lang.T("Reconstruir registro"), engine.RebuildOwnership,
                Confirmation:
                    Lang.F($"Se empezarán de nuevo, vacíos: {string.Join(", ", engine.DamagedRecords.Keys.Select(Path.GetFileName))}. ") +
                    Lang.T("Solo se vuelve a registrar la carpeta del paquete Versus si lleva la marca de EITOX.\n\n") +
                    Lang.T("Los mods que EITOX copió como locales desde el Workshop pasarán a verse como ajenos (mods locales normales): ") +
                    Lang.T("para quitarlos habrá que desinstalarlos como cualquier mod local o borrarlos a mano, y su versión del Workshop no se volverá a activar sola. ") +
                    Lang.T("Los VPK instalados con EITOX se siguen pudiendo desinstalar.\n\n") +
                    Lang.F($"Las copias de los archivos dañados se conservan: {string.Join(", ", engine.DamagedRecords.Values)}.\n\n") +
                    Lang.T("Sin confirmar no se cambia nada. ¿Reconstruir el registro?")));
        }

        if (library?.DamagedCopy is { } copy)
        {
            issues.Add(new DiagnosticIssue("library:damaged", Severity.Warning, Lang.T("Se perdieron tus favoritos"),
                Lang.F($"El archivo estaba dañado (library.json) y empezamos uno nuevo. Hay una copia en {copy}.")));
        }
    }

    /// <summary>Operations that could not be rolled back (H-2): their files may be half restored; a baseline copy can put them back.</summary>
    private void CheckAbandoned(List<DiagnosticIssue> issues)
    {
        foreach (var tx in journal.FindRecentlyAbandoned())
        {
            var files = tx.Files.ToHashSet(StringComparer.OrdinalIgnoreCase);
            var baselines = backups.List().Where(s => s.IsBaseline && s.Entries.Any(e => files.Contains(e.OriginalPath))).ToList();
            issues.Add(new DiagnosticIssue(
                $"tx-abandoned:{tx.Id}", Severity.Warning, Lang.F($"No se pudo volver atrás: {Lang.Show(tx.Name)}"),
                Lang.F($"{Lang.Show(tx.AbandonReason)} ({tx.AbandonedAt:g}). Algunos archivos pueden haber quedado a medias."),
                baselines.Count == 0 ? null : Lang.T("Restaurar original"),
                baselines.Count == 0 ? null : () => baselines.ForEach(b => backups.Restore(b, files.Contains))));
        }
    }

    private void CheckGameInfo(List<DiagnosticIssue> issues)
    {
        GameInfoEditor editor;
        try
        {
            editor = GameInfoEditor.Load(game.GameInfoPath);
        }
        catch (Exception ex) when (ex is ModLoaderException or IOException)
        {
            var baseline = backups.List().FirstOrDefault(s => s.IsBaseline && s.Entries.Any(e => e.OriginalPath.Equals(Path.GetFullPath(game.GameInfoPath), StringComparison.OrdinalIgnoreCase)));
            issues.Add(new DiagnosticIssue("gameinfo:unreadable", Severity.Error, Lang.T("Un archivo del juego está dañado (gameinfo.txt)"), Lang.Show(ex.Message),
                baseline is null ? null : Lang.T("Restaurar original"), baseline is null ? null : () => backups.Restore(baseline, p => p.EndsWith("gameinfo.txt", StringComparison.OrdinalIgnoreCase))));
            return;
        }

        var state = engine.GetMountState();
        if (state.LinePresent && !state.FolderPresent)
        {
            issues.Add(new DiagnosticIssue("mount:line-without-folder", Severity.Error, Lang.T("El juego busca tus mods y no los encuentra"),
                Lang.F($"Falta la carpeta «{InstallEngine.MountFolderName}». Arréglalo y pon tus mods otra vez."), Lang.T("Arreglar"), engine.Unmount, RequiresConfirmation: false));
        }
        else if (!state.LinePresent && state.FolderPresent)
        {
            issues.Add(new DiagnosticIssue("mount:folder-without-line", Severity.Warning, Lang.T("Tus mods están, pero el juego no los usa"),
                Lang.T("Suele pasar cuando Steam actualiza o verifica el juego."), Lang.T("Usarlos otra vez"), engine.RepairMountMarks, RequiresConfirmation: false));
        }

        if (state.ModsGone)
        {
            issues.Add(new DiagnosticIssue("mount:mods-gone", Severity.Warning, Lang.T("El juego usa mods que ya borraste"),
                Lang.T("Su copia sigue dentro del juego. Quítala y pon los que quieras."), Lang.T("Quitarlos"), engine.Unmount,
                Confirmation: Lang.T("El juego dejará de usarlos. Tus otros mods no se tocan, y después puedes poner los que quieras.")));
        }

        if (state.MarksLost)
        {
            issues.Add(new DiagnosticIssue("mount:marks-lost", Severity.Warning, Lang.T("Otro programa tocó tu paquete de mods"),
                Lang.T("Borró las marcas con las que EITOX lo reconoce. El paquete sigue funcionando."),
                Lang.T("Arreglar"), engine.RepairMountMarks, RequiresConfirmation: false));
        }

        var audit = engine.AuditGameInfo();
        if (audit.HasModLoaderLeftovers)
        {
            issues.Add(new DiagnosticIssue("gameinfo:modloader-leftovers", Severity.Warning, Lang.T("Restos de una versión anterior de EITOX"),
                Lang.F($"{audit.Obsolete.Count} línea(s) en gameinfo.txt{(audit.LegacyFolderPresent ? Lang.F($" y la carpeta {InstallEngine.LegacyMountFolderName}") : string.Empty)}. No se usan: puedes limpiarlos."),
                Lang.T("Limpiar"), engine.CleanModLoaderLeftovers, RequiresConfirmation: false));
        }

        foreach (var dup in audit.DuplicatedValues)
        {
            issues.Add(new DiagnosticIssue($"gameinfo:duplicate:{dup}", Severity.Info, Lang.F($"Línea repetida en gameinfo.txt: '{dup}'"),
                Lang.T("No es de EITOX y no pasa nada: no hace falta tocarla.")));
        }

        foreach (var foreign in state.ForeignLines)
        {
            var folder = Path.Combine(game.Root, foreign.Value);
            var exists = Directory.Exists(folder);
            var value = foreign.Value;
            issues.Add(new DiagnosticIssue(
                $"gameinfo:foreign:{value}",
                exists ? Severity.Warning : Severity.Error,
                exists ? Lang.F($"Otro programa añadió la carpeta «{value}»") : Lang.F($"El juego busca una carpeta que no existe: «{value}»"),
                exists
                    ? Lang.T("No es de Valve ni de EITOX (está en gameinfo.txt). Si la pusiste tú, déjala.")
                    : Lang.T("Suele ser un resto de otro programa (está en gameinfo.txt)."),
                Lang.T("Quitar la línea (con respaldo)"),
                () => RemoveForeignLine(value)));
        }
    }

    private void RemoveForeignLine(string value)
    {
        engine.EnsureGameClosed();
        using var tx = journal.Begin($"Quitar la carpeta «{value}» de otro programa", [game.GameInfoPath], baseline: true);
        tx.Step("editar gameinfo.txt", () =>
        {
            var editor = GameInfoEditor.Load(game.GameInfoPath);
            if (editor.RemoveForeignPath(value))
            {
                AtomicFile.WriteAllText(game.GameInfoPath, editor.Serialize());
            }
        });
        tx.Commit();
    }

    /// <summary>
    /// The game's own evidence from the last session: "Error Vertex File for 'x.mdl' checksum A should be B" means the engine
    /// paired a mod's vertex file with a different (usually stock) model. Observed on VAC-secured servers, which keep the stock
    /// .mdl of some weapons (docs/hallazgos.md H14): those mods look broken in online Versus.
    /// </summary>
    private void CheckRejectedModels(List<DiagnosticIssue> issues, IReadOnlyList<ModRecord> mods)
    {
        if (!File.Exists(game.ConsoleLogPath))
        {
            return;
        }

        var models = File.ReadLines(game.ConsoleLogPath)
            .Select(l => VertexMismatchRegex().Match(l))
            .Where(m => m.Success)
            .Select(m => "models/" + m.Groups["mdl"].Value.Replace('\\', '/').ToLowerInvariant())
            .ToHashSet(StringComparer.Ordinal);
        if (models.Count == 0)
        {
            return;
        }

        var packaged = engine.GetMountState().ModIds.ToHashSet(StringComparer.Ordinal);
        foreach (var mod in mods.Where(m => (m.IsActive || packaged.Contains(m.Id)) && m.IsValid))
        {
            List<string> hit;
            try
            {
                var archive = VpkArchive.Open(mod.FullPath);
                hit = [.. models.Where(p => archive.Find(p) is not null)];
            }
            catch (Exception ex) when (ex is ModLoaderException or IOException)
            {
                continue;
            }

            if (hit.Count > 0)
            {
                issues.Add(new DiagnosticIssue($"model:rejected:{mod.Id}", Severity.Warning, Lang.F($"«{mod.DisplayTitle}» puede verse mal en Versus"),
                    Lang.F($"En tu última partida el servidor mezcló sus piezas con las originales ({string.Join(", ", hit.Select(Path.GetFileName))}). ") +
                    Lang.T("Pasa con algunas armas en servidores seguros (VAC). Si se ve mal, quítalo en «Mis mods».")));
            }
        }
    }

    [System.Text.RegularExpressions.GeneratedRegex(@"Error Vertex File for '(?<mdl>[^']+\.mdl)' checksum -?\d+ should be -?\d+")]
    private static partial System.Text.RegularExpressions.Regex VertexMismatchRegex();

    private static readonly string[] VisionTables =["infected.raw", "infected.pwl.raw", "ghost.raw", "ghost.pwl.raw"];

    /// <summary>
    /// The infected/ghost colour corrections renamed out of the way (".disabled", "_VISION_OFF"…), by another tool or by
    /// Herramientas → «Visión de infectado». Reported as information so the user knows, and only put back with confirmation.
    /// </summary>
    private void CheckInfectedVision(List<DiagnosticIssue> issues)
    {
        var dir = Path.Combine(game.GameDir, "materials", "correction");
        if (!Directory.Exists(dir))
        {
            return;
        }

        var renamed = VisionTables
            .Where(t => !File.Exists(Path.Combine(dir, t)))
            .Select(t => (Table: t, Moved: Directory.EnumerateFiles(dir, t + "*").FirstOrDefault(f => !f.Equals(Path.Combine(dir, t), StringComparison.OrdinalIgnoreCase))))
            .Where(x => x.Moved is not null)
            .ToList();
        if (renamed.Count == 0)
        {
            return;
        }

        issues.Add(new DiagnosticIssue("vision:disabled", Severity.Info, Lang.T("Quitaste el filtro naranja de los infectados"),
            Lang.F($"{string.Join(", ", renamed.Select(r => Path.GetFileName(r.Moved!)))}: estos archivos del juego están apartados. ") +
            Lang.T("Es lo normal si lo quitaste en «Autoexec». Aquí puedes devolverlo."),
            Lang.T("Restaurar archivos originales"), () =>
            {
                // Same journaled operation as Herramientas → Visión de infectado: verified copy first, reversible (A8).
                engine.EnsureGameClosed();
                new ModLoader.Config.InfectedVisionManager(game, journal, log).Restore();
            }));
    }

    private void CheckAddonList(List<DiagnosticIssue> issues)
    {
        var list = AddonListFile.Load(game.AddonListPath);
        var orphans = list.Entries.Where(e => !File.Exists(Path.Combine(game.AddonsDir, e.Key.Replace('\\', Path.DirectorySeparatorChar)))).Select(e => e.Key).ToList();
        if (orphans.Count == 0)
        {
            return;
        }

        issues.Add(new DiagnosticIssue("addonlist:orphans", Severity.Warning, Lang.F($"La lista de mods del juego nombra {orphans.Count} que ya no tienes"),
            Lang.T("No molesta, pero se puede limpiar (addonlist.txt): ") + string.Join(", ", orphans.Take(5)) + (orphans.Count > 5 ? "…" : string.Empty),
            Lang.T("Limpiar"), () =>
            {
                engine.EnsureGameClosed();
                using var tx = journal.Begin("Limpiar la lista de mods", [game.AddonListPath]);
                tx.Step("quitar huérfanas", () =>
                {
                    var current = AddonListFile.Load(game.AddonListPath);
                    foreach (var o in orphans)
                    {
                        current.Remove(o);
                    }

                    current.Save(game.AddonListPath);
                });
                tx.Commit();
            }, RequiresConfirmation: false));
    }

    /// <summary>Informational: enabled mods that replace the same game files (normal when stacking mods, but worth knowing).</summary>
    private static void CheckConflicts(List<DiagnosticIssue> issues, IReadOnlyList<ModRecord> mods)
    {
        var enabled = mods.Where(m => m.IsActive).ToList();
        var titles = enabled.ToDictionary(m => m.Id, m => m.DisplayTitle);
        foreach (var group in ConflictDetector.FindConflicts(enabled).GroupBy(c => string.Join("|", c.ModIds)))
        {
            var first = group.First();
            var names = string.Join(" ↔ ", first.ModIds.Select(id => titles.GetValueOrDefault(id, id)));
            var kinds = string.Join(", ", group.Select(c => c.Kind).Distinct());
            issues.Add(new DiagnosticIssue($"conflict:{group.Key}", Severity.Info, Lang.F($"Chocan entre sí: {names}"),
                Lang.F($"{group.Count()} archivo(s) en común ({kinds}), por ejemplo {first.InternalPath}. En el juego solo se verá uno.")));
        }
    }

    private static void CheckVpks(List<DiagnosticIssue> issues, IReadOnlyList<ModRecord> mods)
    {
        foreach (var bad in mods.Where(m => !m.IsValid))
        {
            issues.Add(new DiagnosticIssue($"vpk:invalid:{bad.Id}", Severity.Warning, Lang.F($"Mod dañado: {bad.DisplayTitle}"),
                bad.Source == ModSource.Workshop ? Lang.T("Su archivo llegó mal y el juego no lo usa. Cancela la suscripción en Steam y suscríbete otra vez.") : Lang.T("Su archivo está mal y el juego no lo usa. Bórralo y vuelve a bajarlo.")));
        }

        foreach (var dup in ConflictDetector.FindDuplicates(mods))
        {
            issues.Add(new DiagnosticIssue($"vpk:duplicate:{dup.Sha256[..12]}", Severity.Info, Lang.T("Tienes mods repetidos"), string.Join(", ", dup.ModIds.Select(id => mods.First(m => m.Id == id).DisplayTitle))));
        }
    }

    private void CheckEnvironment(List<DiagnosticIssue> issues)
    {
        if (monitor.IsGameRunning())
        {
            issues.Add(new DiagnosticIssue("env:running", Severity.Info, Lang.T("Left 4 Dead 2 está abierto"), Lang.T("Cierra el juego para poder cambiar cosas.")));
        }

        try
        {
            // Opening for write without writing proves permission and leaves the file (and its timestamp) untouched.
            using var probe = new FileStream(game.GameInfoPath, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            issues.Add(new DiagnosticIssue("env:readonly", Severity.Error, Lang.T("Windows no deja cambiar la carpeta del juego"),
                Lang.T("Abre EITOX con la misma cuenta que usas en Steam, o revisa los permisos de la carpeta.")));
        }

        var free = DiskSpace.AvailableFreeBytes(game.Root);
        if (free is null)
        {
            issues.Add(new DiagnosticIssue("env:space-unknown", Severity.Info, Lang.T("No sabemos cuánto espacio te queda"),
                Lang.T("Comprueba que el disco del juego tenga al menos 2 GB libres.")));
        }
        else if (free < 2L * 1024 * 1024 * 1024)
        {
            issues.Add(new DiagnosticIssue("env:space", Severity.Warning, Lang.T("Te queda poco espacio"), Lang.F($"Quedan {free / (1024 * 1024)} MB en el disco del juego.")));
        }
    }
}

/// <summary>Heuristic, read-only analysis of console.log and minidumps. Findings are hints, not proofs of cause.</summary>
public static partial class CrashAnalyzer
{
    private static readonly (Regex Pattern, string Hint)[] Signatures =
    [
        (HostError(), Lang.T("Error del servidor/partida (Host_Error): suele deberse a un mapa, script o mod incompatible.")),
        (EngineError(), Lang.T("Error del motor (Engine Error): revisa los mods activados más recientemente.")),
        (OutOfMemory(), Lang.T("Memoria agotada: demasiados mods pesados o texturas de alta resolución.")),
        (MissingModel(), Lang.T("Modelo o material ausente: algún mod depende de otro que no está instalado.")),
    ];

    /// <summary>Crash dumps older than this are history, not a current problem: they are not reported.</summary>
    public static readonly TimeSpan DumpAge = TimeSpan.FromDays(30);

    public static IReadOnlyList<DiagnosticIssue> Analyze(GameInstallation game, int maxLines = 20000, DateTime? nowUtc = null)
    {
        ArgumentNullException.ThrowIfNull(game);
        var since = (nowUtc ?? DateTime.UtcNow) - DumpAge;
        var issues = new List<DiagnosticIssue>();
        if (File.Exists(game.ConsoleLogPath))
        {
            var lines = ReadTail(game.ConsoleLogPath, maxLines);
            foreach (var (pattern, hint) in Signatures)
            {
                var hits = lines.Where(l => pattern.IsMatch(l)).ToList();
                if (hits.Count > 0)
                {
                    issues.Add(new DiagnosticIssue($"crash:{pattern}", Severity.Warning, hint, Lang.F($"console.log ({hits.Count} línea(s)). Última: {hits[^1].Trim()}")));
                }
            }
        }

        var dumps = new DirectoryInfo(game.Root).EnumerateFiles("*.mdmp").Where(f => f.LastWriteTimeUtc >= since).OrderByDescending(f => f.LastWriteTime).ToList();
        if (dumps.Count > 0)
        {
            issues.Add(new DiagnosticIssue($"crash:dump:{dumps[0].Name}", Severity.Warning, dumps.Count == 1 ? Lang.T("El juego se cerró solo") : Lang.F($"El juego se cerró solo {dumps.Count} veces"),
                Lang.F($"La última vez, el {dumps[0].LastWriteTime:d}. Si se repite, quita los últimos mods que pusiste.")));
        }

        return issues;
    }

    private static List<string> ReadTail(string path, int maxLines)
    {
        var queue = new Queue<string>();
        using var reader = new StreamReader(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite));
        while (reader.ReadLine() is { } line)
        {
            queue.Enqueue(line);
            if (queue.Count > maxLines)
            {
                queue.Dequeue();
            }
        }

        return [.. queue];
    }

    [GeneratedRegex(@"\bHost_Error\b", RegexOptions.IgnoreCase)]
    private static partial Regex HostError();

    [GeneratedRegex(@"\bEngine Error\b", RegexOptions.IgnoreCase)]
    private static partial Regex EngineError();

    [GeneratedRegex(@"out of memory|failed to allocate", RegexOptions.IgnoreCase)]
    private static partial Regex OutOfMemory();

    [GeneratedRegex(@"(?:Error loading model|Model .+ not found|Material .+ not found)", RegexOptions.IgnoreCase)]
    private static partial Regex MissingModel();
}
