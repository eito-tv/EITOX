using ModLoader.Core;
using ModLoader.Diagnostics;
using ModLoader.Install;
using ModLoader.Library;
using ModLoader.Tests.Install;

namespace ModLoader.Tests.Diagnostics;

public class DiagnosticsTests
{
    private static DiagnosticsService Service(EngineFixture f) =>
        new(f.Game, f.Engine, f.Journal, f.Backups, new LibraryScanner(f.Paths, f.Log), f.Monitor, f.Log);

    [Fact]
    public void CleanInstallIsHealthy()
    {
        using var f = new EngineFixture();
        var report = Service(f).Run();
        Assert.True(report.Healthy, string.Join("; ", report.Issues.Select(i => i.Title)));
    }

    [Fact]
    public void DetectsAndRepairsBrokenForeignLineLikeTheRealInstall()
    {
        using var f = new EngineFixture();
        var gi = File.ReadAllText(f.Game.GameInfoPath).Replace("\t\t\tGame\t\t\t\tupdate", "Game\t\t\tmods\n\t\t\tGame\t\t\t\tupdate", StringComparison.Ordinal);
        File.WriteAllText(f.Game.GameInfoPath, gi);
        var svc = Service(f);

        var issue = Assert.Single(svc.Run().Issues, i => i.Id == "gameinfo:foreign:mods");
        Assert.Equal(Severity.Error, issue.Severity);
        Assert.Throws<ModLoaderException>(() => svc.Repair(issue, userConfirmed: false));

        svc.Repair(issue, userConfirmed: true);

        Assert.DoesNotContain(GameInfoEditor.Load(f.Game.GameInfoPath).Entries, e => e.Value == "mods");
        Assert.True(svc.Run().Healthy);
        // Baseline still has the original (dirty) file so the user can go back.
        Assert.Contains(f.Backups.List(), s => s.IsBaseline);
    }

    [Fact]
    public void ExistingForeignFolderIsOnlyAWarning()
    {
        using var f = new EngineFixture();
        Directory.CreateDirectory(Path.Combine(f.Game.Root, "preset-a867a4"));
        File.WriteAllText(f.Game.GameInfoPath, File.ReadAllText(f.Game.GameInfoPath).Replace("\t\t\tGame\t\t\t\tupdate", "\t\t\tGame\t\t\t\tpreset-a867a4\n\t\t\tGame\t\t\t\tupdate", StringComparison.Ordinal));
        Assert.Equal(Severity.Warning, Assert.Single(Service(f).Run().Issues).Severity);
    }

    [Fact]
    public void DetectsInterruptedTransactionAndRollsBack()
    {
        using var f = new EngineFixture();
        var tx = f.Journal.Begin("simulada", [f.Game.AddonListPath]);
        tx.Step("editar", () => File.WriteAllText(f.Game.AddonListPath, "roto"));
        tx.SimulateCrash();
        var svc = Service(f);
        var issue = Assert.Single(svc.Run().Issues, i => i.Id.StartsWith("tx:", StringComparison.Ordinal));
        svc.Repair(issue, true);
        Assert.Contains("AddonList", File.ReadAllText(f.Game.AddonListPath), StringComparison.Ordinal);
    }

    [Fact]
    public void DetectsAndCleansAddonListOrphansAndMountLeftovers()
    {
        using var f = new EngineFixture();
        File.WriteAllText(f.Game.AddonListPath, "\"AddonList\"\n{\n\t\"gone.vpk\"\t\t\"1\"\n}\n");
        var editor = GameInfoEditor.Load(f.Game.GameInfoPath);
        editor.AddModLoaderPath(InstallEngine.MountFolderName);
        File.WriteAllText(f.Game.GameInfoPath, editor.Serialize());
        var svc = Service(f);
        var report = svc.Run();

        var orphans = Assert.Single(report.Issues, i => i.Id == "addonlist:orphans");
        var mount = Assert.Single(report.Issues, i => i.Id == "mount:line-without-folder");
        svc.Repair(orphans, false);
        svc.Repair(mount, false);

        Assert.Empty(AddonListFile.Load(f.Game.AddonListPath).Entries);
        Assert.True(svc.Run().Healthy);
    }

    [Fact]
    public void ReportsInvalidVpksAndDuplicates()
    {
        using var f = new EngineFixture();
        File.WriteAllBytes(Path.Combine(f.Game.AddonsDir, "broken.vpk"), new byte[30]);
        var a = f.AddInstalled("a.vpk", b => b.AddText("x.txt", "1"));
        File.Copy(a, Path.Combine(f.Game.AddonsDir, "a_copy.vpk"));
        var issues = Service(f).Run().Issues;
        Assert.Contains(issues, i => i.Id.StartsWith("vpk:invalid:", StringComparison.Ordinal));
        Assert.Contains(issues, i => i.Id.StartsWith("vpk:duplicate:", StringComparison.Ordinal));
    }

    [Fact]
    public void CrashAnalyzerFindsSignaturesAndDumps()
    {
        using var f = new EngineFixture();
        File.WriteAllText(f.Game.ConsoleLogPath, "ok\nHost_Error: Bad model\nError loading model models/x.mdl\n");
        File.WriteAllText(Path.Combine(f.Game.Root, "crash_1.mdmp"), "dump");
        var issues = CrashAnalyzer.Analyze(f.Game);
        Assert.Equal(3, issues.Count);
        Assert.Contains(issues, i => i.Id == "crash:dump:crash_1.mdmp");
    }

    [Fact]
    public void RepairWithoutActionIsRejected()
    {
        using var f = new EngineFixture();
        var info = new DiagnosticIssue("x", Severity.Info, "t", "d");
        Assert.Throws<ModLoaderException>(() => Service(f).Repair(info, true));
    }
}
