using System.Text.RegularExpressions;
using ModLoader.Backup;
using ModLoader.Core;
using ModLoader.Install;
using ModLoader.Library;
using ModLoader.Logging;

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
    bool RequiresConfirmation = true);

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
    IOperationLog log)
{
    /// <param name="library">An already scanned library (avoids a second scan); scanned here when null.</param>
    public DiagnosticReport Run(IReadOnlyList<ModRecord>? library = null)
    {
        var issues = new List<DiagnosticIssue>();
        CheckInterrupted(issues);
        CheckGameInfo(issues);
        CheckAddonList(issues);
        var mods = library ?? scanner.Scan(game);
        CheckVpks(issues, mods);
        CheckConflicts(issues, mods);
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
            issues.Add(new DiagnosticIssue("mount:line-without-folder", Severity.Error, "Ruta de carga de ModLoader sin carpeta",
                $"gameinfo.txt carga '{InstallEngine.MountFolderName}', pero el paquete de ModLoader no existe.", "Quitar la línea", engine.Unmount, RequiresConfirmation: false));
        }
        else if (!state.LinePresent && state.FolderPresent && state.FolderOwned)
        {
            issues.Add(new DiagnosticIssue("mount:folder-without-line", Severity.Warning, "Paquete Versus sin uso",
                $"Existe {InstallEngine.MountFolderName}\\{InstallEngine.PakName} de ModLoader, pero gameinfo.txt no lo carga.", "Eliminar el paquete", engine.Unmount, RequiresConfirmation: false));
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
                    ? "gameinfo.txt contiene una línea 'Game' que no es de Valve ni de ModLoader (probablemente de otra herramienta)."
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
                "Ejecuta ModLoader con una cuenta que pueda modificar la carpeta de Steam, o revisa los permisos de la carpeta."));
        }

        var free = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(game.Root))!).AvailableFreeSpace;
        if (free < 2L * 1024 * 1024 * 1024)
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

    public static IReadOnlyList<DiagnosticIssue> Analyze(GameInstallation game, int maxLines = 20000)
    {
        ArgumentNullException.ThrowIfNull(game);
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

        foreach (var dump in new DirectoryInfo(game.Root).EnumerateFiles("*.mdmp").OrderByDescending(f => f.LastWriteTime).Take(3))
        {
            issues.Add(new DiagnosticIssue($"crash:dump:{dump.Name}", Severity.Warning, "Cierre inesperado del juego registrado",
                $"Volcado {dump.Name} del {dump.LastWriteTime:g}"));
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
