using ModLoader.Backgrounds;
using ModLoader.Sprays;
using ModLoader.Tests.TestSupport;

namespace ModLoader.Tests.Backgrounds;

public class BackgroundEditsTests
{
    /// <summary>Left half dark grey, right half light grey, with a white 1-px vertical line in the middle.</summary>
    private static RgbaImage Picture(int w = 320, int h = 180)
    {
        var img = new RgbaImage(w, h);
        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w; x++)
            {
                var v = (byte)(x == w / 2 ? 255 : x < w / 2 ? 60 : 180);
                img.Set(x, y, v, v, v, 255);
            }
        }

        return img;
    }

    private static double Mean(RgbaImage img, int x0 = 0, int x1 = -1)
    {
        x1 = x1 < 0 ? img.Width : x1;
        double sum = 0;
        var n = 0;
        for (var y = 0; y < img.Height; y++)
        {
            for (var x = x0; x < x1; x++)
            {
                sum += img.Get(x, y).R;
                n++;
            }
        }

        return sum / n;
    }

    [Fact]
    public void ZoomNarrowsTheFrameAndKeepsItsShape()
    {
        var full = BackgroundEdits.None.Frame(4000, 3000, 1920, 1088);
        var zoomed = (BackgroundEdits.None with { Zoom = 2 }).Frame(4000, 3000, 1920, 1088);

        Assert.InRange(zoomed.Width / (double)full.Width, 0.49, 0.51);
        Assert.InRange(zoomed.Width / (double)zoomed.Height, 1920 / 1088.0 - 0.01, 1920 / 1088.0 + 0.01);
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(1, 1)]
    public void PanMovesTheFrameToTheEdgesButNeverOutside(double pan, int edge)
    {
        var edits = BackgroundEdits.None with { Zoom = 2, PanX = pan, PanY = pan };
        var (x, y, w, h) = edits.Frame(4000, 3000, 1920, 1088);

        Assert.Equal(edge == 0 ? 0 : 4000 - w, x);
        Assert.Equal(edge == 0 ? 0 : 3000 - h, y);
    }

    [Fact]
    public void TooMuchZoomOrPanIsClamped()
    {
        var (x, y, w, h) = (BackgroundEdits.None with { Zoom = 50, PanX = 9, PanY = -9 }).Frame(1000, 1000, 1920, 1088);

        Assert.True(w >= 1000 / BackgroundEdits.MaxZoom - 2);
        Assert.Equal(1000 - w, x);
        Assert.Equal(0, y);
    }

    [Fact]
    public void WithoutEditsTheRenderIsTheFrameAtTheOutputSize()
    {
        var img = BackgroundRenderer.Render(Picture(), BackgroundEdits.None, 160, 90);

        Assert.Equal((160, 90), (img.Width, img.Height));
        Assert.InRange(Mean(img, 0, 70), 59, 61);
        Assert.InRange(Mean(img, 90, 160), 179, 181);
        Assert.All(Enumerable.Range(0, 160), x => Assert.Equal(255, img.Get(x, 45).A));
    }

    [Fact]
    public void BrightnessContrastAndSaturationAreThoseOfSprays()
    {
        var src = Picture();
        var edits = BackgroundEdits.None with { Brightness = 40, Contrast = -20, Saturation = 10 };

        var expected = new ImageEdits { Brightness = 40, Contrast = -20, Saturation = 10 }.Apply(BackgroundRenderer.Render(src, BackgroundEdits.None, 160, 90));

        Assert.Equal(expected.Pixels, BackgroundRenderer.Render(src, edits, 160, 90).Pixels);
    }

    [Fact]
    public void DarkenMakesTheLeftSideDarkerThanTheRight()
    {
        var plain = new RgbaImage(200, 50);
        Array.Fill<byte>(plain.Pixels, 200);

        var dark = BackgroundRenderer.Render(plain, BackgroundEdits.None with { Darken = 100 }, 200, 50);

        Assert.True(Mean(dark, 0, 10) < Mean(dark, 190, 200) - 50);
        Assert.True(Mean(dark, 190, 200) < 200);
    }

    [Fact]
    public void BlurSoftensAThinLineAndKeepsTheAverage()
    {
        var src = Picture();
        var sharp = BackgroundRenderer.Render(src, BackgroundEdits.None, 320, 180);
        var soft = BackgroundRenderer.Render(src, BackgroundEdits.None with { Blur = 100 }, 320, 180);

        Assert.Equal(255, sharp.Get(160, 90).R);
        Assert.True(soft.Get(160, 90).R < 230);
        Assert.InRange(Mean(soft), Mean(sharp) - 2, Mean(sharp) + 2);
    }

    [Fact]
    public void VideoFiltersMatchTheSlidersAtMidGrey()
    {
        Assert.Empty(BackgroundEdits.None.VideoFilters());
        var args = (BackgroundEdits.None with { Brightness = 50, Saturation = -100, Contrast = 100 }).VideoFilters();

        Assert.Contains("/Brightness1.234", args);
        Assert.Contains("/Saturation0", args);
        Assert.Contains("/Contrast0.25", args);
        // RAD can only boost contrast: lowering it is not offered for videos.
        Assert.Empty((BackgroundEdits.None with { Contrast = -30 }).VideoFilters());
    }

    [Fact]
    public void TheBmpHasTheSizeAndColoursOfThePicture()
    {
        using var dir = new TempDir();
        var img = Picture(17, 9);
        var path = dir.Combine("f.bmp");

        BackgroundRenderer.WriteBmp(img, path);

        var bytes = File.ReadAllBytes(path);
        Assert.Equal((byte)'B', bytes[0]);
        Assert.Equal(17, BitConverter.ToInt32(bytes, 18));
        Assert.Equal(9, BitConverter.ToInt32(bytes, 22));
        Assert.Equal(54 + (((17 * 3) + 3) & ~3) * 9, bytes.Length);
        Assert.Equal(60, bytes[54]);
    }
}

