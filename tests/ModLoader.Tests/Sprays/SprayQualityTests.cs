using ModLoader.Sprays;

namespace ModLoader.Tests.Sprays;

/// <summary>Quality of what EITOX writes: edges next to transparency, the DXT fit, «Ajustar», the GIF frames and the edits.</summary>
public class SprayQualityTests
{
    /// <summary>An opaque red disc on a transparent square, the case of a character PNG with empty space around it.</summary>
    private static RgbaImage Disc(int size, int radius, byte r = 220, byte g = 30, byte b = 30)
    {
        var img = new RgbaImage(size, size);
        var c = size / 2.0;
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                var d = Math.Sqrt(((x + 0.5 - c) * (x + 0.5 - c)) + ((y + 0.5 - c) * (y + 0.5 - c)));
                var a = Math.Clamp(radius + 0.5 - d, 0, 1); // anti-aliased edge
                if (a > 0)
                {
                    img.Set(x, y, r, g, b, (byte)Math.Round(a * 255));
                }
            }
        }

        return img;
    }

    [Fact]
    public void BleedingFillsOnlyInvisiblePixelsWithTheirNeighboursColour()
    {
        var disc = Disc(64, 20);
        var bled = ImageOps.BleedTransparent(disc);
        for (var i = 0; i < disc.Pixels.Length; i += 4)
        {
            Assert.Equal(disc.Pixels[i + 3], bled.Pixels[i + 3]); // alpha untouched
            if (disc.Pixels[i + 3] > 0)
            {
                Assert.Equal(disc.Pixels[i], bled.Pixels[i]); // what shows is untouched
            }
        }

        // Next to the edge, the invisible pixels now carry red instead of black.
        Assert.Equal((220, 30, 30, 0), ToTuple(bled.Get(32, 32 - 22)));
    }

    [Fact]
    public void ADxt5EdgeKeepsItsColourInsteadOfDarkening()
    {
        // 1 opaque red pixel column next to fully transparent black: the block's colours must not be pulled towards black.
        var img = new RgbaImage(4, 4);
        for (var y = 0; y < 4; y++)
        {
            img.Set(0, y, 230, 40, 40, 255);
            img.Set(1, y, 230, 40, 40, 128);
        }

        var decoded = Dxt.Decompress(Dxt.Compress(ImageOps.BleedTransparent(img), dxt5: true), 4, 4, dxt5: true);
        var (r, g, b, _) = decoded.Get(0, 0);
        Assert.InRange(r, 220, 240);
        Assert.InRange(g, 30, 50);
        Assert.InRange(b, 30, 50);
        var half = decoded.Get(1, 0);
        Assert.InRange(half.R, 220, 240); // the half-transparent edge keeps the colour, so no dark fringe in the game
    }

    [Fact]
    public void TheDxtFitFollowsTheColoursNotTheirBoundingBox()
    {
        // A diagonal gradient from orange to blue: the corners of the colour box are colours that are not in the block.
        var img = new RgbaImage(4, 4);
        for (var i = 0; i < 16; i++)
        {
            var t = i / 15.0;
            img.Set(i % 4, i / 4, (byte)(250 - (220 * t)), (byte)(140 - (40 * t)), (byte)(20 + (215 * t)), 255);
        }

        var decoded = Dxt.Decompress(Dxt.Compress(img, dxt5: false), 4, 4, dxt5: false);

        // The two ends of the gradient come back close to orange and blue. With the corners of the colour box as end
        // points (orange-with-blue and dark-green) the closest palette entry to pure orange was 161 levels away.
        Assert.True(Distance(img.Get(0, 0), decoded.Get(0, 0)) < 30, $"naranja a {Distance(img.Get(0, 0), decoded.Get(0, 0)):0}");
        Assert.True(Distance(img.Get(3, 3), decoded.Get(3, 3)) < 30, $"azul a {Distance(img.Get(3, 3), decoded.Get(3, 3)):0}");

        // On average no worse than the 4 levels a DXT block has for 16 different colours allow.
        double err = 0;
        for (var i = 0; i < 16; i++)
        {
            err += Math.Pow(Distance(img.Get(i % 4, i / 4), decoded.Get(i % 4, i / 4)), 2);
        }

        Assert.True(Math.Sqrt(err / 16) < 35, $"error medio {Math.Sqrt(err / 16):0.0}");
    }

    private static double Distance((byte R, byte G, byte B, byte A) a, (byte R, byte G, byte B, byte A) b) =>
        Math.Sqrt(Math.Pow(a.R - b.R, 2) + Math.Pow(a.G - b.G, 2) + Math.Pow(a.B - b.B, 2));

    [Fact]
    public void FitUsesWhatThePictureShowsNotItsTransparentMargins()
    {
        // A 1000 × 1000 PNG with a 200 × 400 figure in the middle: the figure fills the canvas height, the margins stick out.
        var (x, y, w, h) = ImageOps.FitContent(1000, 1000, (400, 300, 200, 400), 256);
        var scale = w / 1000;
        Assert.Equal(256, 400 * scale, 3); // figure height = canvas
        Assert.Equal(128, x + ((400 + 100) * scale), 3); // figure centred
        Assert.Equal(128, y + ((300 + 200) * scale), 3);
        Assert.Equal(w, h, 3); // never stretched

        // A plain picture without transparency: contained (its longer side fills the canvas), centred, not deformed.
        var wide = ImageOps.FitContent(800, 400, null, 256);
        Assert.Equal((0d, 64d, 256d, 128d), wide);
        var tall = ImageOps.FitContent(300, 900, null, 256);
        Assert.Equal(256, tall.Height, 3);
        Assert.Equal(300 / 900.0, tall.Width / tall.Height, 6);
    }

    [Fact]
    public void ShortGifsKeepEveryFrame()
    {
        var frames = Enumerable.Range(0, 7).Select(i => RgbaImage.Solid(32, 32, (byte)(i * 30), 0, 0)).ToList();
        Assert.Equal([0, 1, 2, 3, 4, 5, 6], FrameSelector.Representative(frames));
        var ten = Enumerable.Range(0, 10).Select(i => RgbaImage.Solid(32, 32, (byte)(i * 20), 0, 0)).ToList();
        Assert.Equal(10, FrameSelector.Representative(ten).Count);
    }

    [Fact]
    public void LongGifsGetTenFramesFromStartToEndNotTheFirstTen()
    {
        var frames = Enumerable.Range(0, 40).Select(i => RgbaImage.Solid(32, 32, (byte)(i * 6), (byte)(255 - (i * 6)), 0)).ToList();
        var picked = FrameSelector.Representative(frames);
        Assert.Equal(10, picked.Count);
        Assert.Equal(0, picked[0]);
        Assert.Equal(39, picked[^1]);
        Assert.Equal(picked.Order(), picked);
        Assert.True(picked[5] > 15); // spread over the whole animation
    }

    [Fact]
    public void RepeatedFramesAreSkipped()
    {
        // 30 frames that hold 3 poses of 10 identical frames each: only the 3 poses are worth keeping.
        var frames = Enumerable.Range(0, 30).Select(i => RgbaImage.Solid(32, 32, (byte)(i / 10 * 100), 50, 50)).ToList();
        Assert.Equal([0, 10, 20], FrameSelector.Representative(frames));
    }

    [Fact]
    public void EditsTurnMirrorAndAdjustWithoutTouchingTransparency()
    {
        var img = new RgbaImage(4, 2);
        img.Set(0, 0, 255, 0, 0, 255); // red at the top left
        img.Set(3, 1, 0, 0, 255, 40);  // faint blue at the bottom right

        var turned = new ImageEdits().RotatedRight().Apply(img);
        Assert.Equal((2, 4), (turned.Width, turned.Height));
        Assert.Equal((255, 0, 0, 255), ToTuple(turned.Get(1, 0))); // top left goes to the top right

        var mirrored = new ImageEdits().Mirrored().Apply(img);
        Assert.Equal((255, 0, 0, 255), ToTuple(mirrored.Get(3, 0)));

        var brighter = new ImageEdits { Brightness = 50, Contrast = 20, Saturation = -100, Exposure = 10, Sharpness = 60 }.Apply(img);
        for (var i = 3; i < img.Pixels.Length; i += 4)
        {
            Assert.Equal(img.Pixels[i], brighter.Pixels[i]);
        }

        var grey = brighter.Get(0, 0);
        Assert.True(grey.R == grey.G && grey.G == grey.B); // saturation -100 is grey
        Assert.True(new ImageEdits().IsNone);
        Assert.False(new ImageEdits { Sharpness = 1 }.IsNone);
        Assert.Same(img, new ImageEdits().Apply(img));
    }

    [Fact]
    public void TextIsDrawnOverTheVisiblePart()
    {
        var picture = Disc(200, 60);
        var text = RgbaImage.Solid(100, 20, 255, 255, 255);
        var stamped = new ImageEdits().WithText(text, "hola").Apply(picture);
        Assert.Equal((200, 200), (stamped.Width, stamped.Height));
        // The text sits inside the disc's area (40…160), in its lower part, and is white there.
        Assert.Equal((255, 255, 255, 255), ToTuple(stamped.Get(100, 140)));
        Assert.Equal(0, stamped.Get(5, 5).A); // the transparent corner stays transparent
        Assert.Null(new ImageEdits().WithText(null, "x").Text);
    }

    [Fact]
    public void ATransparentFigureKeepsItsTransparencyAndNoHaloInTheFile()
    {
        // Full path: a figure with an anti-aliased edge, written as the game will read it.
        var figure = Disc(512, 200, 40, 200, 90);
        var spray = SprayBuilder.BuildForGame("figura", [figure], SprayBuilder.AnimationFps);
        Assert.Equal(VtfFormat.Dxt5, spray.Info.Format);
        Assert.True(spray.Vtf.Length <= SprayBuilder.SafeLimitBytes);
        var back = VtfFile.ReadFrames(spray.Vtf)[0];
        var k = back.Width / 512.0;
        Assert.True(back.Get(2, 2).A < 8); // corners stay transparent
        // Every visible pixel near the edge keeps the figure's colour (no dark rim).
        for (var angle = 0; angle < 360; angle += 15)
        {
            var rad = angle * Math.PI / 180;
            var x = (int)((256 + (Math.Cos(rad) * 199.5)) * k);
            var y = (int)((256 + (Math.Sin(rad) * 199.5)) * k);
            var p = back.Get(x, y);
            if (p.A > 60)
            {
                Assert.InRange(p.G, 170, 230);
            }
        }
    }

    [Theory]
    [InlineData(1, 1)]       // tiny picture
    [InlineData(3000, 40)]   // extremely wide
    [InlineData(40, 3000)]   // extremely tall
    public void ExtremePicturesFitWithoutDistortion(int w, int h)
    {
        var (_, _, fw, fh) = ImageOps.FitContent(w, h, null, 256);
        Assert.Equal(w / (double)h, fw / fh, 6);
        Assert.Equal(256, Math.Max(fw, fh), 6);
    }

    private static (byte, byte, byte, byte) ToTuple((byte R, byte G, byte B, byte A) p) => (p.R, p.G, p.B, p.A);
}
