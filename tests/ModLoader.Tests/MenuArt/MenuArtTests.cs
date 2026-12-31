using ModLoader.Backgrounds;
using ModLoader.Backup;
using ModLoader.Logging;
using ModLoader.Services.Editing;
using ModLoader.Services.MenuArt;
using ModLoader.Sprays;
using ModLoader.Tests.TestSupport;

namespace ModLoader.Tests.MenuArt;

/// <summary>The editor of «Menú del juego»: its places, what it paints and what is kept.</summary>
public class MenuArtTests
{
    private static readonly MenuArtPlace Background = MenuArtPlace.Background(0);

    /// <summary>Red on the left half, blue on the right one.</summary>
    private static RgbaImage TwoHalves(int width, int height)
    {
        var image = new RgbaImage(width, height);
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                image.Set(x, y, (byte)(x < width / 2 ? 200 : 0), 0, (byte)(x < width / 2 ? 0 : 200), 255);
            }
        }

        return image;
    }

    [Fact]
    public void ABackgroundIsMadeAtTheSizeItIsConverted()
    {
        Assert.Equal(StillPlan.OutputSize(Background.Width, Background.Height), (Background.Width, Background.Height));
        Assert.Equal(("fondo-3", "Fondo 3"), (MenuArtPlace.Background(2).Id, MenuArtPlace.Background(2).Name));
    }

    [Fact]
    public void APictureCanBeMadeSmallAndTheColourIsSeenAround()
    {
        var editor = new MenuArtEditor(Background);
        editor.AddPicture(RgbaImage.Solid(320, 180, 255, 255, 255));
        editor.SetColor(0x00FF00);
        editor.BeginGesture();
        editor.Resize(CanvasHandle.BottomRight, editor.CanvasWidth * 0.3, LayerEditor.CanvasSize * 0.3, snap: false);
        editor.EndGesture();

        var image = MenuArtPainter.Finish(editor.State, Background);

        Assert.Equal((Background.Width, Background.Height), (image.Width, image.Height));
        Assert.Equal(((byte)255, (byte)255, (byte)255, (byte)255), image.Get(20, 20));
        Assert.Equal(((byte)0, (byte)255, (byte)0, (byte)255), image.Get(image.Width - 20, image.Height - 20));
    }

    [Fact]
    public void DarkeningAndBlurAreUndoneAndCountAsAChange()
    {
        var editor = new MenuArtEditor(Background);
        editor.AddPicture(RgbaImage.Solid(320, 180, 200, 200, 200));
        editor.MarkSaved();
        editor.SetDarken(30);
        editor.SetDarken(80);

        Assert.True(editor.IsDirty);
        Assert.True(MenuArtPainter.Preview(editor.State, Background, 180).Get(2, 90).R < 100);
        editor.Undo();
        Assert.Equal(0, editor.State.Darken); // the whole drag at once
        Assert.False(editor.IsDirty);
        editor.SetBlur(500);
        Assert.Equal(100, editor.State.Blur);
    }

    [Fact]
    public void OneAdjustedBeforeLooksTheSameInTheEditor()
    {
        var picture = TwoHalves(1600, 1200);
        var edits = new BackgroundEdits { Zoom = 1.6, PanX = 0.4, PanY = -0.5, Brightness = 20, Darken = 35 };

        var before = BackgroundRenderer.Render(picture, edits, 480, 272);
        var now = MenuArtPainter.Preview(MenuArtPainter.From(picture, edits, Background), Background, 272);

        Assert.Equal((before.Width, before.Height), (now.Width, now.Height));
        foreach (var (x, y) in new[] { (10, 10), (100, 200), (200, 100), (300, 60), (470, 260) })
        {
            var (a, b) = (before.Get(x, y), now.Get(x, y));
            Assert.InRange(Math.Abs(a.R - b.R), 0, 3);
            Assert.InRange(Math.Abs(a.B - b.B), 0, 3);
        }
    }

    [Fact]
    public void AnIconKeepsTheSizeOfTheOneOfTheGame()
    {
        var place = MenuArtPlace.Icon(MenuIconService.Icons[0], VtfFile.ReadInfo(VtfFile.Write([RgbaImage.Solid(256, 256, 1, 2, 3)], VtfFormat.Dxt1, mipmaps: true)));
        var editor = new MenuArtEditor(place);
        editor.AddPicture(TwoHalves(400, 300));

        var image = MenuArtPainter.Finish(editor.State, place);

        Assert.Equal(("icono-campaign", 256, 256), (place.Id, image.Width, image.Height));
        Assert.False(image.HasTransparency());
    }

    [Fact]
    public void EachPlaceKeepsItsLastDesignWithItsFinishedPicture()
    {
        using var temp = new TempDir();
        var paths = new ModLoader.Core.AppDataPaths(temp.Path);
        var log = new MemoryOperationLog();
        var store = new MenuArtStore(paths, new TrashBin(paths, log), log);
        var design = new MenuArtDesign { Id = Background.Id, Name = Background.Name, Color = 0x102030, Darken = 40, Blur = 10, Layers = [new DesignLayer { File = "a.png", Width = 1, Height = 1 }] };

        store.Save(design, new Dictionary<string, byte[]> { ["a.png"] = [1] }, [2, 3], [4]);

        var read = store.Of(Background)!;
        Assert.Equal((0x102030, 40, 10, "a.png"), (read.Color, read.Darken, read.Blur, read.Layers[0].File));
        Assert.Equal([2, 3], File.ReadAllBytes(store.FinishedPath(read)));
        Assert.Null(store.Of(MenuArtPlace.Opening));
    }

    [Fact]
    public void TheNameOfOneMadeWithLayersIsKeptAndOldOnesHaveNone()
    {
        using var temp = new TempDir();
        var paths = new ModLoader.Core.AppDataPaths(temp.Path);
        var store = new BackgroundEditorStore(paths, new MemoryOperationLog());

        store.Save(new SavedBackgroundEditor { Slots = [new SavedBackground("x.png", BackgroundEdits.None, Name: "Fondo 1"), new SavedBackground("y.jpg", BackgroundEdits.None)] });

        Assert.Equal(["Fondo 1", null], store.Load().Slots.Select(s => s!.Name));
    }
}
