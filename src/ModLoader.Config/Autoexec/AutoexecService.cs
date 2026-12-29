using System.Text.Json;
using ModLoader.Backup;
using ModLoader.Core;
using ModLoader.Logging;

namespace ModLoader.Config.Autoexec;

/// <summary>The autoexec as it is on disk right now, with what every module found in it.</summary>
public sealed record AutoexecSnapshot(string Path, bool Exists, AutoexecDocument Document, AutoexecAnalysis Analysis, bool ChangedOutsideEitox)
{
    public string Text => Document.Serialize();

    /// <summary>What the game itself remembers (config.cfg) of the settings EITOX knows: the ones moved in its own menu.</summary>
    public IReadOnlyDictionary<string, string> Remembered { get; init; } = new Dictionary<string, string>();

    /// <summary>What each key does in the game (config.cfg), by its lowercase name. It includes what the autoexec gave it last time.</summary>
    public IReadOnlyDictionary<string, string> GameKeys { get; init; } = new Dictionary<string, string>();
}

public sealed record AutoexecBackup(string Id, string Label, DateTimeOffset CreatedAt, bool FileExisted, bool IsOriginal);

public sealed record ImportConflict(string Module, string Setting, string Current, string Imported);

public sealed record ImportAnalysis(
    string SourcePath,
    AutoexecDocument Document,
    IReadOnlyList<(string Module, int Count)> Recognized,
    IReadOnlyList<string> ForeignLines,
    IReadOnlyList<string> NotInGame,
    IReadOnlyList<ImportConflict> Conflicts)
{
    public int CommandCount => Document.Commands().Count();
}

/// <summary>
/// Reads and writes cfg/autoexec.cfg for Herramientas. Every write goes through <see cref="TransactionJournal"/>
/// (a verified copy of the file is taken first, and it is rolled back if anything fails), only touches the lines a
/// module owns, and remembers what EITOX wrote so later manual edits can be recognised and undone.
/// </summary>
public sealed class AutoexecService
{
    private const long MaxImportBytes = 1024 * 1024;
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    private readonly GameInstallation _game;
    private readonly AppDataPaths _paths;
    private readonly TransactionJournal _journal;
    private readonly BackupStore _backups;
    private readonly IOperationLog _log;

    public AutoexecService(GameInstallation game, AppDataPaths paths, TransactionJournal journal, BackupStore backups, IOperationLog log)
    {
        _game = game;
        _paths = paths;
        _journal = journal;
        _backups = backups;
        _log = log;
    }

    public AutoexecCatalog Catalog { get; } = new();

    public string AutoexecPath => _game.AutoexecPath;

    /// <summary>Filled by <see cref="LoadGameCommands"/> (slow: reads the game binaries once per game version).</summary>
    public GameCommandCatalog? GameCommands { get; private set; }

    private string StateDir
    {
        get
        {
            var dir = Path.Combine(_paths.Config, "autoexec");
            Directory.CreateDirectory(dir);
            return dir;
        }
    }

    private string StateFile => Path.Combine(StateDir, "eitox-estado.json");

    /// <summary>The last autoexec EITOX wrote from its modules (target of «volver a la configuración de EITOX»).</summary>
    private string ManagedCopy => Path.Combine(StateDir, "ultimo-autoexec-eitox.cfg");

    public bool HasManagedCopy => File.Exists(ManagedCopy);

    public void LoadGameCommands()
    {
        try
        {
            GameCommands = GameCommandCatalog.Load(_game, Path.Combine(_paths.Cache, "l4d2-comandos.txt"));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _log.Error("autoexec", "No se pudo leer la lista de comandos del juego.", ex);
        }
    }

    public AutoexecSnapshot Read()
    {
        var exists = File.Exists(AutoexecPath);
        var doc = AutoexecDocument.Load(AutoexecPath);
        var state = LoadState();
        var changed = exists && state.LastWrittenSha is { } sha && AtomicFile.Sha256(AutoexecPath) != sha;
        var config = LoadGameConfig();
        return new AutoexecSnapshot(AutoexecPath, exists, doc, Analyze(doc, state), changed) { Remembered = Remembered(config), GameKeys = KeysOf(config) };
    }

