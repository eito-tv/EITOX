using ModLoader.Core;
using ModLoader.Diagnostics;
using ModLoader.Install;
using ModLoader.Library;
using ModLoader.Logging;
using ModLoader.Modpacks;
using ModLoader.Services;
using ModLoader.Tests.TestSupport;

namespace ModLoader.Tests.Install;

/// <summary>#26: EITOX's own record files damaged on disk. They are never treated as empty nor overwritten.</summary>
public class DamagedRecordsTests
{
    private const string Garbage = "{ \"roto\": [";

    private static string Corrupt(EngineFixture f, string fileName)
    {
        var path = Path.Combine(f.Paths.Config, fileName);
        File.WriteAllText(path, Garbage);
        return path;
    }

    private static void AssertKeptAside(string path)
    {
        Assert.Equal(Garbage, File.ReadAllText(path));
        var copy = Assert.Single(Directory.EnumerateFiles(Path.GetDirectoryName(path)!, Path.GetFileName(path) + ".corrupt-*"));
        Assert.Equal(Garbage, File.ReadAllText(copy));
    }

    private static InstallEngine EngineWith(EngineFixture f, OwnershipRegistry ownership) =>
        new(f.Game, f.Journal, f.Backups, f.Trash, ownership, f.Monitor, f.Log);

    [Fact]
    public void DamagedOwnershipStillStartsButBlocksEveryGameOperation()
    {
        using var f = new EngineFixture();
        f.AddInstalled("instalado.vpk", b => b.AddText("a.txt", "a"));
        var path = Corrupt(f, "ownership.json");

        using (var ctx = ModLoaderContext.Create(f.Paths, new FakeSteam.FakeRegistry(null), f.Monitor))
        {
            Assert.NotEmpty(ctx.Ownership.Damaged);
        }

        var engine = EngineWith(f, new OwnershipRegistry(f.Paths, f.Log));
        var mods = f.Scan();
        var plan = engine.PlanInstall(f.Source("nuevo.vpk", b => b.AddText("b.txt", "b")), null, []);
        foreach (var op in new Action[]
                 {
                     () => engine.Install(plan),
                     () => engine.Uninstall(mods[0], userConfirmed: true),
                     () => engine.Mount(mods),
                     () => engine.Unmount(),
                 })
        {
            Assert.Contains("ownership.json", Assert.Throws<ModLoaderException>(op).Message, StringComparison.Ordinal);
        }

        Assert.False(File.Exists(Path.Combine(f.Game.AddonsDir, "nuevo.vpk")));
        Assert.True(File.Exists(Path.Combine(f.Game.AddonsDir, "instalado.vpk")));
        AssertKeptAside(path);
    }

    [Theory]
    [InlineData("versus-package.json")]
    [InlineData("local-copies.json")]
    public void DamagedPackageOrLocalCopiesAreNeverOverwritten(string fileName)
    {
        using var f = new EngineFixture();
        var path = Corrupt(f, fileName);
        var ownership = new OwnershipRegistry(f.Paths, f.Log);

        Assert.Throws<ModLoaderException>(() => ownership.SetPackage(null));
        Assert.Throws<ModLoaderException>(() => ownership.AddLocalCopy(new LocalCopyRecord("w", "w.vpk", f.Game.AddonsDir + "\\l.vpk", "l.vpk", "00", true, DateTimeOffset.Now)));
        Assert.Throws<ModLoaderException>(() => EngineWith(f, ownership).Unmount());

        AssertKeptAside(path);
    }

    [Fact]
    public void DamagedLibraryStartsWithoutFavouritesAndKeepsACopy()
    {
        using var f = new EngineFixture();
        var path = Path.Combine(f.Paths.Library, "library.json");
        File.WriteAllText(path, Garbage);

        var store = new LibraryStore(f.Paths, f.Log);

        Assert.False(store.IsFavorite("workshop/1.vpk"));
        Assert.Equal(Garbage, File.ReadAllText(store.DamagedCopy!));
        Assert.Contains(f.Log.Entries, e => e.Level == LogLevel.Warning && e.Operation == "library");
        store.SetFavorite("workshop/1.vpk", true); // the damaged file may now be replaced: its copy stays
        Assert.Equal(Garbage, File.ReadAllText(store.DamagedCopy!));
    }

    [Fact]
    public void DamagedActiveProfileIsNoneAndOnlyWarns()
    {
        using var f = new EngineFixture();
        Corrupt(f, "active-profile.json");
        var activator = new ProfileActivator(f.Engine, f.Paths, f.Log);

        Assert.Null(activator.ActiveProfileName);
        activator.ForgetIfActive("lo que sea");
        Assert.Contains(f.Log.Entries, e => e.Level == LogLevel.Warning && e.Operation == "profile");
    }

    // Rebuilding is only done after the user confirms a dialog that says what is rebuilt, what is lost and that the copies stay.
    [Fact]
    public void RebuildAsksFirstAndDoesNothingWithoutConfirmation()
    {
        using var f = new EngineFixture();
        var path = Corrupt(f, "ownership.json");
        var ownership = new OwnershipRegistry(f.Paths, f.Log);
        var svc = new DiagnosticsService(f.Game, EngineWith(f, ownership), f.Journal, f.Backups, new LibraryScanner(f.Paths, f.Log), f.Monitor, f.Log);
        var issue = Assert.Single(svc.Run().Issues, i => i.Id == "records:damaged");

        Assert.True(issue.RequiresConfirmation);
        foreach (var said in new[] { "ownership.json", ".corrupt-", "ajenos", "Workshop", "Sin confirmar no se cambia nada" })
        {
            Assert.Contains(said, issue.Confirmation, StringComparison.Ordinal);
        }

        Assert.Equal(ErrorCode.Cancelled, Assert.Throws<ModLoaderException>(() => svc.Repair(issue, userConfirmed: false)).Code);
        Assert.NotEmpty(ownership.Damaged);
        AssertKeptAside(path);
    }

    [Fact]
    public void DiagnosticsShowsTheDamagedRecordAndRebuildsIt()
    {
        using var f = new EngineFixture();
        var path = Corrupt(f, "ownership.json");
        var ownership = new OwnershipRegistry(f.Paths, f.Log);
        var engine = EngineWith(f, ownership);
        var svc = new DiagnosticsService(f.Game, engine, f.Journal, f.Backups, new LibraryScanner(f.Paths, f.Log), f.Monitor, f.Log);

        var issue = Assert.Single(svc.Run().Issues, i => i.Id == "records:damaged");
        Assert.Equal(Severity.Error, issue.Severity);
        Assert.Equal("Reconstruir registro", issue.RepairLabel);
        svc.Repair(issue, userConfirmed: true);

        Assert.Empty(ownership.Damaged);
        Assert.DoesNotContain(svc.Run().Issues, i => i.Id == "records:damaged");
        engine.Install(engine.PlanInstall(f.Source("nuevo.vpk", b => b.AddText("b.txt", "b")), null, []));
        Assert.Single(Directory.EnumerateFiles(f.Paths.Config, "ownership.json.corrupt-*"));
        Assert.NotEqual(Garbage, File.ReadAllText(path));
    }
}
