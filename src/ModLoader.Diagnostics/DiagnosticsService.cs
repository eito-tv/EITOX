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

/// <summary>A finding. When <see cref="Repair"/> is set, <see cref="RequiresConfirmation"/> tells the UI whether to ask first.</summary>
public sealed record DiagnosticIssue(
    string Id,
    Severity Severity,
    string Title,
    string Detail,
    string? RepairLabel = null,
    Action? Repair = null,
    bool RequiresConfirmation = true,
    string? Confirmation = null);

public sealed record DiagnosticReport(DateTimeOffset At, IReadOnlyList<DiagnosticIssue> Issues)
{
    public bool Healthy => Issues.All(i => i.Severity == Severity.Info);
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
        log.Info("repair", $"Reparado: {issue.Title}");
    }

    private void CheckInterrupted(List<DiagnosticIssue> issues)
    {
        foreach (var tx in journal.FindInterrupted())
        {
            issues.Add(new DiagnosticIssue(
                $"tx:{tx.Id}", Severity.Error, $"Operación interrumpida: {tx.Name}",
                $"Se detuvo en '{tx.CurrentStep ?? "inicio"}' ({tx.StartedAt:g}). Revertirla devuelve los archivos al estado previo.",
                "Revertir", () => journal.Rollback(tx)));
        }
    }

    /// <summary>EITOX's own records damaged on disk (#26): an error while they block game operations, a warning for the favourites.</summary>
    private void CheckDamagedRecords(List<DiagnosticIssue> issues)
    {
        if (engine.DamagedRecords.Count > 0)
        {
            issues.Add(new DiagnosticIssue(
                "records:damaged", Severity.Error, "Registro de EITOX dañado",
                $"No se pudo leer {string.Join(", ", engine.DamagedRecords.Keys.Select(Path.GetFileName))} (copia en {string.Join(", ", engine.DamagedRecords.Values)}). " +
                "Hasta resolverlo no se instala, desinstala, monta ni desmonta nada. «Reconstruir registro» empieza esos archivos de nuevo y vuelve a registrar la carpeta del paquete Versus si lleva la marca de EITOX; " +
                "lo demás que instaló EITOX sigue en su sitio, pero deja de reconocerlo como suyo (una copia local ya no reactivará su versión del Workshop al quitarla).",
                "Reconstruir registro", engine.RebuildOwnership,
                Confirmation:
                    $"Se empezarán de nuevo, vacíos: {string.Join(", ", engine.DamagedRecords.Keys.Select(Path.GetFileName))}. " +
                    "Solo se vuelve a registrar la carpeta del paquete Versus si lleva la marca de EITOX.\n\n" +
                    "Los mods que EITOX copió como locales desde el Workshop pasarán a verse como ajenos (mods locales normales): " +
                    "para quitarlos habrá que desinstalarlos como cualquier mod local o borrarlos a mano, y su versión del Workshop no se volverá a activar sola. " +
                    "Los VPK instalados con EITOX se siguen pudiendo desinstalar.\n\n" +
                    $"Las copias de los archivos dañados se conservan: {string.Join(", ", engine.DamagedRecords.Values)}.\n\n" +
                    "Sin confirmar no se cambia nada. ¿Reconstruir el registro?"));
        }

        if (library?.DamagedCopy is { } copy)
        {
            issues.Add(new DiagnosticIssue("library:damaged", Severity.Warning, "Favoritos y categorías no se pudieron leer",
                $"library.json estaba dañado: se empezó sin favoritos ni categorías manuales. La copia está en {copy}."));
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
                $"tx-abandoned:{tx.Id}", Severity.Warning, $"No se pudo revertir: {tx.Name}",
                $"{tx.AbandonReason} ({tx.AbandonedAt:g}). Los archivos de esta operación pueden haber quedado a medias.",
                baselines.Count == 0 ? null : "Restaurar original",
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
            issues.Add(new DiagnosticIssue("gameinfo:unreadable", Severity.Error, "gameinfo.txt dañado o ilegible", ex.Message,
                baseline is null ? null : "Restaurar original", baseline is null ? null : () => backups.Restore(baseline, p => p.EndsWith("gameinfo.txt", StringComparison.OrdinalIgnoreCase))));
            return;
        }

        var state = engine.GetMountState();
        if (state.LinePresent && !state.FolderPresent)
        {
            issues.Add(new DiagnosticIssue("mount:line-without-folder", Severity.Error, "Ruta de carga de EITOX sin carpeta",
                $"gameinfo.txt carga '{InstallEngine.MountFolderName}', pero el paquete de EITOX no existe.", "Quitar la línea", engine.Unmount, RequiresConfirmation: false));
        }
        else if (!state.LinePresent && state.FolderPresent && state.FolderOwned)
        {
            issues.Add(new DiagnosticIssue("mount:folder-without-line", Severity.Warning, "Paquete Versus sin uso",
                $"Existe {InstallEngine.MountFolderName}\\{InstallEngine.PakName} de EITOX, pero gameinfo.txt no lo carga.", "Eliminar el paquete", engine.Unmount, RequiresConfirmation: false));
        }

        if (state.MarksLost)
        {
            issues.Add(new DiagnosticIssue("mount:marks-lost", Severity.Warning, "El paquete Versus perdió sus marcas",
                "Algo ajeno a EITOX borró su marcador o el comentario «// ModLoader» de gameinfo.txt. EITOX reconoce el paquete por su registro interno.",
                "Restaurar marcas", engine.RepairMountMarks, RequiresConfirmation: false));
        }

        var audit = engine.AuditGameInfo();
        if (audit.HasModLoaderLeftovers)
        {
            issues.Add(new DiagnosticIssue("gameinfo:modloader-leftovers", Severity.Warning, "Restos de una versión anterior de EITOX",
                $"{audit.Obsolete.Count} línea(s) antiguas en gameinfo.txt{(audit.LegacyFolderPresent ? $" y la carpeta {InstallEngine.LegacyMountFolderName}" : string.Empty)}. Son de una versión anterior de EITOX y no se usan.",
                "Limpiar", engine.CleanModLoaderLeftovers, RequiresConfirmation: false));
        }

        foreach (var dup in audit.DuplicatedValues)
        {
            issues.Add(new DiagnosticIssue($"gameinfo:duplicate:{dup}", Severity.Info, $"Línea repetida en gameinfo.txt: '{dup}'",
                "La misma ruta aparece más de una vez. No es de EITOX; el juego la carga una sola vez, así que no hace falta tocarla."));
        }

        foreach (var foreign in state.ForeignLines)
        {
            var folder = Path.Combine(game.Root, foreign.Value);
            var exists = Directory.Exists(folder);
            var value = foreign.Value;
            issues.Add(new DiagnosticIssue(
                $"gameinfo:foreign:{value}",
                exists ? Severity.Warning : Severity.Error,
                exists ? $"Ruta de carga ajena: '{value}'" : $"Ruta de carga ajena rota: '{value}'",
                exists
                    ? "gameinfo.txt contiene una línea 'Game' que no es de Valve ni de EITOX (probablemente de otra herramienta)."
                    : $"gameinfo.txt carga '{value}', pero esa carpeta no existe. Suele ser un resto de otra herramienta.",
                "Quitar la línea (con respaldo)",
                () => RemoveForeignLine(value)));
        }
    }

    private void RemoveForeignLine(string value)
    {
        engine.EnsureGameClosed();
        using var tx = journal.Begin($"Quitar ruta ajena '{value}'", [game.GameInfoPath], baseline: true);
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
                issues.Add(new DiagnosticIssue($"model:rejected:{mod.Id}", Severity.Warning, $"«{mod.DisplayTitle}» puede verse roto en Versus online",
                    $"En la última partida el juego usó el modelo original con los vértices de este mod ({string.Join(", ", hit.Select(Path.GetFileName))}). " +
                    "Pasa en servidores seguros (VAC), que conservan el modelo original de algunas armas. Puedes quitarlo del paquete."));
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

        issues.Add(new DiagnosticIssue("vision:disabled", Severity.Info, "Filtro de visión de infectado quitado",
            $"{string.Join(", ", renamed.Select(r => Path.GetFileName(r.Moved!)))}: estos archivos del juego están renombrados, así que al jugar como infectado no ves el filtro naranja. " +
            "Se gestiona en Herramientas → Visión de infectado; aquí puedes devolver los originales.",
            "Restaurar archivos originales", () =>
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

        issues.Add(new DiagnosticIssue("addonlist:orphans", Severity.Warning, $"{orphans.Count} entrada(s) huérfana(s) en addonlist.txt",
            "Hacen referencia a VPK que ya no existen: " + string.Join(", ", orphans.Take(5)) + (orphans.Count > 5 ? "…" : string.Empty),
            "Quitar entradas", () =>
            {
                engine.EnsureGameClosed();
                using var tx = journal.Begin("Limpiar addonlist.txt", [game.AddonListPath]);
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
            issues.Add(new DiagnosticIssue($"conflict:{group.Key}", Severity.Info, $"Mods activos que reemplazan los mismos archivos: {names}",
                $"{group.Count()} archivo(s) en común ({kinds}), por ejemplo {first.InternalPath}. En el juego solo se verá la versión de uno de ellos."));
        }
    }

    private static void CheckVpks(List<DiagnosticIssue> issues, IReadOnlyList<ModRecord> mods)
    {
        foreach (var bad in mods.Where(m => !m.IsValid))
        {
            issues.Add(new DiagnosticIssue($"vpk:invalid:{bad.Id}", Severity.Warning, $"VPK dañado: {bad.FileName}",
                string.Join(" ", bad.Errors) + (bad.Source == ModSource.Workshop ? " Vuelve a descargarlo desde Steam (cancela y renueva la suscripción)." : string.Empty)));
        }

        foreach (var dup in ConflictDetector.FindDuplicates(mods))
        {
            issues.Add(new DiagnosticIssue($"vpk:duplicate:{dup.Sha256[..12]}", Severity.Info, "VPK duplicados (idénticos)", string.Join(", ", dup.ModIds)));
        }
    }

    private void CheckEnvironment(List<DiagnosticIssue> issues)
    {
        if (monitor.IsGameRunning())
        {
            issues.Add(new DiagnosticIssue("env:running", Severity.Info, "Left 4 Dead 2 está abierto", "Los cambios se bloquean hasta que se cierre el juego."));
        }

        try
        {
            // Opening for write without writing proves permission and leaves the file (and its timestamp) untouched.
            using var probe = new FileStream(game.GameInfoPath, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            issues.Add(new DiagnosticIssue("env:readonly", Severity.Error, "Sin permiso de escritura en la carpeta del juego",
                "Ejecuta EITOX con una cuenta que pueda modificar la carpeta de Steam, o revisa los permisos de la carpeta."));
        }

        var free = DiskSpace.AvailableFreeBytes(game.Root);
        if (free is null)
        {
            issues.Add(new DiagnosticIssue("env:space-unknown", Severity.Info, "Espacio libre desconocido",
                "No se pudo consultar el espacio libre del disco del juego (ruta de red o unidad no disponible). Comprueba a mano que queden al menos 2 GB."));
        }
        else if (free < 2L * 1024 * 1024 * 1024)
        {
            issues.Add(new DiagnosticIssue("env:space", Severity.Warning, "Poco espacio libre", $"Quedan {free / (1024 * 1024)} MB en el disco del juego."));
        }
    }
}

/// <summary>Heuristic, read-only analysis of console.log and minidumps. Findings are hints, not proofs of cause.</summary>
public static partial class CrashAnalyzer
{
    private static readonly (Regex Pattern, string Hint)[] Signatures =
    [
        (HostError(), "Error del servidor/partida (Host_Error): suele deberse a un mapa, script o mod incompatible."),
        (EngineError(), "Error del motor (Engine Error): revisa los mods activados más recientemente."),
        (OutOfMemory(), "Memoria agotada: demasiados mods pesados o texturas de alta resolución."),
        (MissingModel(), "Modelo o material ausente: algún mod depende de otro que no está instalado."),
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
                    issues.Add(new DiagnosticIssue($"crash:{pattern}", Severity.Warning, hint, $"console.log ({hits.Count} línea(s)). Última: {hits[^1].Trim()}"));
                }
            }
        }

        foreach (var dump in new DirectoryInfo(game.Root).EnumerateFiles("*.mdmp").Where(f => f.LastWriteTimeUtc >= since).OrderByDescending(f => f.LastWriteTime).Take(3))
        {
            issues.Add(new DiagnosticIssue($"crash:dump:{dump.Name}", Severity.Warning, "Cierre inesperado del juego reciente",
                $"Volcado {dump.Name} del {dump.LastWriteTime:g}. Los volcados de más de {DumpAge.Days} días no se muestran."));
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
