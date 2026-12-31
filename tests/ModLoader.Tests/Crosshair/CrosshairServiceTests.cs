using System.Text;
using ModLoader.Core;
using ModLoader.Install;
using ModLoader.Library;
using ModLoader.Modpacks;
using ModLoader.Services;
using ModLoader.Services.Crosshair;
using ModLoader.Services.OwnMods;
using ModLoader.Sprays;
using ModLoader.Tests.TestSupport;
using ModLoader.Vpk;

namespace ModLoader.Tests.Crosshair;

/// <summary>Every case of docs/planes/linterna-y-mira.md: who has what, and what the game ends up with.</summary>
public sealed class CrosshairServiceTests : IDisposable
{
    private const string Speed = "\t\"Velocidad\"\n\t{\n\t\t\"ControlName\" \"ImagePanel\"\n\t\t\"xpos\" \"r84\"\n\t\t\"ypos\" \"r60\"\n\t\t\"wide\" \"80\"\n\t\t\"tall\" \"20\"\n\t}\n";
    private const string Dot = "\t\"CustomCrosshair\"\n\t{\n\t\t\"ControlName\" \"ImagePanel\"\n\t\t\"xpos\" \"c-25\"\n\t\t\"ypos\" \"c-25\"\n\t\t\"wide\" \"50\"\n\t\t\"tall\" \"50\"\n\t\t\"visible\" \"1\"\n\t\t\"image\" \"gfx\\vgui\\punto\"\n\t}\n";

    private readonly TempDir _dir = new();
    private readonly Monitor_ _monitor = new();
    private readonly ModLoaderContext _context;

    public CrosshairServiceTests()
    {
        var steam = FakeSteam.CreateSteam(_dir);
        var root = FakeSteam.CreateGame(steam);
        // The game has one with the name the mods use, that is not drawn.
        Layout(new RawVpkBuilder()).AddText("materials/vgui/gfx/vgui/punto.vmt", "UnlitGeneric\r\n{\r\n$no_draw 1\r\n$basetexture \"vgui\\gfx\\vgui\\punto\"\r\n}\r\n")
            .Add("vtf", "materials/vgui/gfx/vgui", "punto", Picture(1)).Build(Path.Combine(root, "left4dead2", "pak01_dir.vpk"));
        File.WriteAllText(Path.Combine(root, "left4dead2", "addonlist.txt"), "\"AddonList\"\n{\n}\n");
        _context = ModLoaderContext.Create(new AppDataPaths(_dir.Combine("app")), new FakeSteam.FakeRegistry(steam), _monitor);
    }

    private sealed class Monitor_ : IGameProcessMonitor
    {
        public bool Running { get; set; }

        public bool IsGameRunning() => Running;
    }

    public void Dispose()
    {
        _context.Dispose();
        _dir.Dispose();
    }

    private static RawVpkBuilder Layout(RawVpkBuilder b, params string[] parts) => b.AddText(HudCrosshair.LayoutPath, $"\"x.res\"\n{{\n\t\"image1\"\n\t{{\n\t\t\"xpos\" \"0\"\n\t}}\n{string.Concat(parts)}}}\n");

    /// <summary>As the ones of the Workshop: its picture through a material.</summary>
    private static void DotMod(RawVpkBuilder b) => Layout(b, Dot).AddText("materials/vgui/gfx/vgui/punto.vmt", "\"UnlitGeneric\"\n{\n\t//\"$basetexture\" \"otra\"\n\t\"$baseTexture\" \"crosshairs\\Punto\"\n}\n")
        .Add("vtf", "materials/crosshairs", "punto", Picture(80));

    private static byte[] Picture(byte value) => VtfFile.Write([RgbaImage.Solid(16, 16, value, value, value)], VtfFormat.Bgra8888, true);

    private static CrosshairTexture Mine { get; } = new("Mi mira", 32, Picture(200), null);
    private static CrosshairTexture Other { get; } = new("Otra", 16, Picture(90), null);

