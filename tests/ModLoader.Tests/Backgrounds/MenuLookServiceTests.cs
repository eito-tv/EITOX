using ModLoader.Backgrounds;
using ModLoader.Core;
using ModLoader.Sprays;
using ModLoader.Tests.Install;
using ModLoader.Vpk;

namespace ModLoader.Tests.Backgrounds;

/// <summary>The picture of the start, the song and the sounds of the menu: one addon of EITOX's own, and always a way back.</summary>
public sealed class MenuLookServiceTests : IDisposable
{
    private const string Normal = "materials/console/background03.vtf", Wide = "materials/console/background03_widescreen.vtf";
    private static readonly byte[] Song = [1, 2, 3], Click = [4, 5];

    private readonly EngineFixture _f = new();

    public MenuLookServiceTests()
    {
        VpkWriter.Write(_f.Game.Root + "/left4dead2/pak01_dir.vpk",
        [
            .. MenuLookService.Opening.Files.Select(p => VpkSourceFile.FromBytes(p, Texture(200))),
            VpkSourceFile.FromBytes("materials/vgui/maps/background02_exit_widescreen.vtf", Texture(90)),
        ]);
        Service = new MenuLookService(_f.Game, _f.Paths, _f.Journal, () => _f.Monitor.Running, _f.Log);
    }

    private MenuLookService Service { get; }

    private static MenuPart Accept => MenuLookService.Sounds.Single(s => s.Id == "sonido-elegir");

    public void Dispose() => _f.Dispose();

    private static byte[] Texture(byte grey) => VtfFile.Write([RgbaImage.Solid(256, 256, grey, grey, grey)], VtfFormat.Dxt1, mipmaps: true);

    private bool? AddonListEntry() => AddonListFile.Load(_f.Game.AddonListPath).Get(AddonListFile.KeyFor(EitoxAddons.MenuLookFileName));

    private byte[]? InAddon(string path)
    {
        var addon = VpkArchive.Open(Service.AddonPath);
        return addon.Find(path) is { } entry ? addon.ReadEntry(entry, VpkArchive.MaxImageBytes) : null;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WhenAChangeFailsTheGameAndTheCopyStillSayTheSame(bool copyInUse)
    {
        Service.Set(MenuLookService.Song, Song, "vieja.mp3");
        var busy = copyInUse ? Service.FileOf(MenuLookService.Song)! : Service.AddonPath;
        using (new FileStream(busy, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Assert.ThrowsAny<Exception>(() => Service.Set(MenuLookService.Song, [7, 7], "nueva.mp3"));
            Assert.ThrowsAny<Exception>(() => Service.Revert(MenuLookService.Song));
        }

        Assert.Equal("vieja.mp3", Service.NameOf(MenuLookService.Song));
        Assert.Equal(Song, File.ReadAllBytes(Service.FileOf(MenuLookService.Song)!));
        Assert.Equal(Song, InAddon(MenuLookService.Song.Files[0]));

        Service.Set(Accept, Click, "clic.wav");
        Assert.Equal(Song, InAddon(MenuLookService.Song.Files[0]));
    }

    [Fact]
    public void TheOriginalPicturesAreReadFromTheGame()
    {
        Assert.InRange(Service.OriginalOpening()!.Get(9, 9).R, 194, 206);
        Assert.InRange(Service.OriginalBackground(1)!.Get(9, 9).R, 84, 96);
        Assert.Null(Service.OriginalBackground(0));
    }

    [Fact]
    public void TheOpeningPictureKeepsItsShapeOnNormalAndWideScreens()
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

        Service.SetOpening(picture, "mia.png");

        var (normal, wide) = (VtfFile.ReadFrames(InAddon(Normal)!)[0], VtfFile.ReadFrames(InAddon(Wide)!)[0]);
        Assert.Equal((256, 256), (normal.Width, normal.Height));
        Assert.True(normal.Get(3, 100).R > 200);
        Assert.True(wide.Get(3, 100).B > 200);
        Assert.True(wide.Get(128, 100).R > 200);
        Assert.Equal("mia.png", Service.NameOf(MenuLookService.Opening));
        Assert.NotNull(Service.CurrentOpening());
        Assert.True(AddonListEntry());
        Assert.True(Service.IsAddonActive());
    }

    [Fact]
    public void ASongTakesThePlaceOfTheFiveOfTheMenu()
    {
        Service.Set(MenuLookService.Song, Song, "mi rola");

        Assert.Equal(5, MenuLookService.Song.Files.Count);
        Assert.All(MenuLookService.Song.Files, p => Assert.Equal(Song, InAddon(p)));
        Assert.Equal(Song, File.ReadAllBytes(Service.FileOf(MenuLookService.Song)!));
    }

    [Fact]
    public void EachPartGoesBackByItselfAndTheLastOneTakesTheAddonAway()
    {
        Service.Set(MenuLookService.Song, Song, "mi rola");
        Service.Set(Accept, Click, "clic");

        Service.Revert(MenuLookService.Song);
        Assert.Null(InAddon(MenuLookService.Song.Files[0]));
        Assert.All(Accept.Files, p => Assert.Equal(Click, InAddon(p)));
        Assert.Null(Service.NameOf(MenuLookService.Song));
        Assert.Equal("clic", Service.NameOf(Accept));

        Service.Revert(Accept);
        Assert.False(File.Exists(Service.AddonPath));
        Assert.Null(AddonListEntry());
        Assert.False(Directory.Exists(Path.Combine(_f.Paths.Storage, "menu-look")));
    }

    [Fact]
    public void WithTheGameOpenNothingChanges()
    {
        _f.Monitor.Running = true;

        Assert.Equal(ErrorCode.GameRunning, Assert.Throws<ModLoaderException>(() => Service.Set(MenuLookService.Song, Song, "x")).Code);
        Assert.Null(Service.NameOf(MenuLookService.Song));
        Assert.False(File.Exists(Service.AddonPath));
    }

    [Fact]
    public void ItIsNotAModOfTheLibrary()
    {
        Service.Set(MenuLookService.Song, Song, "x");

        Assert.Empty(_f.Scan());
    }

    [Fact]
    public void ThePartsDoNotStepOnEachOther()
    {
        var files = MenuLookService.Sounds.Append(MenuLookService.Song).Append(MenuLookService.Opening).SelectMany(p => p.Files).ToList();

        Assert.Equal(files.Count, files.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Equal(10, MenuLookService.Opening.Files.Count);
    }
}
