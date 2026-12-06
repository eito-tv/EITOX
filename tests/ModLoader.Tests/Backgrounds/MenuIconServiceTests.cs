using ModLoader.Backgrounds;
using ModLoader.Core;
using ModLoader.Library;
using ModLoader.Sprays;
using ModLoader.Tests.Install;
using ModLoader.Vpk;

namespace ModLoader.Tests.Backgrounds;

public sealed class MenuIconServiceTests : IDisposable
{
    private readonly EngineFixture _f = new();

    public MenuIconServiceTests()
    {
        // The game's own icons: most in left4dead2\pak01_dir.vpk, a newer «mutation» and two more in update\.
        WriteGamePak(GameInstallation.GameFolderName, ("campaign", 10), ("versus", 20), ("mutation", 30));
        WriteGamePak("update", ("mutation", 40), ("realismversus", 50));
        Service = new MenuIconService(_f.Game, _f.Paths, _f.Journal, () => _f.Monitor.Running, _f.Log);
    }

    private MenuIconService Service { get; }

    private MenuIcon Icon(string id) => MenuIconService.Icons.Single(i => i.Id == id);

    public void Dispose() => _f.Dispose();

    private static byte[] OriginalTexture(byte grey) =>
        VtfFile.Write([RgbaImage.Solid(256, 256, grey, grey, grey)], VtfFormat.Dxt1, mipmaps: true, VtfOptions.NoMip | VtfOptions.NoLod);

    private void WriteGamePak(string folder, params (string Id, byte Grey)[] icons)
    {
        var dir = Path.Combine(_f.Game.Root, folder);
        Directory.CreateDirectory(dir);
        VpkWriter.Write(Path.Combine(dir, "pak01_dir.vpk"),
            [.. icons.Select(i => VpkSourceFile.FromBytes($"materials/vgui/menu_mode_{i.Id}.vtf", OriginalTexture(i.Grey)))]);
    }

    private bool? AddonListEntry() =>
        AddonListFile.Load(_f.Game.AddonListPath).Get(AddonListFile.KeyFor(EitoxAddons.MenuIconsFileName));

    private VpkArchive Addon() => VpkArchive.Open(Service.AddonPath);

    [Fact]
    public void OriginalsAreReadFromTheGameWithTheUpdateFolderFirst()
    {
        var icons = Service.GetIcons().ToDictionary(s => s.Icon.Id);

        // DXT1 keeps 5 bits of red: a grey comes back within a few levels.
        Assert.InRange(icons["campaign"].Original!.Get(5, 5).R, 6, 14);
        Assert.InRange(icons["mutation"].Original!.Get(5, 5).R, 36, 44);
        Assert.InRange(icons["realismversus"].Original!.Get(5, 5).R, 46, 54);
        Assert.Null(icons["survival"].Original);
        Assert.All(icons.Values, s => Assert.Null(s.Replacement));
    }

    [Fact]
    public void ANewIconHasTheSameSizeFormatAndMipmapsAsTheOriginal()
    {
        var original = Service.GetIcons().Single(s => s.Icon.Id == "versus").OriginalInfo!;

        Service.SetIcon(Icon("versus"), RgbaImage.Solid(640, 360, 200, 30, 30));

        var entry = Addon().Find("materials/vgui/menu_mode_versus.vtf");
        Assert.NotNull(entry);
        var info = VtfFile.ReadInfo(Addon().ReadEntry(entry, VpkArchive.MaxImageBytes));
        Assert.Equal((original.Width, original.Height, original.Format, original.MipCount), (info.Width, info.Height, info.Format, info.MipCount));
        Assert.True(AddonListEntry());
        Assert.NotNull(Service.GetIcons().Single(s => s.Icon.Id == "versus").Replacement);
    }

    [Fact]
    public void RevertOneKeepsTheOthersAndRevertAllRemovesTheAddonAndItsEntry()
    {
        var pak = Path.Combine(_f.Game.Root, GameInstallation.GameFolderName, "pak01_dir.vpk");
        var pakHash = AtomicFile.Sha256(pak);
        File.WriteAllText(_f.Game.AddonListPath, "\"AddonList\"\n{\n\t\"otro.vpk\"\t\"1\"\n}\n");
        Service.SetIcon(Icon("versus"), RgbaImage.Solid(300, 300, 1, 2, 3));
        Service.SetIcon(Icon("campaign"), RgbaImage.Solid(300, 300, 4, 5, 6));

        Service.Revert(Icon("versus"));
        Assert.Null(Addon().Find("materials/vgui/menu_mode_versus.vtf"));
        Assert.NotNull(Addon().Find("materials/vgui/menu_mode_campaign.vtf"));

        Service.RevertAll();
        Assert.False(File.Exists(Service.AddonPath));
        Assert.Null(AddonListEntry());
        Assert.True(AddonListFile.Load(_f.Game.AddonListPath).Get("otro.vpk"));
        Assert.Equal(pakHash, AtomicFile.Sha256(pak));
    }

    [Fact]
    public void NothingIsWrittenWhileTheGameIsRunning()
    {
        _f.Monitor.Running = true;

        Assert.Equal(ErrorCode.GameRunning, Assert.Throws<ModLoaderException>(() => Service.SetIcon(Icon("versus"), RgbaImage.Solid(64, 64, 1, 1, 1))).Code);
        Assert.False(File.Exists(Service.AddonPath));
        Assert.Null(AddonListEntry());
    }

    [Fact]
    public void ActivatingOrChangingAVersusPackageNeverSwitchesTheIconsOff()
    {
        _f.AddInstalled("a.vpk", b => b.AddText("models/a.mdl", "A"));
        _f.AddInstalled("b.vpk", b => b.AddText("models/b.mdl", "B"));
        Service.SetIcon(Icon("versus"), RgbaImage.Solid(300, 300, 9, 9, 9));
        var library = _f.Scan();

        // The library never lists EITOX's own addon, so no package operation can touch it.
        Assert.DoesNotContain(library, m => EitoxAddons.IsOwn(m.FileName));

        _f.Engine.Mount([library.Single(m => m.FileName == "a.vpk")]);
        Assert.True(AddonListEntry());

        _f.Engine.Mount([library.Single(m => m.FileName == "b.vpk")]);
        Assert.True(AddonListEntry());

        _f.Engine.ApplyExactSet([], library, "Dejar solo lo marcado");
        Assert.True(AddonListEntry());
        Assert.True(File.Exists(Service.AddonPath));
    }
}