    private GameServices Services => _context.RequireGame();
    private CrosshairService Crosshair => Services.Crosshair;
    private string Addons => Services.Game.AddonsDir;
    private string Pak => Path.Combine(Services.Game.Root, "mods", "pak01_dir.vpk");
    private string MineFile => Path.Combine(Addons, EitoxAddons.CrosshairFileName);
    private bool? InList(string key) => AddonListFile.Load(Services.Game.AddonListPath).Get(key);
    private string? GamesOwn => Services.Autoexec.Read().Document.GetEffective("crosshair");

    private void Mod(string file, Action<RawVpkBuilder> fill, bool on = false)
    {
        var b = new RawVpkBuilder().AddText("addoninfo.txt", $"\"AddonInfo\"\n{{\n\t\"addontitle\" \"{Path.GetFileNameWithoutExtension(file)}\"\n}}\n");
        fill(b);
        b.Build(Path.Combine(Addons, file));
        if (on)
        {
            var list = AddonListFile.Load(Services.Game.AddonListPath);
            list.Set(file, true);
            list.Save(Services.Game.AddonListPath);
        }
    }

    private Task<IReadOnlyList<ModRecord>> Scan() => _context.ScanLibraryAsync();

    private async Task Package(params string[] files)
    {
        var mods = await Scan();
        Services.Engine.ApplyVersusPlan(Services.Engine.PlanVersus([.. files.Select(f => mods.Single(m => m.FileName == f))], [], mods));
    }

    private byte[]? InPackage(string path)
    {
        var pak = VpkArchive.Open(Pak);
        return pak.Find(path) is { } entry ? pak.ReadEntry(entry, VpkArchive.MaxImageBytes) : null;
    }

    /// <summary>The pictures in the middle of the screen.</summary>
    private string[] Seen() => File.Exists(Pak) && InPackage(HudCrosshair.LayoutPath) is { } layout ? [.. HudCrosshair.Read(layout)!.Select(p => p.Image ?? string.Empty)] : [];

    private bool HasSpeed() => Encoding.Latin1.GetString(InPackage(HudCrosshair.LayoutPath)!).Contains(Speed, StringComparison.Ordinal);

    private async Task<PartState> State() => Crosshair.Read(await Scan());

    [Fact]
    public async Task WithoutAnythingItMakesAPackageAndSwitchesOffTheGames()
    {
        Assert.Equal(PartState.None, (await State()).Shown);
        Assert.True(Crosshair.IsTheGamesOn());

        var result = await Crosshair.UseAsync(Mine);

        Assert.True(result.CreatedPackage);
        Assert.Null(result.Problem);
        Assert.Equal(["eitox/mira"], Seen());
        Assert.Equal(Mine.Texture, InPackage("materials/vgui/eitox/mira.vtf"));
        Assert.Equal("0", GamesOwn);
        Assert.Equal(CrosshairService.CrcOf(Mine), (await State()).Shown);
        Assert.True((await State()).IsOurs);
        Assert.Equal("Mira: Mi mira", (await Scan()).Single().DisplayTitle);
        Assert.False(InList(EitoxAddons.CrosshairFileName));
    }

    [Fact]
    public async Task ItIsPutInTheFileOfTheModThatChangesTheInterface()
    {
        Mod("velocidad.vpk", b => Layout(b, Speed));
        await Package("velocidad.vpk");
        Assert.Empty(Crosshair.Plan(await Scan(), CrosshairService.CrcOf(Mine)).Replaces);

        await Crosshair.UseAsync(Mine);

        Assert.Equal(["eitox/mira"], Seen());
        Assert.True(HasSpeed());
        Assert.Equal(CrosshairService.CrcOf(Mine), (await State()).Shown);
        Assert.Empty(ConflictDetector.FindConflicts(await Scan())); // both are seen: there is nothing to choose
    }

    [Fact]
    public async Task TheOneOfAModIsSaidAndCoveredButNotTakenOut()
    {
        Mod("punto.vpk", DotMod);
        Mod("velocidad.vpk", b => Layout(b, Speed));
        await Package("punto.vpk", "velocidad.vpk");
        Assert.Equal(["punto.vpk"], Crosshair.Plan(await Scan(), CrosshairService.CrcOf(Mine)).Replaces.Select(m => m.FileName));

        await Crosshair.UseAsync(Mine);

        Assert.Equal(["eitox/mira"], Seen());
        Assert.True((await Scan()).Single(m => m.FileName == "punto.vpk").Mounted);
        Assert.Empty(Crosshair.Plan(await Scan(), CrosshairService.CrcOf(Other)).Replaces); // it is ours already
    }

