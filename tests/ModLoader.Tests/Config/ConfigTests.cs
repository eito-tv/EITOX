using ModLoader.Backup;
using ModLoader.Config;
using ModLoader.Core;
using ModLoader.Logging;
using ModLoader.Tests.TestSupport;

namespace ModLoader.Tests.Config;

public class CfgDocumentTests
{
    private const string UserCfg = "// mi autoexec\nbind \"F\" \"impulse 100\"\nrate 30000\n";

    [Fact]
    public void SetBlockKeepsUserLinesAndIsIdempotent()
    {
        var doc = CfgDocument.Parse(UserCfg);
        doc.SetBlock("crosshair", ["cl_crosshair_red \"10\""]);
        doc.SetBlock("crosshair", ["cl_crosshair_red \"20\""]);
        var text = doc.Serialize();
        Assert.StartsWith(UserCfg, text, StringComparison.Ordinal);
        Assert.Single(CfgDocument.Parse(text).Sections);
        Assert.Equal(["cl_crosshair_red \"20\""], CfgDocument.Parse(text).GetBlock("crosshair"));
    }

    [Fact]
    public void RemoveBlockRestoresOriginalText()
    {
        var doc = CfgDocument.Parse(UserCfg);
        doc.SetBlock("camera", ["bind \"V\" \"thirdpersonshoulder\""]);
        doc.SetBlock("visual", ["fps_max \"144\""]);
        Assert.True(doc.RemoveBlock("camera"));
        Assert.True(doc.RemoveBlock("visual"));
        Assert.False(doc.RemoveBlock("visual"));
        Assert.Equal(UserCfg, doc.Serialize());
    }

    [Fact]
    public void BlockOrderIsStableWhenUpdatingMiddleBlock()
    {
        var doc = CfgDocument.Parse(string.Empty);
        doc.SetBlock("a", ["1"]);
        doc.SetBlock("b", ["2"]);
        doc.SetBlock("a", ["3"]);
        Assert.Equal(["a", "b"], doc.Sections);
    }

    [Fact]
    public void RejectsMarkerInjectionAndBadSectionNames()
    {
        var doc = CfgDocument.Parse(string.Empty);
        Assert.Throws<ModLoaderException>(() => doc.SetBlock("x", ["// <<< ModLoader:x"]));
        Assert.Throws<ModLoaderException>(() => doc.SetBlock("Bad Name", ["1"]));
    }

    [Fact]
    public void SprayBlockStaysProtectedFromTheAutoexecBuilder()
    {
        var doc = CfgDocument.Parse(UserCfg);
        doc.SetBlock("spray", ["cl_logofile \"materials/vgui/logos/custom/mio.vtf\""]);
        var lines = ModLoader.Config.Autoexec.AutoexecDocument.Parse(doc.Serialize()).Lines.Where(l => l.Block is not null).ToList();
        Assert.NotEmpty(lines);
        Assert.All(lines, l => Assert.True(l.IsProtected));
    }

    [Fact]
    public void UnclosedBlockIsReportedNotGuessed()
    {
        var doc = CfgDocument.Parse("// >>> ModLoader:x (gestionado por ModLoader)\nfoo\n");
        Assert.Throws<ModLoaderException>(() => doc.SetBlock("x", ["1"]));
    }

    [Fact]
    public void ParsesBinds()
    {
        var binds = CfgDocument.Parse("bind \"v\" \"+voicerecord\"\nbind MOUSE4 \"slot1\"\n").Binds();
        Assert.Equal("+voicerecord", binds["v"]);
        Assert.Equal("slot1", binds["mouse4"]);
    }

    [Fact]
    public void PreservesCrLf() =>
        Assert.Contains("\r\n", CfgDocument.Parse("a\r\nb\r\n").Serialize(), StringComparison.Ordinal);
}

public class CvarTests
{
    [Fact]
    public void FormatsAndValidatesRanges()
    {
        var red = ToolCvars.Crosshair.Single(c => c.Name == "cl_crosshair_red");
        Assert.Equal("128", red.Format(127.6));
        Assert.Throws<ModLoaderException>(() => red.Format(300));
        var thick = ToolCvars.Crosshair.Single(c => c.Name == "cl_crosshair_thickness");
        Assert.Equal("1.5", thick.Format(1.5));
    }

    [Fact]
    public void BuildLinesRejectsUnknownCvars()
    {
        Assert.Throws<ModLoaderException>(() => ToolCvars.BuildLines(ToolCvars.Crosshair, new Dictionary<string, double> { ["sv_cheats"] = 1 }).ToList());
        var lines = ToolCvars.BuildLines(ToolCvars.Visual, new Dictionary<string, double> { ["fps_max"] = 144 }).ToList();
        Assert.Equal(["fps_max \"144\""], lines);
    }

