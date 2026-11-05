using ModLoader.Core;
using ModLoader.Diagnostics;
using ModLoader.Library;
using ModLoader.Modpacks;

namespace ModLoader.Tests.Install;

/// <summary>Regression tests for audit findings A4–A9 and conflicts in diagnostics.</summary>
public class AuditFixTests2
{
    private static int JournalRecords(EngineFixture f, string name) =>
        f.Log.Entries.Count(e => e.Operation == "tx" && e.Message == $"Inicio: {name}");

    [Fact]
    public void A4_AddonsProfileIsAppliedInOneTransaction()
    {
        using var f = new EngineFixture();
        f.AddInstalled("a.vpk", b => b.AddText("a.txt", "1"));
        f.AddInstalled("b.vpk", b => b.AddText("b.txt", "2"));
        f.AddInstalled("c.vpk", b => b.AddText("c.txt", "3"));
        var lib = f.Scan();
        f.Engine.SetEnabled(lib.Where(m => m.FileName == "c.vpk").ToList(), true);
        lib = f.Scan();
        var profile = new Profile { Name = "AB", Mods = [.. lib.Where(m => m.FileName != "c.vpk").Select(m => ModRef.From(m))] };

        var txBefore = f.Log.Entries.Count(e => e.Operation == "tx" && e.Message.StartsWith("Inicio:", StringComparison.Ordinal));
        new ProfileActivator(f.Engine, f.Paths, f.Log).Activate(ProfileActivator.Plan(profile, lib));

        Assert.Equal(1, JournalRecords(f, "Aplicar perfil «AB»"));
        Assert.Equal(txBefore + 1, f.Log.Entries.Count(e => e.Operation == "tx" && e.Message.StartsWith("Inicio:", StringComparison.Ordinal)));
        var list = AddonListFile.Load(f.Game.AddonListPath);
        Assert.True(list.Get("a.vpk"));
        Assert.True(list.Get("b.vpk"));
        Assert.False(list.Get("c.vpk"));
    }

    [Fact]
    public void A4_SwitchingFromSearchPathToAddonsProfileLeavesExactlyTheProfileEnabled()
    {
        using var f = new EngineFixture();
        f.AddInstalled("a.vpk", b => b.AddText("a.txt", "1"));
        f.AddInstalled("b.vpk", b => b.AddText("b.txt", "2"));
        var lib = f.Scan();
        f.Engine.SetEnabled(lib, true);
        lib = f.Scan();
        var activator = new ProfileActivator(f.Engine, f.Paths, f.Log);
        var sp = new Profile { Name = "SP", Mode = LoadMode.SearchPath, Mods = [.. lib.Select(m => ModRef.From(m))] };
        activator.Activate(ProfileActivator.Plan(sp, lib));
        lib = f.Scan(); // both now disabled in addonlist by the mount

        var onlyA = new Profile { Name = "A", Mods = [ModRef.From(lib.Single(m => m.FileName == "a.vpk"))] };
        activator.Activate(ProfileActivator.Plan(onlyA, lib)); // stale scan on purpose: unmount re-enables b

        var list = AddonListFile.Load(f.Game.AddonListPath);
        Assert.True(list.Get("a.vpk"));
        Assert.False(list.Get("b.vpk"));
        Assert.False(f.Engine.GetMountState().LinePresent);
    }

    [Fact]
    public void A5_MountDisablesServedModsInAddonListAndUnmountRestoresThem()
    {
        using var f = new EngineFixture();
        f.AddInstalled("a.vpk", b => b.AddText("a.txt", "1"));
        f.AddInstalled("b.vpk", b => b.AddText("b.txt", "2"));
        f.AddInstalled("other.vpk", b => b.AddText("o.txt", "3"));
        var lib = f.Scan();
        f.Engine.SetEnabled(lib.Where(m => m.FileName != "b.vpk").ToList(), true); // a and other enabled, b not
        var original = File.ReadAllText(f.Game.AddonListPath);
        lib = f.Scan();

        f.Engine.Mount([.. lib.Where(m => m.FileName is "a.vpk" or "b.vpk")]);
        var mounted = AddonListFile.Load(f.Game.AddonListPath);
        Assert.False(mounted.Get("a.vpk"));      // served by the pak → off, no double load
        Assert.Null(mounted.Get("b.vpk"));       // was not listed → untouched
        Assert.True(mounted.Get("other.vpk"));   // not part of the mount → untouched

        f.Engine.Unmount();
        Assert.Equal(original, File.ReadAllText(f.Game.AddonListPath));
    }

    [Fact]
    public void A5_RemountWithDifferentSetGivesBackPreviouslyDisabledMods()
    {
        using var f = new EngineFixture();
        f.AddInstalled("a.vpk", b => b.AddText("a.txt", "1"));
        f.AddInstalled("b.vpk", b => b.AddText("b.txt", "2"));
        var lib = f.Scan();
        f.Engine.SetEnabled(lib, true);
        lib = f.Scan();

        f.Engine.Mount([lib.Single(m => m.FileName == "a.vpk")]);
        f.Engine.Mount([lib.Single(m => m.FileName == "b.vpk")]);

        var list = AddonListFile.Load(f.Game.AddonListPath);
        Assert.True(list.Get("a.vpk"));
        Assert.False(list.Get("b.vpk"));
        f.Engine.Unmount();
        Assert.True(AddonListFile.Load(f.Game.AddonListPath).Get("b.vpk"));
    }