    /// <summary>As some mods of the whole interface: their crosshair is in another file of it.</summary>
    private static void HudMod(RawVpkBuilder b) => b.AddText(Team, $"\"y.res\"\n{{\n{Speed}{Dot.Replace("punto", "otro", StringComparison.Ordinal)}}}\n")
        .AddText("materials/vgui/gfx/vgui/otro.vmt", "\"UnlitGeneric\"\n{\n\t\"$basetexture\" \"crosshairs/otro\"\n}\n").Add("vtf", "materials/crosshairs", "otro", Picture(60))
        .AddText("models/x.mdl", "x");

    private const string Team = "resource/ui/hud/teamdisplayhud.res";

    private string TeamInPackage() => Encoding.Latin1.GetString(InPackage(Team)!);

    [Fact]
    public async Task TheOneOfAModThatPutsItInAnotherFileIsAlsoTakenOffTheScreen()
    {
        Mod("punto.vpk", DotMod);
        Mod("hud.vpk", HudMod);
        await Package("punto.vpk", "hud.vpk");
        Assert.Equal(["punto.vpk", "hud.vpk"], Crosshair.Plan(await Scan(), CrosshairService.CrcOf(Mine)).Replaces.Select(m => m.FileName));

        await Crosshair.UseAsync(Mine);

        Assert.Equal(["eitox/mira"], Seen());
        Assert.DoesNotContain("otro", TeamInPackage(), StringComparison.Ordinal);
        Assert.Contains(Speed, TeamInPackage(), StringComparison.Ordinal);
        Assert.Equal((CrosshairService.CrcOf(Mine), true), ((await State()).Shown, (await State()).IsOurs));

        await Crosshair.UseGameAsync();
        Assert.Empty(Seen());
        Assert.DoesNotContain("otro", TeamInPackage(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task OneOfTwoThatAreSeenAtOnceCanBeKept()
    {
        Mod("punto.vpk", DotMod);
        Mod("hud.vpk", HudMod);
        await Package("punto.vpk", "hud.vpk");

        await Crosshair.UseAsync((await State()).Mods.Single(m => m.Mod.FileName == "hud.vpk"));

        Assert.Equal(["gfx/vgui/otro"], Seen());
        Assert.DoesNotContain("otro", TeamInPackage(), StringComparison.Ordinal);
        Assert.Empty((await State()).Seen);
    }

    [Fact]
    public async Task AnInterfaceWithAPlaceForTheCrosshairOfAnotherModHasNoneOfItsOwn()
    {
        Mod("hud.vpk", b => b.AddText(Team, $"\"y.res\"\n{{\n{Speed}{Dot}").AddText("models/x.mdl", "x")); // without its last brace, as a real one
        Mod("punto.vpk", DotMod);
        await Package("hud.vpk");
        Assert.Equal(CrosshairNow.TheGames, Crosshair.Now(await Scan()));
        Assert.Empty(Crosshair.Plan(await Scan(), CrosshairService.CrcOf(Mine)).Replaces);

        await Package("punto.vpk"); // now both show the same dot
        Assert.Equal(["punto.vpk"], Crosshair.Plan(await Scan(), CrosshairService.CrcOf(Mine)).Replaces.Select(m => m.FileName));

        await Crosshair.UseAsync(Mine);
        Assert.Equal(["eitox/mira"], Seen());
        Assert.DoesNotContain("punto", TeamInPackage(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ALooseInterfaceWithoutCrosshairStaysAsItIs()
    {
        Mod("vida.vpk", b => b.AddText("resource/ui/hud/tankhealth.res", $"\"z.res\"\n{{\n{Speed}}}\n"), on: true);

        await Crosshair.UseAsync(Mine);

        Assert.True(InList("vida.vpk")); // it covers nothing of ours
        Assert.Null(InPackage("resource/ui/hud/tankhealth.res"));
    }

    [Fact]
    public async Task BackToTheOneOfTheMod()
    {
        Mod("punto.vpk", DotMod);
        await Package("punto.vpk");
        await Crosshair.UseAsync(Mine);

        await Crosshair.UseAsync((await State()).Mods.Single());

        Assert.Equal(["gfx/vgui/punto"], Seen());
        Assert.False(File.Exists(MineFile));
        Assert.Equal("0", GamesOwn);
    }

    [Fact]
    public async Task TheOneOfAModThatIsOffWorksWithoutIt()
    {
        Mod("punto.vpk", DotMod);

        await Crosshair.UseAsync((await State()).Mods.Single());

        Assert.Equal(["gfx/vgui/punto"], Seen());
        Assert.Equal(Picture(80), InPackage("materials/crosshairs/punto.vtf"));
        Assert.Equal(["local/" + EitoxAddons.CrosshairFileName], Services.Engine.GetMountState().ModIds);
        var state = await State();
        Assert.Equal(state.Mods.Single().Crc, state.Shown);
    }

    [Fact]
    public async Task BackToTheGamesLeavesNothingBehindAndSwitchesItOn()
    {
        await Crosshair.UseAsync(Mine);

        await Crosshair.UseGameAsync();

        Assert.False(File.Exists(Pak));
        Assert.False(File.Exists(MineFile));
        Assert.Equal("1", GamesOwn);
        Assert.Equal(PartState.None, (await State()).Shown);
    }

    [Fact]
    public async Task BackToTheGamesWithTheOneOfAModInThePackageTakesItOffTheScreen()
    {
        Mod("punto.vpk", b => { DotMod(b); b.AddText("models/x.mdl", "x"); });
        await Package("punto.vpk");

        await Crosshair.UseGameAsync();

        Assert.Empty(Seen());
        Assert.NotNull(InPackage("models/x.mdl"));
        Assert.Equal((PartState.None, true), ((await State()).Shown, Crosshair.IsTheGamesOn()));
        Assert.Empty(Crosshair.Plan(await Scan(), CrosshairService.CrcOf(Mine)).Replaces);
    }

    [Fact]
    public async Task LooseOnesAreSwitchedOffAndALooseInterfaceGoesIntoThePackage()
    {
        Mod("punto.vpk", DotMod, on: true);
        Mod("velocidad.vpk", b => Layout(b, Speed), on: true); // loose, in campaign it would cover ours
        Assert.Equal(["punto.vpk"], Crosshair.Plan(await Scan(), CrosshairService.CrcOf(Mine)).Replaces.Select(m => m.FileName));

        await Crosshair.UseAsync(Mine);

        Assert.False(InList("punto.vpk"));
        Assert.False(InList("velocidad.vpk"));
        Assert.Equal(["eitox/mira"], Seen());
        Assert.True(HasSpeed());
    }

    [Fact]
    public async Task ItGoesAlongToAnotherPackageWithTheInterfaceOfThatOne()
    {
        Mod("a.vpk", b => b.AddText("models/a.mdl", "a"));
        Mod("velocidad.vpk", b => Layout(b, Speed));
        var mods = await Scan();
        Profile Saved(string name, string file) => new() { Name = name, Mode = LoadMode.SearchPath, Mods = [ModRef.From(mods.Single(m => m.FileName == file))] };
        var (a, b) = (Saved("A", "a.vpk"), Saved("B", "velocidad.vpk"));
        _context.Profiles.Save(a);
        _context.Profiles.Save(b);
        async Task Use(Profile p) => Services.Packages.Activate(p, Services.Packages.PlanActivation(p, await Scan()));
        await Use(a);
        await Crosshair.UseAsync(Mine);

        await Use(b);
        Assert.Equal(["eitox/mira"], Seen());
        Assert.True(HasSpeed());
        Assert.Equal(PackageState.Active, Services.Packages.StatusOf(b, await Scan(), Services.Packages.MountedIds()).State);

        // Without package it goes out with the rest, and comes back with the next one.
        Services.Packages.Deactivate(Services.Packages.PlanDeactivation(await Scan()));
        Assert.True(Crosshair.Now(await Scan()).IsMissing);
        await Use(a);
        Assert.Equal(["eitox/mira"], Seen());
        Assert.False(Crosshair.Now(await Scan()).IsMissing);
    }

    [Fact]
    public async Task WhoPlaysWithoutCrosshairOnPurposeIsNotTold()
    {
        Services.Autoexec.ApplyModule("crosshair", new Dictionary<string, string> { ["crosshair"] = "0" });
        Assert.False(Crosshair.Now(await Scan()).IsMissing);
    }

    [Fact]
    public async Task OtherLinesOfTheAutoexecStay()
    {
        File.WriteAllText(Services.Autoexec.AutoexecPath, "// mío\r\nbind f6 \"say hola\"\r\ncrosshair 1\r\ncl_crosshair_red 10\r\n");

        await Crosshair.UseAsync(Mine);

        Assert.Equal("// mío\r\nbind f6 \"say hola\"\r\ncrosshair 0\r\ncl_crosshair_red 10\r\n", File.ReadAllText(Services.Autoexec.AutoexecPath));
    }

    [Fact]
    public async Task WhatTheGameRemembersCounts()
    {
        File.WriteAllText(Path.Combine(Services.Game.CfgDir, "config.cfg"), "crosshair \"0\"\n");
        Assert.False(Crosshair.IsTheGamesOn());

        await Crosshair.UseGameAsync();

        Assert.Equal("1", GamesOwn); // taking the line out would not be enough: the game remembers it off
    }

    [Fact]
    public async Task WithTheGameOpenNothingIsTouched()
    {
        _monitor.Running = true;

        Assert.Equal(ErrorCode.GameRunning, (await Assert.ThrowsAsync<ModLoaderException>(() => Crosshair.UseAsync(Mine))).Code);

        Assert.False(File.Exists(MineFile));
        Assert.True(Crosshair.IsTheGamesOn());
    }

    [Fact]
    public async Task IfThePackageFailsTheGamesIsNotSwitchedOff()
    {
        Mod("punto.vpk", DotMod);
        await Package("punto.vpk");
        using (File.Open(Pak, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            await Assert.ThrowsAnyAsync<Exception>(() => Crosshair.UseAsync(Mine));
        }

        Assert.False(File.Exists(MineFile));
        Assert.True(Crosshair.IsTheGamesOn());
        Assert.Equal(["gfx/vgui/punto"], Seen());
    }

    [Fact]
    public async Task AnInterfaceThatIsNotUnderstoodDoesNotStopIt()
    {
        Mod("roto.vpk", b => b.AddText(HudCrosshair.LayoutPath, "\"x\" { \"y\" {"));
        await Package("roto.vpk");

        await Crosshair.UseAsync(Mine);

        Assert.Equal(["eitox/mira"], Seen());
    }

    [Fact]
    public async Task TheHomePageSaysWhichOneIsSeen()
    {
        Mod("punto.vpk", DotMod);
        Assert.Equal(CrosshairNow.TheGames, Crosshair.Now(await Scan()));
        await Package("punto.vpk");
        Assert.Equal(("punto", 112.5), Crosshair.Now(await Scan()) is var mod ? (mod.Name, mod.Size) : default);

        await Crosshair.UseAsync(Mine);

        Assert.Equal(("Mi mira", 72, false), Crosshair.Now(await Scan()) is var made ? (made.Name, made.Size, made.IsMissing) : default);
    }

    [Fact]
    public async Task ThePictureOfAModIsSeenWithItsSize()
    {
        Mod("punto.vpk", DotMod);

        var picture = Crosshair.PictureOf((await State()).Mods.Single().Mod);

        Assert.Equal((80, 112.5), (picture!.Value.Image.Get(8, 8).R, picture.Value.Width));
    }

    [Fact]
    public async Task TheFlashlightAndTheCrosshairLiveTogether()
    {
        var light = new ModLoader.Services.Flashlight.FlashlightTexture("Luz", Picture(10), null);
        await Services.Flashlight.UseAsync(light);
        await Crosshair.UseAsync(Mine);

        Assert.Equal(2, Services.Engine.GetMountState().ModIds.Count);
        Assert.True((await State()).IsOurs);
        await Crosshair.UseGameAsync();
        Assert.Equal(light.Texture, InPackage(ModLoader.Services.Flashlight.FlashlightService.TexturePath));
        Assert.Empty(Seen());
    }
}
