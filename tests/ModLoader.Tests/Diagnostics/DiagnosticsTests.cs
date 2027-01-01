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
    public void NamesThePackagedModWhoseModelTheGameRejected()
    {
        using var f = new EngineFixture();
        f.AddInstalled("smg.vpk", b => b.AddText("models/v_models/v_smg.mdl", "m").AddText("models/v_models/v_smg.vvd", "v"));
        f.AddInstalled("other.vpk", b => b.AddText("models/other.mdl", "o"));
        var mods = f.Scan();
        f.Engine.ApplyVersusSet(mods, [], mods);
        File.WriteAllText(f.Game.ConsoleLogPath, "Error Vertex File for 'v_models\\v_smg.mdl' checksum -1112020251 should be -205901091\n");

        var issue = Assert.Single(Service(f).Run(f.Scan()).Issues, i => i.Id.StartsWith("model:rejected:", StringComparison.Ordinal));
        Assert.Equal("model:rejected:local/smg.vpk", issue.Id);
    }

    [Fact]
    public void RenamedInfectedVisionIsReportedAndOnlyRestoredOnConfirmation()
    {
        using var f = new EngineFixture();
        var dir = Path.Combine(f.Game.GameDir, "materials", "correction");
        Directory.CreateDirectory(dir);
        File.WriteAllBytes(Path.Combine(dir, "infected.raw.disabled"), new byte[98304]);
        File.WriteAllBytes(Path.Combine(dir, "ghost.raw"), new byte[98304]);
        File.WriteAllBytes(Path.Combine(dir, "ghost.pwl.raw"), new byte[98304]);
        File.WriteAllBytes(Path.Combine(dir, "infected.pwl.raw"), new byte[98304]);
        var svc = Service(f);

        var issue = Assert.Single(svc.Run().Issues, i => i.Id == "vision:disabled");
        Assert.True(issue.RequiresConfirmation);
        Assert.Throws<ModLoaderException>(() => svc.Repair(issue, userConfirmed: false));
        Assert.False(File.Exists(Path.Combine(dir, "infected.raw")));

        svc.Repair(issue, userConfirmed: true);
        Assert.True(File.Exists(Path.Combine(dir, "infected.raw")));
        Assert.DoesNotContain(svc.Run().Issues, i => i.Id == "vision:disabled");
        // The repair goes through the journal like every other change to the game folder (A8): a backup set proves it.
        Assert.Contains(f.Backups.List(), s => s.Label.Contains("visión de infectado", StringComparison.OrdinalIgnoreCase));
        Assert.Empty(f.Journal.FindInterrupted());
    }

    [Fact]
    public void OnlyRecentCrashDumpsAreReported()
    {
        using var f = new EngineFixture();
        var old = Path.Combine(f.Game.Root, "left4dead2_crash_old.mdmp");
        var recent = Path.Combine(f.Game.Root, "left4dead2_crash_new.mdmp");
        File.WriteAllText(old, "x");
        File.WriteAllText(recent, "x");
        var now = new DateTime(2026, 11, 13, 12, 0, 0, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(old, now - TimeSpan.FromDays(60));
        File.SetLastWriteTimeUtc(recent, now - TimeSpan.FromDays(2));

        var issues = CrashAnalyzer.Analyze(f.Game, nowUtc: now);
        Assert.Single(issues, i => i.Id == "crash:dump:left4dead2_crash_new.mdmp");
        Assert.DoesNotContain(issues, i => i.Id == "crash:dump:left4dead2_crash_old.mdmp");
    }

    [Fact]
    public void LostMarksAreReportedAndRepairedAutomatically()
    {
        using var f = new EngineFixture();
        f.AddInstalled("a.vpk", b => b.AddText("models/a.mdl", "a"));
        var mods = f.Scan();
        f.Engine.ApplyVersusSet(mods, [], mods);
        File.Delete(Path.Combine(f.Engine.MountDir, InstallEngine.MountMarkerName));
        var svc = Service(f);

        var issue = Assert.Single(svc.Run().Issues, i => i.Id == "mount:marks-lost");
        svc.Repair(issue, userConfirmed: false);
        Assert.DoesNotContain(svc.Run().Issues, i => i.Id == "mount:marks-lost");
    }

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

    // H-2: an operation that could not be rolled back is shown as a warning and its files can go back to the baseline copy.
    [Fact]
    public void AbandonedTransactionIsShownAndRestoresTheOriginal()
    {
        using var f = new EngineFixture();
        var original = File.ReadAllText(f.Game.AddonListPath);
        var tx = f.Journal.Begin("sin respaldo", [f.Game.AddonListPath], baseline: true);
        tx.Step("editar", () => File.WriteAllText(f.Game.AddonListPath, "roto"));
        tx.SimulateCrash();
        Directory.Delete(Path.Combine(f.Paths.Backups, tx.Record.BackupSetId), recursive: true);
        Assert.Throws<ModLoaderException>(() => f.Journal.Rollback(Assert.Single(f.Journal.FindInterrupted())));

        var svc = Service(f);
        var issue = Assert.Single(svc.Run().Issues, i => i.Id.StartsWith("tx-abandoned:", StringComparison.Ordinal));
        Assert.Equal(Severity.Warning, issue.Severity);
        Assert.Equal("Restaurar original", issue.RepairLabel);
        svc.Repair(issue, true);
        Assert.Equal(original, File.ReadAllText(f.Game.AddonListPath));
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

    /// <summary>The page ticks a short list of things looked at: every problem has to count against one of them.</summary>
    [Theory]
    [InlineData("tx:1", HealthArea.Changes)]
    [InlineData("tx-abandoned:1", HealthArea.Changes)]
    [InlineData("records:damaged", HealthArea.Changes)]
    [InlineData("library:damaged", HealthArea.Changes)]
    [InlineData("gameinfo:unreadable", HealthArea.Game)]
    [InlineData("vision:disabled", HealthArea.Game)]
    [InlineData("mount:marks-lost", HealthArea.Package)]
    [InlineData("mount:mods-gone", HealthArea.Package)]
    [InlineData("addonlist:orphans", HealthArea.Game)]
    [InlineData("vpk:invalid:x", HealthArea.Mods)]
    [InlineData("model:rejected:x", HealthArea.Mods)]
    [InlineData("conflict:x", HealthArea.Mods)]
    [InlineData("env:space", HealthArea.Computer)]
    [InlineData("crash:dump:x", HealthArea.Crashes)]
    [InlineData("algo-nuevo", HealthArea.Game)]
    public void EveryIssueBelongsToOneOfTheThingsLookedAt(string id, HealthArea area) =>
        Assert.Equal(area, new DiagnosticIssue(id, Severity.Info, "t", "d").Area);

    [Fact]
    public void AnAreaIsAsBadAsItsWorstIssueAndNotesDoNotCount()
    {
        var report = new DiagnosticReport(DateTimeOffset.Now,
        [
            new("vpk:duplicate:x", Severity.Info, "t", "d"),
            new("env:space", Severity.Warning, "t", "d"),
            new("env:readonly", Severity.Error, "t", "d"),
        ]);
        Assert.Equal(Severity.Info, report.Worst(HealthArea.Mods));
        Assert.Equal(Severity.Info, report.Worst(HealthArea.Crashes));
        Assert.Equal(Severity.Error, report.Worst(HealthArea.Computer));
    }
}