    /// <summary>The file where the game keeps what is moved in its own menu. It is only read; without it, everything is as the game brings it.</summary>
    private AutoexecDocument LoadGameConfig()
    {
        try
        {
            return AutoexecDocument.Load(Path.Combine(_game.CfgDir, "config.cfg"));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _log.Error("autoexec", "No se pudo leer lo que recuerda el juego (config.cfg).", ex);
            return AutoexecDocument.Parse(string.Empty);
        }
    }

    private Dictionary<string, string> Remembered(AutoexecDocument config)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var cvar in Catalog.Modules.SelectMany(m => m.Cvars))
        {
            if (config.GetEffective(cvar.Name) is { } raw && cvar.TryRead(raw, out var value, out _))
            {
                values[cvar.Name] = cvar.Format(value);
            }
        }

        return values;
    }

    private static Dictionary<string, string> KeysOf(AutoexecDocument config) =>
        config.Commands().Select(c => c.BindKey).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(k => (Key: k, Command: config.GetEffectiveBind(k))).Where(k => k.Command is not null)
            .ToDictionary(k => k.Key, k => k.Command!, StringComparer.OrdinalIgnoreCase);

    public AutoexecAnalysis Analyze(AutoexecDocument doc) => Analyze(doc, LoadState());

    private AutoexecAnalysis Analyze(AutoexecDocument doc, EitoxState state) =>
        Catalog.Analyze(doc, id => state.Applied.TryGetValue(id, out var v) ? v : null, GameCommands);

    /// <summary>Writes a module's settings. Only values that differ from the file are touched.</summary>
    public AutoexecSnapshot ApplyModule(string moduleId, IReadOnlyDictionary<string, string> desired) =>
        ApplyModules(new Dictionary<string, IReadOnlyDictionary<string, string>> { [moduleId] = desired });

    /// <summary>The settings of several modules as one change: all of them or none, with one copy to come back to.</summary>
    public AutoexecSnapshot ApplyModules(IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> desired)
    {
        ArgumentNullException.ThrowIfNull(desired);
        var modules = desired.Select(d => (Module: Catalog.Get(d.Key), Settings: d.Value)).ToList();
        var problems = modules.SelectMany(m => m.Module.Validate(m.Settings)).ToList();
        if (problems.Count > 0)
        {
            throw new ModLoaderException(ErrorCode.InvalidFormat, string.Join(Environment.NewLine, problems));
        }

        return Write($"Aplicar {string.Join(", ", modules.Select(m => m.Module.Name))}", doc =>
        {
            foreach (var (module, settings) in modules)
            {
                if (doc.Commands(includeDisabled: true).Any(c => !c.IsActive && Catalog.OwnerOf(c) == module))
                {
                    module.OnEnabled(doc);
                    doc.EnableLines(c => Catalog.OwnerOf(c) == module);
                }

                var before = module.Read(doc).Values;
                module.Apply(doc, settings);
                if (module is BindsModule binds)
                {
                    binds.Release(doc, before, KeysOf(LoadGameConfig()));
                }
            }

            return [.. modules.Select(m => m.Module)];
        });
    }

    /// <summary>
    /// Takes away the «unbind» of the keys the game no longer remembers (<see cref="BindsModule.Release"/>): left there, it would
    /// also free the key each time the game opens after the player gave it another use in the game's own menu.
    /// </summary>
    /// <returns>True when the file changed.</returns>
    public bool ForgetFreedKeys()
    {
        // Read here and not with LoadGameConfig: when it cannot be read, nothing is known of the keys and nothing is touched.
        var keys = KeysOf(AutoexecDocument.Load(Path.Combine(_game.CfgDir, "config.cfg")));
        var doc = AutoexecDocument.Load(AutoexecPath);
        var before = doc.Serialize();
        Catalog.Binds.Release(doc, new Dictionary<string, string>(), keys);
        if (doc.Serialize() == before)
        {
            return false;
        }

        const string label = "Soltar teclas";
        var sha = AtomicFile.Sha256(AutoexecPath);
        using (var tx = _journal.Begin(label, [AutoexecPath], baseline: true))
        {
            tx.Step("escribir autoexec.cfg", () => AtomicFile.WriteAllBytes(AutoexecPath, doc.ToBytes()));
            tx.Commit();
        }

        AcceptOwnWrite(sha);
        _log.Info("autoexec", label);
        return true;
    }

    /// <summary>
    /// Leaves the player without an autoexec: the file goes, or only what other parts of EITOX manage in it stays (the spray).
    /// Like every change, it takes a copy first.
    /// </summary>
    public AutoexecSnapshot Delete()
    {
        const string label = "Borrar el autoexec";
        var kept = string.Join('\n', AutoexecDocument.Load(AutoexecPath).Lines.Where(l => l.IsProtected).Select(l => l.Text));
        if (kept.Length > 0)
        {
            return Write(label, doc => [], replaceWith: kept + "\n", clearRecords: true);
        }

        using (var tx = _journal.Begin(label, [AutoexecPath], baseline: true))
        {
            tx.Step("borrar autoexec.cfg", () => File.Delete(AutoexecPath));
            tx.Commit();
        }

        SaveState(new EitoxState());
        _log.Info("autoexec", label);
        return Read();
    }

    /// <summary>Switches a module's lines off (commented, reversible) or back on.</summary>
    public AutoexecSnapshot SetModuleEnabled(string moduleId, bool enabled)
    {
        var module = Catalog.Get(moduleId);
        return Write(enabled ? $"Activar {module.Name}" : $"Desactivar {module.Name}", doc =>
        {
            if (enabled)
            {
                module.OnEnabled(doc);
                doc.EnableLines(c => Catalog.OwnerOf(c) == module);
                return [module];
            }

            var before = AutoexecDocument.Parse(doc.Serialize());
            doc.DisableLines(c => Catalog.OwnerOf(c) == module);
            module.OnDisabled(doc, before);
            return [];
        });
    }

    /// <summary>Saves text edited by hand. EITOX's records are not updated, so modules whose lines changed show «Modificado manualmente».</summary>
    public AutoexecSnapshot SaveManual(string text) => Write("Edición manual del autoexec", doc => [], replaceWith: text, manual: true);

    /// <summary>Returns to the last autoexec EITOX wrote from its modules.</summary>
    public AutoexecSnapshot RestoreManaged()
    {
        if (!HasManagedCopy)
        {
            throw new ModLoaderException(ErrorCode.NotFound, "EITOX todavía no ha escrito ningún autoexec al que volver.");
        }

        var text = AutoexecDocument.FromBytes(File.ReadAllBytes(ManagedCopy)).Serialize();
        return Write("Volver al autoexec de EITOX", doc => [], replaceWith: text);
    }

    /// <summary>Copies of the autoexec taken before each change, newest first.</summary>
    public IReadOnlyList<AutoexecBackup> Backups()
    {
        var target = Path.GetFullPath(AutoexecPath);
        return [.. _backups.List()
            .Select(s => (Set: s, Entry: s.Entries.FirstOrDefault(e => e.OriginalPath.Equals(target, StringComparison.OrdinalIgnoreCase))))
            .Where(x => x.Entry is not null)
            .Select(x => new AutoexecBackup(x.Set.Id, x.Set.Label, x.Set.CreatedAt, x.Entry!.Existed, x.Set.IsBaseline))];
    }

    public AutoexecSnapshot RestoreBackup(string backupId)
    {
        var set = _backups.Find(backupId) ?? throw new ModLoaderException(ErrorCode.NotFound, "Esa copia de seguridad ya no existe.");
        var target = Path.GetFullPath(AutoexecPath);
        using (var tx = _journal.Begin("Restaurar copia del autoexec", [AutoexecPath]))
        {
            tx.Step("restaurar autoexec.cfg", () => _backups.Restore(set, p => p.Equals(target, StringComparison.OrdinalIgnoreCase)));
            tx.Commit();
        }

        var state = LoadState();
        state.LastWrittenSha = File.Exists(AutoexecPath) ? AtomicFile.Sha256(AutoexecPath) : null;
        SaveState(state);
        _log.Info("autoexec", $"Copia restaurada: {set.Label}");
        return Read();
    }

    /// <summary>
    /// Another part of EITOX (the spray block, through ConfigManager) just wrote the autoexec. If the file was as Herramientas
    /// left it (<paramref name="shaBefore"/>), the new content counts as EITOX's too; an earlier outside edit stays reported.
    /// </summary>
    public void AcceptOwnWrite(string? shaBefore)
    {
        var state = LoadState();
        if (state.LastWrittenSha is not null && state.LastWrittenSha == shaBefore && File.Exists(AutoexecPath))
        {
            state.LastWrittenSha = AtomicFile.Sha256(AutoexecPath);
            SaveState(state);
        }
    }

    // ------------------------------------------------------------------ import

    public ImportAnalysis AnalyzeImport(string path)
    {
        var info = new FileInfo(path);
        if (!info.Exists)
        {
            throw new ModLoaderException(ErrorCode.NotFound, "No se encuentra el archivo.");
        }

        if (info.Length > MaxImportBytes || !(info.Extension.Equals(".cfg", StringComparison.OrdinalIgnoreCase) || info.Extension.Equals(".txt", StringComparison.OrdinalIgnoreCase)))
        {
            throw new ModLoaderException(ErrorCode.InvalidFormat, "Solo se pueden importar archivos .cfg o .txt de hasta 1 MB.");
        }

        var imported = AutoexecDocument.FromBytes(File.ReadAllBytes(info.FullName));
        var current = AutoexecDocument.Load(AutoexecPath);
        var analysis = Catalog.Analyze(imported, _ => null, GameCommands);
        var recognized = analysis.Modules.Where(m => m.Reading.Values.Count > 0).Select(m => (m.Module.Name, m.Reading.Values.Count)).ToList();
        var conflicts = new List<ImportConflict>();
        foreach (var m in Catalog.Modules)
        {
            var mine = m.Read(current).Values;
            foreach (var (key, value) in m.Read(imported).Values)
            {
                if (mine.TryGetValue(key, out var now) && now != value)
                {
                    conflicts.Add(new ImportConflict(m.Name, Pretty(key), now, value));
                }
            }
        }

        var existing = current.Lines.Select(l => l.Text.Trim()).ToHashSet(StringComparer.Ordinal);
        var foreign = analysis.Foreign.Select(f => imported.Lines[f.Line].Text.Trim()).Distinct().Where(t => !existing.Contains(t)).ToList();
        return new ImportAnalysis(info.FullName, imported, recognized, foreign, [.. analysis.NotInGame.Select(f => f.Text)], conflicts);
    }

    /// <summary>Adds the imported settings to the current autoexec: recognised values go through their modules (imported values win), other lines are appended once.</summary>
    public AutoexecSnapshot ImportMerge(ImportAnalysis import)
    {
        ArgumentNullException.ThrowIfNull(import);
        return Write($"Importar {Path.GetFileName(import.SourcePath)} (combinar)", doc =>
        {
            var touched = new List<AutoexecModule>();
            foreach (var m in Catalog.Modules)
            {
                var incoming = m.Read(import.Document).Values;
                if (incoming.Count == 0)
                {
                    continue;
                }

                var desired = new Dictionary<string, string>(m.Read(doc).Values, StringComparer.OrdinalIgnoreCase);
                foreach (var (k, v) in incoming)
                {
                    desired[k] = v;
                }

                if (m.Validate(desired).Count == 0)
                {
                    m.Apply(doc, desired);
                    touched.Add(m);
                }
            }

            if (import.ForeignLines.Count > 0)
            {
                foreach (var line in import.ForeignLines)
                {
                    doc.AppendToBlock("importado", line);
                }
            }

            return touched;
        });
    }

    /// <summary>Uses the imported file as the new autoexec. Blocks other parts of EITOX manage (the spray) are kept.</summary>
    public AutoexecSnapshot ImportReplace(ImportAnalysis import)
    {
        ArgumentNullException.ThrowIfNull(import);
        var current = AutoexecDocument.Load(AutoexecPath);
        var text = import.Document.Serialize();
        var kept = current.Lines.Where(l => l.IsProtected).GroupBy(l => l.Block!).Where(g => !import.Document.Lines.Any(l => l.Block == g.Key)).ToList();
        if (kept.Count > 0)
        {
            var extra = string.Join("\n", kept.SelectMany(g => g.Select(l => l.Text)));
            text = text.TrimEnd('\r', '\n') + (text.Length > 0 ? "\n\n" : string.Empty) + extra + "\n";
        }

        var snapshot = Write($"Importar {Path.GetFileName(import.SourcePath)} (reemplazar)", doc => [], replaceWith: text, clearRecords: true);
        return snapshot;
    }

    // ------------------------------------------------------------------ internals

    private static string Pretty(string key) => key.StartsWith(BindsModule.Prefix, StringComparison.Ordinal)
        ? "Tecla " + SourceKeys.Display(key[BindsModule.Prefix.Length..])
        : key == ControlsModule.NullMovement ? "Null movement" : key;

    private AutoexecSnapshot Write(string label, Func<AutoexecDocument, IReadOnlyList<AutoexecModule>> change, string? replaceWith = null, bool manual = false, bool clearRecords = false)
    {
        IReadOnlyList<AutoexecModule> applied = [];
        AutoexecDocument? written = null;
        using (var tx = _journal.Begin(label, [AutoexecPath], baseline: true))
        {
            tx.Step("escribir autoexec.cfg", () =>
            {
                var doc = AutoexecDocument.Load(AutoexecPath);
                if (replaceWith is not null)
                {
                    doc = doc.WithText(replaceWith);
                }

                applied = change(doc);
                AtomicFile.WriteAllBytes(AutoexecPath, doc.ToBytes());
                written = doc;
            });
            tx.Commit();
        }

        var state = LoadState();
        if (clearRecords)
        {
            state.Applied.Clear();
        }

        foreach (var m in applied)
        {
            state.Applied[m.Id] = new Dictionary<string, string>(m.Read(written!).Values, StringComparer.OrdinalIgnoreCase);
        }

        state.LastWrittenSha = AtomicFile.Sha256(AutoexecPath);
        if (!manual)
        {
            AtomicFile.WriteAllBytes(ManagedCopy, written!.ToBytes());
        }

        SaveState(state);
        _log.Info("autoexec", label);
        return Read();
    }

    private EitoxState LoadState()
    {
        try
        {
            if (File.Exists(StateFile) && JsonSerializer.Deserialize<EitoxState>(File.ReadAllText(StateFile), Json) is { } s)
            {
                s.Applied = new Dictionary<string, Dictionary<string, string>>(s.Applied ?? [], StringComparer.OrdinalIgnoreCase);
                return s;
            }
        }
        catch (JsonException ex)
        {
            // Same as #26: keep the damaged file aside before the next save replaces it.
            var copy = AtomicFile.KeepDamagedCopy(StateFile);
            _log.Error("autoexec", $"Estado de Herramientas ilegible; se empieza de cero. Copia del archivo dañado en {copy}.", ex);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _log.Error("autoexec", "Estado de Herramientas ilegible; se empieza de cero.", ex);
        }

        return new EitoxState();
    }

    private void SaveState(EitoxState state) => AtomicFile.WriteAllText(StateFile, JsonSerializer.Serialize(state, Json));

    private sealed class EitoxState
    {
        public string? LastWrittenSha { get; set; }

        public Dictionary<string, Dictionary<string, string>> Applied { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    }
}
