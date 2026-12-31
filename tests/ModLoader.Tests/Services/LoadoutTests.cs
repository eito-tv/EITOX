using ModLoader.Core;
using ModLoader.Modpacks;
using ModLoader.Services;
using ModLoader.Services.Flashlight;
using ModLoader.Services.OwnMods;
using ModLoader.Tests.Install;
using ModLoader.Tests.TestSupport;

namespace ModLoader.Tests.Services;

/// <summary>«La mesa» on the home page: what the player takes to the next match, read from the game itself.</summary>
public class LoadoutTests
{
    private static async Task<Loadout> ReadAsync(EngineFixture f)
    {
        using var ctx = ModLoaderContext.Create(f.Paths, new FakeSteam.FakeRegistry(null), f.Monitor);
        ctx.SetCustomGamePath(f.Game.Root);
        return LoadoutReader.Read(ctx, await ctx.ScanLibraryAsync());
    }

    private static void WriteAutoexec(EngineFixture f, string text)
    {
        Directory.CreateDirectory(f.Game.CfgDir);
        File.WriteAllText(Path.Combine(f.Game.CfgDir, "autoexec.cfg"), text);
    }

    [Fact]
    public void WithoutAGameTheTableIsEmpty()
    {
        using var f = new EngineFixture();
        using var ctx = ModLoaderContext.Create(f.Paths, new FakeSteam.FakeRegistry(null), f.Monitor);
        Assert.Null(ctx.GameServices);
        Assert.Same(Loadout.Empty, LoadoutReader.Read(ctx, []));
    }

    [Fact]
    public async Task ACleanGameHasNothingEquippedAndNothingToWarnAbout()
    {
        using var f = new EngineFixture();

        var table = await ReadAsync(f);

        Assert.Null(table.PackageName);
        Assert.Equal(0, table.ModCount);
        Assert.Null(table.SprayName);
        Assert.Null(table.Crosshair);
        Assert.Null(table.Flashlight.Name);
        Assert.Null(table.BackgroundName);
        Assert.Empty(table.Warnings);
    }

    [Fact]
    public async Task TheCrosshairComesFromTheAutoexec()
    {
        using var f = new EngineFixture();
        WriteAutoexec(f, "cl_crosshair_red 10\ncl_crosshair_green 200\ncl_crosshair_blue 30\ncl_crosshair_alpha 255\ncl_crosshair_thickness 2\n// nota\nvoice_enable 1\n");

        var table = await ReadAsync(f);

        Assert.Equal(new GameCrosshairLook(10, 200, 30, 255, 2, Visible: true), table.Crosshair);
    }

    [Fact]
    public async Task DamagedNotesOrADamagedGameAreSaidBeforeInvitingToStart()
    {
        using var f = new EngineFixture();
        f.AddInstalled("a.vpk", b => b.AddText("a.txt", "1"));
        f.Engine.Mount(f.Scan());
        File.WriteAllText(Path.Combine(f.Paths.Config, "ownership.json"), "{ roto");
        Assert.Equal([LoadoutWarning.NotesDamaged], (await ReadAsync(f)).Warnings);

        File.Delete(Path.Combine(f.Paths.Config, "ownership.json"));
        File.WriteAllText(f.Game.GameInfoPath, string.Empty);
        Assert.Equal([LoadoutWarning.GameDamaged], (await ReadAsync(f)).Warnings);
    }

    [Fact]
    public void TheEquippedSprayIsTheOneTheGameUses()
    {
        using var f = new EngineFixture();
        WriteAutoexec(f, "cl_crosshair_red 10\n");
        using var ctx = ModLoaderContext.Create(f.Paths, new FakeSteam.FakeRegistry(null), f.Monitor);
        ctx.SetCustomGamePath(f.Game.Root);
        ctx.RequireGame().SpraySelection.Use("mi_spray");

        Assert.Equal("mi_spray", LoadoutReader.Read(ctx, []).SprayName);

        // One of those the game brings: the slot is empty until the player makes theirs.
        ctx.RequireGame().SpraySelection.Use("spray_stencil_coach_01");
        Assert.Null(LoadoutReader.Read(ctx, []).SprayName);
    }

    [Fact]
    public async Task APackageShowsItsModsAndAHalfRemovedOneIsAWarning()
    {
        using var f = new EngineFixture();
        f.AddInstalled("uno.vpk", b => b.AddText("a.txt", "a"));
        f.AddInstalled("dos.vpk", b => b.AddText("b.txt", "b"));
        f.Engine.Mount(f.Scan());

        var table = await ReadAsync(f);
        Assert.Equal(2, table.ModCount);
        Assert.Empty(table.Warnings);

        // Someone puts the original gameinfo.txt back by hand: the game no longer reads the package.
        var gameInfo = Path.Combine(f.Game.GameDir, "gameinfo.txt");
        File.WriteAllLines(gameInfo, File.ReadAllLines(gameInfo).Where(l => !l.Contains("ModLoader", StringComparison.OrdinalIgnoreCase) && !l.Contains("mods", StringComparison.OrdinalIgnoreCase)));

        Assert.Equal([LoadoutWarning.ModsNotUsed], (await ReadAsync(f)).Warnings);
    }

