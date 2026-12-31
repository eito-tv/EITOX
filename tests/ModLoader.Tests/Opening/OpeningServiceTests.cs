using ModLoader.Core;
using ModLoader.Install;
using ModLoader.Library;
using ModLoader.Services;
using ModLoader.Services.Opening;
using ModLoader.Services.OwnMods;
using ModLoader.Sprays;
using ModLoader.Tests.TestSupport;
using ModLoader.Vpk;

namespace ModLoader.Tests.Opening;

/// <summary>The picture of when the game opens only works inside the package: the game shows it before it loads the loose mods.</summary>
public sealed class OpeningServiceTests : IDisposable
{
    private const string Normal = "materials/console/background03.vtf", Wide = "materials/console/background03_widescreen.vtf";

    private readonly TempDir _dir = new();
    private readonly Monitor_ _monitor = new();
    private readonly ModLoaderContext _context;

    public OpeningServiceTests()
    {
        var steam = FakeSteam.CreateSteam(_dir);
        var root = FakeSteam.CreateGame(steam);
        VpkWriter.Write(Path.Combine(root, "left4dead2", "pak01_dir.vpk"), [.. OpeningService.Part.Files.Select(p => VpkSourceFile.FromBytes(p, Texture(200)))]);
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

    private static byte[] Texture(byte grey) => VtfFile.Write([RgbaImage.Solid(256, 256, grey, grey, grey)], VtfFormat.Dxt1, mipmaps: true);

    private static RgbaImage Red => RgbaImage.Solid(320, 180, 255, 0, 0);

    private GameServices Services => _context.RequireGame();
    private OpeningService Opening => Services.Opening;
    private string Pak => Path.Combine(Services.Game.Root, "mods", "pak01_dir.vpk");
    private string MineFile => Path.Combine(Services.Game.AddonsDir, EitoxAddons.OpeningFileName);

    private Task<IReadOnlyList<ModRecord>> Scan() => _context.ScanLibraryAsync();

    private async Task<PartState> State() => Opening.Read(await Scan());

    private RgbaImage? InPackage(string path)
    {
        if (!File.Exists(Pak))
        {
            return null;
        }

        var pak = VpkArchive.Open(Pak);
        return pak.Find(path) is { } entry ? VtfFile.ReadFrames(pak.ReadEntry(entry, VpkArchive.MaxImageBytes))[0] : null;
    }

    private void Mod(string file, byte grey, bool on)
    {
        VpkWriter.Write(Path.Combine(Services.Game.AddonsDir, file),
        [
            VpkSourceFile.FromBytes("addoninfo.txt", System.Text.Encoding.UTF8.GetBytes($"\"AddonInfo\"\n{{\n\"addontitle\" \"{file}\"\n}}\n")),
            VpkSourceFile.FromBytes("materials/a.vmt", [1]),
            .. OpeningService.Part.Files.Select(p => VpkSourceFile.FromBytes(p, Texture(grey))),
        ]);
        var list = AddonListFile.Load(Services.Game.AddonListPath);
        list.Set(file, on);
        list.Save(Services.Game.AddonListPath);
    }

    [Fact]
    public async Task ThePictureGoesIntoThePackageAndNotLoose()
    {
        Assert.InRange(Opening.Shown()!.Get(9, 9).G, 194, 206);

        var result = await Opening.UseAsync(Red, "mia.png");

        Assert.True(result.CreatedPackage);
        Assert.All(OpeningService.Part.Files, f => Assert.True(InPackage(f)!.Get(9, 9) is { R: > 240, G: < 20 }, f));
        Assert.False(AddonListFile.Load(Services.Game.AddonListPath).Get(EitoxAddons.OpeningFileName));
        Assert.True((await State()).IsOurs);
        Assert.Equal("mia.png", Opening.NameIn(await Scan()));
        Assert.True(Opening.Shown()!.Get(9, 9).G < 20);
    }

    [Fact]
    public async Task ItKeepsItsShapeOnNormalAndWideScreens()
    {
        // Red in the middle, blue at both sides: a 4:3 screen cuts more of the sides than a wide one.
        var picture = RgbaImage.Solid(1600, 900, 0, 0, 255);
        for (var y = 0; y < 900; y++)
        {
            for (var x = 200; x < 1400; x++)
            {
                picture.Set(x, y, 255, 0, 0, 255);
            }
        }

        await Opening.UseAsync(picture, "mia.png");

        var (normal, wide) = (InPackage(Normal)!, InPackage(Wide)!);
        Assert.Equal((256, 256), (normal.Width, normal.Height));
        Assert.True(normal.Get(3, 100).R > 200);
        Assert.True(wide.Get(3, 100).B > 200);
        Assert.True(wide.Get(128, 100).R > 200);
    }

    [Fact]
    public async Task TheGamesOwnComesBackAndNothingIsLeft()
    {
        await Opening.UseAsync(Red, "mia.png");

        await Opening.UseGameAsync();

        Assert.False(File.Exists(Pak));
        Assert.False(File.Exists(MineFile));
        Assert.False((await State()).IsOurs);
        Assert.InRange(Opening.Shown()!.Get(9, 9).G, 194, 206);
    }

    [Fact]
    public async Task ALooseModWithAnotherIsNotTouchedBecauseTheGameNeverShowsIt()
    {
        Mod("suelto.vpk", 40, on: true);
        Assert.Empty((await State()).Seen);

        await Opening.UseAsync(Red, "mia.png");

        Assert.True(AddonListFile.Load(Services.Game.AddonListPath).Get("suelto.vpk"));
        Assert.Null(InPackage("materials/a.vmt"));
        Assert.True((await State()).IsOurs);
    }

    [Fact]
    public async Task OverTheOneOfAModOfThePackageOursIsSeen()
    {
        Mod("otro.vpk", 40, on: false);
        var mods = await Scan();
        Services.Engine.ApplyVersusPlan(Services.Engine.PlanVersus([.. mods], [], mods));
        Assert.Equal("otro.vpk", Assert.Single((await State()).Seen).Mod.FileName);

        await Opening.UseAsync(Red, "mia.png");
        Assert.True(InPackage(Wide)!.Get(9, 9).G < 20);
        Assert.NotNull(VpkArchive.Open(Pak).Find("materials/a.vmt"));

        await Opening.UseGameAsync();
        Assert.InRange(InPackage(Wide)!.Get(9, 9).G, 194, 206);
    }

    [Fact]
    public async Task WithTheGameOpenNothingChanges()
    {
        _monitor.Running = true;

        Assert.Equal(ErrorCode.GameRunning, (await Assert.ThrowsAsync<ModLoaderException>(() => Opening.UseAsync(Red, "mia.png"))).Code);
        Assert.False(File.Exists(MineFile));
    }
}
