using ModLoader.Backup;
using ModLoader.Config.Autoexec;
using ModLoader.Core;
using ModLoader.Logging;

namespace ModLoader.Config;

public sealed record KeyConflict(string Key, string ExistingCommand, string File);

/// <summary>
/// Writes ModLoader blocks into cfg/autoexec.cfg through journaled transactions (backup first, atomic write),
/// and manages user autoexec presets stored outside the game.
/// </summary>
/// <remarks><paramref name="autoexec"/> is told about each write so Herramientas does not report it as a change made outside EITOX (E-11).</remarks>
public sealed class ConfigManager(GameInstallation game, AppDataPaths paths, TransactionJournal journal, IOperationLog log, AutoexecService? autoexec = null)
{
    public const string SectionPreset = "preset";
    public const string SectionCrosshair = "crosshair";
    public const string SectionCamera = "camera";
    public const string SectionVisual = "visual";

    private string PresetDir
    {
        get
        {
            var dir = Path.Combine(paths.Config, "autoexec");
            Directory.CreateDirectory(dir);
            return dir;
        }
    }

    public CfgDocument LoadAutoexec() => CfgDocument.Load(game.AutoexecPath);

    /// <param name="change">How the player will read this change in their safety copies.</param>
    public void ApplyBlock(string section, IEnumerable<string> lines, string? change = null)
    {
        var body = lines.ToList();
        Write(change ?? $"Configurar {section}", doc => doc.SetBlock(section, body));
    }

    public void RemoveBlock(string section) => Write($"Quitar {section}", doc => doc.RemoveBlock(section));

    public void ApplyCrosshair(IReadOnlyDictionary<string, double> values) =>
        ApplyBlock(SectionCrosshair, ToolCvars.BuildLines(ToolCvars.Crosshair, values));

    public void ApplyVisual(IReadOnlyDictionary<string, double> values) =>
        ApplyBlock(SectionVisual, ToolCvars.BuildLines(ToolCvars.Visual, values));

    public void ApplyCamera(string key) => ApplyBlock(SectionCamera, CameraBinds.BuildLines(key));

    /// <summary>Binds of <paramref name="key"/> already present in config.cfg or in the user's own autoexec lines.</summary>
    public IReadOnlyList<KeyConflict> FindKeyConflicts(string key, string? ignoreSection = null)
    {
        var result = new List<KeyConflict>();
        var lower = key.ToLowerInvariant();
        var config = CfgDocument.Load(Path.Combine(game.CfgDir, "config.cfg"));
        if (config.Binds().TryGetValue(lower, out var c))
        {
            result.Add(new KeyConflict(key, c, "config.cfg"));
        }

        var autoexec = LoadAutoexec();
        var userOnly = CfgDocument.Parse(string.Join('\n', autoexec.UserLines)).Binds();
        if (userOnly.TryGetValue(lower, out var a))
        {
            result.Add(new KeyConflict(key, a, "autoexec.cfg"));
        }

        foreach (var section in autoexec.Sections.Where(s => s != ignoreSection))
        {
            if (CfgDocument.Parse(string.Join('\n', autoexec.GetBlock(section)!)).Binds().TryGetValue(lower, out var b))
            {
                result.Add(new KeyConflict(key, b, $"autoexec.cfg [{section}]"));
            }
        }

        return result;
    }

    // ---------- presets (user autoexec contents kept outside the game) ----------

    public IReadOnlyList<string> ListPresets() =>
        [.. Directory.EnumerateFiles(PresetDir, "*.cfg").Select(Path.GetFileNameWithoutExtension).OfType<string>().Order(StringComparer.CurrentCultureIgnoreCase)];

    public void SavePreset(string name, string content)
    {
        var safe = PathGuard.ToSafeFileName(name, "preset");
        _ = CfgDocument.Parse(content); // validates nothing dangerous structurally; markers are rejected on apply
        AtomicFile.WriteAllText(Path.Combine(PresetDir, safe + ".cfg"), content);
    }

    public string ReadPreset(string name) => File.ReadAllText(Path.Combine(PresetDir, PathGuard.ToSafeFileName(name, "preset") + ".cfg"));

    public void ImportPreset(string sourceCfg)
    {
        var info = new FileInfo(sourceCfg);
        if (!info.Exists || info.Length > 512 * 1024 || !info.Extension.Equals(".cfg", StringComparison.OrdinalIgnoreCase))
        {
            throw new ModLoaderException(ErrorCode.InvalidFormat, "Solo se pueden importar archivos .cfg de hasta 512 KB.");
        }

        SavePreset(Path.GetFileNameWithoutExtension(info.Name), File.ReadAllText(info.FullName));
    }

    public void DeletePreset(string name, bool userConfirmed)
    {
        if (!userConfirmed)
        {
            throw new ModLoaderException(ErrorCode.Cancelled, "Eliminar un preset requiere confirmación.");
        }

        File.Delete(Path.Combine(PresetDir, PathGuard.ToSafeFileName(name, "preset") + ".cfg"));
    }

    public void ActivatePreset(string name)
    {
        var lines = ReadPreset(name).Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n').ToList();
        while (lines.Count > 0 && lines[^1].Length == 0)
        {
            lines.RemoveAt(lines.Count - 1);
        }

        ApplyBlock(SectionPreset, [$"// preset: {PathGuard.ToSafeFileName(name, "preset")}", .. lines]);
    }

    private void Write(string label, Action<CfgDocument> change)
    {
        var before = File.Exists(game.AutoexecPath) ? AtomicFile.Sha256(game.AutoexecPath) : null;
        using (var tx = journal.Begin(label, [game.AutoexecPath], baseline: true))
        {
            tx.Step("escribir autoexec.cfg", () =>
            {
                var doc = LoadAutoexec();
                change(doc);
                AtomicFile.WriteAllText(game.AutoexecPath, doc.Serialize());
            });
            tx.Commit();
        }

        autoexec?.AcceptOwnWrite(before);
        log.Info("config", label);
    }
}
