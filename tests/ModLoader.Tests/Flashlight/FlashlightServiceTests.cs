using ModLoader.Core;
using ModLoader.Install;
using ModLoader.Library;
using ModLoader.Modpacks;
using ModLoader.Services;
using ModLoader.Services.Flashlight;
using ModLoader.Services.OwnMods;
using ModLoader.Sprays;
using ModLoader.Tests.TestSupport;
using ModLoader.Vpk;

namespace ModLoader.Tests.Flashlight;

/// <summary>Every case of docs/planes/linterna-y-mira.md: who has what, and what the game ends up with.</summary>
public sealed class FlashlightServiceTests : IDisposable
{
    private readonly TempDir _dir = new();
    private readonly Monitor_ _monitor = new();
    private readonly ModLoaderContext _context;

    private static readonly byte[] Game = Light(100), Mine = Light(140), Clean = Light(60), Other = Light(90);

    public FlashlightServiceTests()
    {
        var steam = FakeSteam.CreateSteam(_dir);
        var root = FakeSteam.CreateGame(steam);
        AddTexture(new RawVpkBuilder(), Game).Build(Path.Combine(root, "left4dead2", "pak01_dir.vpk"));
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

    private static byte[] Light(byte value) => VtfFile.Write([RgbaImage.Solid(16, 16, value, value, value)], VtfFormat.Bgr888, true);

    private static RawVpkBuilder AddTexture(RawVpkBuilder b, byte[] texture) => b.Add("vtf", "materials/effects", "flashlight001", texture);

    private GameServices Services => _context.RequireGame();
    private FlashlightService Flashlight => Services.Flashlight;
    private string Addons => Services.Game.AddonsDir;
    private string Pak => Path.Combine(Services.Game.Root, "mods", "pak01_dir.vpk");
    private string MineFile => Path.Combine(Addons, EitoxAddons.FlashlightFileName);
    private bool? InList(string key) => AddonListFile.Load(Services.Game.AddonListPath).Get(key);

    private void Mod(string file, byte[]? texture, bool on = false, Action<RawVpkBuilder>? more = null)
    {
        var b = new RawVpkBuilder().AddText("addoninfo.txt", $"\"AddonInfo\"\n{{\n\t\"addontitle\" \"{Path.GetFileNameWithoutExtension(file)}\"\n}}\n");
        if (texture is not null)
        {
            AddTexture(b, texture);
        }

        more?.Invoke(b);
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

    private byte[]? InPackage(string path = FlashlightService.TexturePath)
    {
        if (!File.Exists(Pak))
        {
            return null;
        }

        var pak = VpkArchive.Open(Pak);
        return pak.Find(path) is { } entry ? pak.ReadEntry(entry, VpkArchive.MaxImageBytes) : null;
    }

    private async Task<PartResult> Put(byte[] texture, string name = "Mi logo") => await Flashlight.UseAsync(new FlashlightTexture(name, texture, null));

    private async Task<PartState> State() => Flashlight.Read(await Scan());

    // ---------- Nothing before ----------

    [Fact]
    public async Task WithoutAnythingItMakesAPackageWithIt()
    {
        var before = await State();
        Assert.Equal(FlashlightService.CrcOf(Game), before.Shown);

        var result = await Put(Mine);

        Assert.True(result.CreatedPackage);
        Assert.Equal(1, result.Mods);
        Assert.Equal(Mine, InPackage());
        Assert.False(InList(EitoxAddons.FlashlightFileName)); // the package brings it: it must not load twice
        Assert.Equal(FlashlightService.CrcOf(Mine), (await State()).Shown);
        Assert.Equal("Linterna: Mi logo", (await Scan()).Single().DisplayTitle);
    }

    [Fact]
    public async Task LooseModsThatHaveNothingToDoStayAsTheyWere()
    {
        Mod("arma.vpk", null, on: true, b => b.AddText("models/v_models/v_rifle.mdl", "x"));

        await Put(Mine);

        Assert.True(InList("arma.vpk"));
        Assert.Null(InPackage("models/v_models/v_rifle.mdl"));
    }

    // ---------- With a package ----------

    [Fact]
    public async Task ItGoesIntoThePackageThereIs()
    {
        Mod("arma.vpk", null, more: b => b.AddText("models/v_models/v_rifle.mdl", "x"));
        await Package("arma.vpk");

        var result = await Put(Mine);

        Assert.False(result.CreatedPackage);
        Assert.Equal(2, result.Mods);
        Assert.Equal(Mine, InPackage());
        Assert.NotNull(InPackage("models/v_models/v_rifle.mdl"));
    }

    [Fact]
    public async Task OverTheOneOfThePackageWhichStaysThere()
    {
        Mod("clean.vpk", Clean, more: b => b.AddText("models/x.mdl", "x"));
        await Package("clean.vpk");
        Assert.Equal(["clean.vpk"], Flashlight.Plan(await Scan(), FlashlightService.CrcOf(Mine)).Replaces.Select(m => m.FileName));

        await Put(Mine);

        Assert.Equal(Mine, InPackage());
        Assert.NotNull(InPackage("models/x.mdl"));
        Assert.True((await Scan()).Single(m => m.FileName == "clean.vpk").Mounted);
        Assert.Empty(Flashlight.Plan(await Scan(), FlashlightService.CrcOf(Other)).Replaces); // it is ours already: nothing to ask
    }

    [Fact]
    public async Task ChangingItKeepsEverythingElse()
    {
        Mod("clean.vpk", Clean);
        await Package("clean.vpk");
        await Put(Mine);

        await Put(Other, "Otra");

        Assert.Equal(Other, InPackage());
        Assert.Equal(2, Services.Engine.GetMountState().ModIds.Count);
        Assert.Contains((await Scan()), m => m.DisplayTitle == "Linterna: Otra");
    }

    // ---------- Loose ones ----------

    [Fact]
    public async Task ALooseFlashlightIsSwitchedOffNotDeleted()
    {
        Mod("chiikawa.vpk", Clean, on: true);
        Assert.Equal(FlashlightService.CrcOf(Clean), (await State()).Shown);
        Assert.Equal("chiikawa.vpk", Assert.Single(Flashlight.Plan(await Scan(), FlashlightService.CrcOf(Mine)).Replaces).FileName);

        await Put(Mine);

        Assert.False(InList("chiikawa.vpk"));
        Assert.True(File.Exists(Path.Combine(Addons, "chiikawa.vpk")));
        Assert.Equal(Mine, InPackage());
        Assert.Single(Services.Engine.GetMountState().ModIds);
    }

    [Fact]
    public async Task ALooseModWithMoreThingsGoesIntoThePackageSoNothingIsLost()
    {
        Mod("todo.vpk", Clean, on: true, b => b.AddText("models/x.mdl", "x"));

        await Put(Mine);

        Assert.Equal(Mine, InPackage());
        Assert.NotNull(InPackage("models/x.mdl"));
        Assert.False(InList("todo.vpk"));
    }

    [Fact]
    public async Task ALooseMapWithItsOwnFlashlightIsLeftAloneAndSaid()
    {
        Mod("mapa.vpk", Clean, on: true, b => b.AddText("maps/x.bsp", "x").AddText("missions/x.txt", "\"mission\" { \"Name\" \"x\" \"modes\" { \"coop\" { \"1\" { \"Map\" \"x\" } } } }"));

        var result = await Put(Mine);

        Assert.Equal("mapa.vpk", Assert.Single(result.StillCover).FileName);
        Assert.True(InList("mapa.vpk"));
        Assert.Equal(Mine, InPackage());
    }

    // ---------- Back ----------

    [Fact]
    public async Task BackToTheGamesWithoutOtherModsLeavesNothingBehind()
    {
        await Put(Mine);

        await Flashlight.UseGameAsync();

        Assert.False(File.Exists(Pak));
        Assert.False(File.Exists(MineFile));
        Assert.Null(InList(EitoxAddons.FlashlightFileName));
        Assert.Equal(FlashlightService.CrcOf(Game), (await State()).Shown);
    }

    [Fact]
    public async Task BackToTheGamesWithAModThatBringsAnotherShowsTheGames()
    {
        Mod("clean.vpk", Clean, more: b => b.AddText("models/x.mdl", "x"));
        await Package("clean.vpk");

        await Flashlight.UseGameAsync();

        Assert.Equal(Game, InPackage());
        Assert.NotNull(InPackage("models/x.mdl"));
        Assert.Equal(FlashlightService.CrcOf(Game), (await State()).Shown);
    }

    [Fact]
    public async Task BackToTheOneOfTheModOfThePackageTakesOursOut()
    {
        Mod("clean.vpk", Clean);
        await Package("clean.vpk");
        await Put(Mine);

        await Flashlight.UseAsync((await State()).Mods.Single(m => m.Mod.FileName == "clean.vpk"));

        Assert.Equal(Clean, InPackage());
        Assert.False(File.Exists(MineFile));
        Assert.Equal(["local/clean.vpk"], Services.Engine.GetMountState().ModIds);
    }

    [Fact]
    public async Task TheFlashlightOfAModThatIsOffCanBeUsedWithoutSwitchingItOn()
    {
        Mod("chiikawa.vpk", Clean);

        await Flashlight.UseAsync((await State()).Mods.Single(m => m.Mod.FileName == "chiikawa.vpk"));

        Assert.Equal(Clean, InPackage());
        Assert.Equal(["local/" + EitoxAddons.FlashlightFileName], Services.Engine.GetMountState().ModIds);
    }

    // ---------- Saved packages ----------

    [Fact]
    public async Task ItGoesAlongWhenAnotherPackageIsUsedAndThatPackageDoesNotChange()
    {
        Mod("a.vpk", null, more: b => b.AddText("models/a.mdl", "a"));
        Mod("b.vpk", Clean, more: b => b.AddText("models/b.mdl", "b"));
        var mods = await Scan();
        Profile Saved(string name, string file) => new() { Name = name, Mode = LoadMode.SearchPath, Mods = [ModRef.From(mods.Single(m => m.FileName == file))] };
        var (a, b) = (Saved("A", "a.vpk"), Saved("B", "b.vpk"));
        _context.Profiles.Save(a);
        _context.Profiles.Save(b);
        async Task Use(Profile p) => Services.Packages.Activate(p, Services.Packages.PlanActivation(p, await Scan()));
        async Task<PackageState> StateOf(Profile p) => Services.Packages.StatusOf(p, await Scan(), Services.Packages.MountedIds()).State;

        await Use(a);
        await Put(Mine);
        Assert.Equal(PackageState.Active, await StateOf(a)); // the flashlight does not make it another package

        await Use(b);

        Assert.Equal(Mine, InPackage());
        Assert.NotNull(InPackage("models/b.mdl"));
        Assert.Null(InPackage("models/a.mdl"));
        Assert.Equal(PackageState.Active, await StateOf(b));
        Assert.Equal(PackageState.Inactive, await StateOf(a));
        Assert.Single(_context.Profiles.Find("B")!.Mods);

        // Saving what is in the game as a package does not take the flashlight with it either.
        var mounted = Services.Packages.MountedIds().Select(id => Scan().Result.Single(m => m.Id == id)).ToList();
        Assert.Equal(("B", false), Services.Packages.RecordGenerated(mounted, await Scan()) is var r ? (r.Package.Name, r.Created) : default);
    }

    // ---------- What can go wrong ----------

    [Fact]
    public async Task WithTheGameOpenNothingIsTouched()
    {
        _monitor.Running = true;

        var ex = await Assert.ThrowsAsync<ModLoaderException>(() => Put(Mine));

        Assert.Equal(ErrorCode.GameRunning, ex.Code);
        Assert.False(File.Exists(MineFile));
        Assert.False(File.Exists(Pak));
    }

    [Fact]
    public async Task WhenThePackageFailsTheFlashlightGoesBackToo()
    {
        Mod("clean.vpk", Clean);
        await Package("clean.vpk");
        await Put(Mine);
        var (addon, pak) = (File.ReadAllBytes(MineFile), File.ReadAllBytes(Pak));

        // Someone else has the package open: putting the new one in its place is the last step, and it fails.
        using (File.Open(Pak, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            await Assert.ThrowsAnyAsync<Exception>(() => Put(Other));
        }

        Assert.Equal(addon, File.ReadAllBytes(MineFile));
        Assert.Equal(pak, File.ReadAllBytes(Pak));
        Assert.Equal(FlashlightService.CrcOf(Mine), (await State()).Shown);
    }

    [Fact]
    public async Task ModsOfThePackageThatAreNoLongerHereAreSaidBefore()
    {
        Mod("a.vpk", null, more: b => b.AddText("models/a.mdl", "a"));
        Mod("b.vpk", null, more: b => b.AddText("models/b.mdl", "b"));
        await Package("a.vpk", "b.vpk");
        File.Delete(Path.Combine(Addons, "b.vpk"));

        Assert.Equal(1, Flashlight.Plan(await Scan(), FlashlightService.CrcOf(Mine)).Leaving);
    }

    [Fact]
    public async Task IfSomeoneDeletesTheFileItIsMadeAgain()
    {
        await Put(Mine);
        File.Delete(MineFile);

        await Put(Mine);

        Assert.True(File.Exists(MineFile));
        Assert.Equal(Mine, InPackage());
    }

    [Fact]
    public async Task ADamagedModDoesNotStopTheRest()
    {
        File.WriteAllText(Path.Combine(Addons, "roto.vpk"), "nada");
        Mod("clean.vpk", Clean);

        Assert.Equal("clean.vpk", Assert.Single((await State()).Mods).Mod.FileName);
    }

    [Fact]
    public void TheGamesOwnTextureIsRead() => Assert.Equal(100, Flashlight.GamePicture()!.Get(8, 8).R);

    [Fact]
    public async Task ANameWithQuotesDoesNotBreakTheMod()
    {
        await Put(Mine, "La \"buena\"\n{x}");

        Assert.Equal("Linterna: La 'buena' x", (await Scan()).Single().DisplayTitle);
    }
}