    [Fact]
    public void A5_LegacyMarkerFormatIsStillRead()
    {
        using var f = new EngineFixture();
        f.AddInstalled("a.vpk", b => b.AddText("a.txt", "1"));
        f.Engine.Mount(f.Scan());
        File.WriteAllText(Path.Combine(f.Engine.MountDir, ModLoader.Install.InstallEngine.MountMarkerName), "[\"local/a.vpk\"]");
        Assert.Equal(["local/a.vpk"], f.Engine.GetMountState().ModIds);
        f.Engine.Unmount();
        Assert.Empty(Directory.EnumerateFileSystemEntries(f.Engine.MountDir)); // the mods folder stays, without EITOX's files
    }

    [Fact]
    public void A6_RestoreSpecificBackupIsConfirmedReversibleAndConfinedToTheGame()
    {
        using var f = new EngineFixture();
        f.AddInstalled("a.vpk", b => b.AddText("a.txt", "1"));
        var lib = f.Scan();
        f.Engine.SetEnabled(lib, true);
        var afterEnable = File.ReadAllText(f.Game.AddonListPath);
        f.Engine.SetEnabled(lib, false);
        var afterDisable = File.ReadAllText(f.Game.AddonListPath);
        var beforeDisable = f.Backups.List().First(s => s.Label == "Antes de: Desactivar mods");

        Assert.Throws<ModLoaderException>(() => f.Engine.RestoreBackup(beforeDisable, userConfirmed: false));
        f.Engine.RestoreBackup(beforeDisable, userConfirmed: true);
        Assert.Equal(afterEnable, File.ReadAllText(f.Game.AddonListPath));

        var undo = f.Backups.List().First(s => s.Label.StartsWith("Antes de: Restaurar respaldo", StringComparison.Ordinal));
        f.Backups.Restore(undo);
        Assert.Equal(afterDisable, File.ReadAllText(f.Game.AddonListPath));

        var outside = f.Backups.Snapshot("fuera", [f.Dir.WriteFile("fuera.txt", "x")]);
        Assert.Equal(ErrorCode.PathOutsideRoot, Assert.Throws<ModLoaderException>(() => f.Engine.RestoreBackup(outside, true)).Code);
    }

    [Fact]
    public void A8_DeletedProfileIsNoLongerReportedActive()
    {
        using var f = new EngineFixture();
        f.AddInstalled("a.vpk", b => b.AddText("a.txt", "1"));
        var lib = f.Scan();
        var activator = new ProfileActivator(f.Engine, f.Paths, f.Log);
        var store = new ProfileStore(f.Paths);
        var p = new Profile { Name = "Borrar", Mods = [ModRef.From(lib[0])] };
        store.Save(p);
        activator.Activate(ProfileActivator.Plan(p, lib));
        Assert.Equal("Borrar", activator.ActiveProfileName);

        activator.ForgetIfActive("Otro");
        Assert.Equal("Borrar", activator.ActiveProfileName);
        store.Delete("Borrar", userConfirmed: true);
        activator.ForgetIfActive("Borrar");
        Assert.Null(activator.ActiveProfileName);
    }

    [Fact]
    public void A9_DiagnosticsReusesAnAlreadyScannedLibrary()
    {
        using var f = new EngineFixture();
        f.AddInstalled("a.vpk", b => b.AddText("a.txt", "1"));
        var scanner = new LibraryScanner(f.Paths, f.Log);
        var lib = scanner.Scan(f.Game);
        var scansBefore = f.Log.Entries.Count(e => e.Operation == "library");
        new DiagnosticsService(f.Game, f.Engine, f.Journal, f.Backups, scanner, f.Monitor, f.Log).Run(lib);
        Assert.Equal(scansBefore, f.Log.Entries.Count(e => e.Operation == "library"));
    }

    [Fact]
    public void Diagnostics_ReportsConflictsBetweenEnabledModsAsInformation()
    {
        using var f = new EngineFixture();
        f.AddInstalled("a.vpk", b => b.AddText("models/survivors/coach.mdl", "a"));
        f.AddInstalled("b.vpk", b => b.AddText("models/survivors/coach.mdl", "b"));
        f.Engine.SetEnabled(f.Scan(), true);
        var report = new DiagnosticsService(f.Game, f.Engine, f.Journal, f.Backups, new LibraryScanner(f.Paths, f.Log), f.Monitor, f.Log).Run();
        var conflict = Assert.Single(report.Issues, i => i.Id.StartsWith("conflict:", StringComparison.Ordinal));
        Assert.Equal(Severity.Info, conflict.Severity);
        Assert.True(report.Healthy);
    }
}