    [Theory]
    [InlineData("V", true)]
    [InlineData("F12", true)]
    [InlineData("MOUSE4", true)]
    [InlineData("v\" \"quit", false)]
    [InlineData("", false)]
    public void CameraKeyValidation(string key, bool ok) => Assert.Equal(ok, CameraBinds.IsValidKey(key));
}

public sealed class ConfigFixture : IDisposable
{
    public ConfigFixture()
    {
        var root = FakeSteam.CreateGame(Dir.Combine("lib"));
        Game = new GameInstallation(root, GameSource.Custom, true);
        Paths = new AppDataPaths(Dir.Combine("app"));
        var trash = new TrashBin(Paths, Log);
        Backups = new BackupStore(Paths, Log, trash);
        Manager = new ConfigManager(Game, Paths, new TransactionJournal(Paths, Backups, trash, Log), Log);
    }

    public TempDir Dir { get; } = new();
    public GameInstallation Game { get; }
    public AppDataPaths Paths { get; }
    public MemoryOperationLog Log { get; } = new();
    public BackupStore Backups { get; }
    public ConfigManager Manager { get; }

    public void Dispose() => Dir.Dispose();
}

public class ConfigManagerTests
{
    // H-12: a preset named like a Windows device gets a valid file name and still reads back.
    [Theory]
    [InlineData("CON")]
    [InlineData("nul.txt")]
    [InlineData("Com3")]
    public void ReservedPresetNamesGetAValidFile(string name)
    {
        using var f = new ConfigFixture();
        f.Manager.SavePreset(name, "fps_max 300");

        var stem = Assert.Single(f.Manager.ListPresets());
        Assert.EndsWith("_", stem.Split('.')[0], StringComparison.Ordinal);
        Assert.Equal("fps_max 300", f.Manager.ReadPreset(name));
    }

    [Fact]
    public void CreatesAutoexecWhenMissingAndBaselineRecordsAbsence()
    {
        using var f = new ConfigFixture();
        f.Manager.ApplyCrosshair(new Dictionary<string, double> { ["cl_crosshair_red"] = 255 });
        Assert.Contains("cl_crosshair_red \"255\"", File.ReadAllText(f.Game.AutoexecPath), StringComparison.Ordinal);
        var baseline = Assert.Single(f.Backups.List(), s => s.IsBaseline);
        Assert.False(baseline.Entries.Single().Existed);
    }

    [Fact]
    public void ToolsCoexistWithUserContent()
    {
        using var f = new ConfigFixture();
        File.WriteAllText(f.Game.AutoexecPath, "// usuario\nbind \"F\" \"impulse 100\"\n");
        f.Manager.ApplyCamera("v");
        f.Manager.ApplyVisual(new Dictionary<string, double> { ["fps_max"] = 240 });
        f.Manager.RemoveBlock(ConfigManager.SectionCamera);
        var doc = f.Manager.LoadAutoexec();
        Assert.Equal(["visual"], doc.Sections);
        Assert.Contains("bind \"F\" \"impulse 100\"", doc.UserLines);
    }

    [Fact]
    public void DetectsKeyConflictsAcrossFiles()
    {
        using var f = new ConfigFixture();
        File.WriteAllText(Path.Combine(f.Game.CfgDir, "config.cfg"), "bind \"v\" \"+voicerecord\"\n");
        f.Manager.ApplyCamera("V");
        var conflicts = f.Manager.FindKeyConflicts("v", ignoreSection: ConfigManager.SectionCamera);
        Assert.Equal("config.cfg", Assert.Single(conflicts).File);
        Assert.Equal(2, f.Manager.FindKeyConflicts("v").Count);
    }

    [Fact]
    public void PresetsSaveImportActivateDelete()
    {
        using var f = new ConfigFixture();
        var src = f.Dir.WriteFile("mi_config.cfg", "rate 30000\ncl_cmdrate 100\n");
        f.Manager.ImportPreset(src);
        Assert.Equal(["mi_config"], f.Manager.ListPresets());
        f.Manager.ActivatePreset("mi_config");
        var block = f.Manager.LoadAutoexec().GetBlock(ConfigManager.SectionPreset)!;
        Assert.Contains("cl_cmdrate 100", block);
        Assert.Throws<ModLoaderException>(() => f.Manager.DeletePreset("mi_config", false));
        f.Manager.DeletePreset("mi_config", true);
        Assert.Empty(f.Manager.ListPresets());
    }

    [Fact]
    public void RejectsNonCfgImports()
    {
        using var f = new ConfigFixture();
        Assert.Throws<ModLoaderException>(() => f.Manager.ImportPreset(f.Dir.WriteFile("x.exe", "MZ")));
    }

    [Fact]
    public void BaselineRestoreRemovesCreatedAutoexec()
    {
        using var f = new ConfigFixture();
        f.Manager.ApplyCamera("v");
        f.Backups.Restore(f.Backups.List().Single(s => s.IsBaseline));
        Assert.False(File.Exists(f.Game.AutoexecPath));
    }
}