public class BackgroundEditorStoreTests
{
    [Fact]
    public void TheFiveSlotsTheirPartsAndTheQualityComeBack()
    {
        using var dir = new TempDir();
        var store = new BackgroundEditorStore(new ModLoader.Core.AppDataPaths(dir.Path), new ModLoader.Logging.MemoryOperationLog());
        var saved = new SavedBackgroundEditor
        {
            Quality = VideoQuality.Maximum,
            Crossfade = false,
            Slots = [new SavedBackground("a.mp4", BackgroundEdits.None with { Brightness = 10 }, 20, 35), null, new SavedBackground("b.png", BackgroundEdits.None)],
        };

        store.Save(saved);
        var back = store.Load();

        Assert.Equal(VideoQuality.Maximum, back.Quality);
        Assert.False(back.Crossfade);
        Assert.Equal(3, back.Slots.Count);
        Assert.Equal((20.0, 35.0), (back.Slots[0]!.TrimStart!.Value, back.Slots[0]!.TrimEnd!.Value));
        Assert.Equal(10, back.Slots[0]!.Edits.Brightness);
        Assert.Null(back.Slots[1]);
    }

    [Fact]
    public void TheFirstEditorsPlainListIsStillRead()
    {
        using var dir = new TempDir();
        var paths = new ModLoader.Core.AppDataPaths(dir.Path);
        File.WriteAllText(Path.Combine(paths.Config, "menu-background-editor.json"),
            """[ { "SourcePath": "foto.png", "Edits": { "Zoom": 1.5, "Darken": 30 } } ]""");

        var back = new BackgroundEditorStore(paths, new ModLoader.Logging.MemoryOperationLog()).Load();

        Assert.Equal(VideoQuality.Balanced, back.Quality);
        Assert.Equal("foto.png", Assert.Single(back.Slots)!.SourcePath);
        Assert.Equal(1.5, back.Slots[0]!.Edits.Zoom);
    }
}