    /// <summary>#38: the files deleted by hand, with the package still in the game. Saying «Sin mods puestos» would not be true.</summary>
    [Fact]
    public async Task ModsDeletedByHandWhileInTheGameAreAWarningThatRepairSolves()
    {
        using var f = new EngineFixture();
        var asItCame = File.ReadAllText(f.Game.GameInfoPath);
        f.AddInstalled("uno.vpk", b => b.AddText("a.txt", "a"));
        f.AddInstalled("dos.vpk", b => b.AddText("b.txt", "b"));
        f.Engine.Mount(f.Scan());

        File.Delete(Path.Combine(f.Game.AddonsDir, "uno.vpk"));
        Assert.Empty((await ReadAsync(f)).Warnings); // one is still there: the library shows the package

        File.Delete(Path.Combine(f.Game.AddonsDir, "dos.vpk"));
        Assert.Equal([LoadoutWarning.ModsGone], (await ReadAsync(f)).Warnings);

        using var ctx = ModLoaderContext.Create(f.Paths, new FakeSteam.FakeRegistry(null), f.Monitor);
        ctx.SetCustomGamePath(f.Game.Root);
        var health = ctx.RequireGame().Diagnostics;
        var issue = Assert.Single(health.Run([]).Issues, i => i.Id == "mount:mods-gone");
        Assert.False(issue.IsEasy); // «Revisar y arreglar» promises that the mods stay: this one is asked
        health.Repair(issue, userConfirmed: true);

        Assert.Equal(asItCame, File.ReadAllText(f.Game.GameInfoPath));
        Assert.False(f.Engine.GetMountState().FolderPresent);
        Assert.Empty((await ReadAsync(f)).Warnings);
    }

    /// <summary>The same answer as «Paquetes», also for the packages of older versions. A package has its own order, not the library's.</summary>
    [Theory]
    [InlineData(LoadMode.SearchPath)]
    [InlineData(LoadMode.Addons)]
    public async Task ThePackageInUseIsCalledByItsName(LoadMode mode)
    {
        using var f = new EngineFixture();
        f.AddInstalled("a.vpk", b => b.AddText("a.txt", "a"));
        f.AddInstalled("b.vpk", b => b.AddText("b.txt", "b"));
        using var ctx = ModLoaderContext.Create(f.Paths, new FakeSteam.FakeRegistry(null), f.Monitor);
        ctx.SetCustomGamePath(f.Game.Root);
        var mods = await ctx.ScanLibraryAsync();
        var night = new Profile { Name = "Noche", Mode = mode, Mods = [.. mods.OrderByDescending(m => m.FileName).Select(m => ModRef.From(m))] };
        ctx.Profiles.Create(night);
        var packages = ctx.RequireGame().Packages;
        packages.Activate(night, packages.PlanActivation(night, mods));

        var table = LoadoutReader.Read(ctx, await ctx.ScanLibraryAsync());
        Assert.Equal("Noche", table.PackageName);
        Assert.Null(table.PackageCover);

        // Its own cover, or else the picture of the first of its mods that has one, as in «Paquetes».
        var photo = Path.ChangeExtension(mods.First(m => m.FileName == "a.vpk").FullPath, ".jpg");
        File.WriteAllBytes(photo, [1]);
        Assert.Equal(photo, LoadoutReader.Read(ctx, await ctx.ScanLibraryAsync()).PackageCover);
        var cover = f.Dir.Combine("mia.png");
        File.WriteAllBytes(cover, [2]);
        ctx.Profiles.SetCover(night, cover);
        Assert.Equal(ctx.Profiles.CoverPath(night), LoadoutReader.Read(ctx, await ctx.ScanLibraryAsync()).PackageCover);
    }

    [Fact]
    public async Task TheFlashlightInUseIsCalledByItsName()
    {
        using var f = new EngineFixture();
        byte[] light = [7, 7, 7];
        f.AddInstalled("faro.vpk", b => b.Add("vtf", "materials/effects", "flashlight001", light));
        f.Engine.Mount(f.Scan());
        using var ctx = ModLoaderContext.Create(f.Paths, new FakeSteam.FakeRegistry(null), f.Monitor);
        ctx.SetCustomGamePath(f.Game.Root);
        var mods = await ctx.ScanLibraryAsync();
        Assert.Equal(mods.Single().DisplayTitle, LoadoutReader.Read(ctx, mods).Flashlight.Name);

        // The same light, made here: it is called as the player called it.
        ctx.Flashlights.Save(new FlashlightDesign { Id = OwnDesign.NewId(), Name = "Mi faro" }, new Dictionary<string, byte[]>(), light, [1]);
        Assert.Equal("Mi faro", LoadoutReader.Read(ctx, mods).Flashlight.Name);
    }
}
