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
    public void FramesAreABandWithTheReferenceProportionsAndTheHueGoesAround()
    {
        var size = 1000;
        var frame = SprayFrames.Render(SprayFrames.Find("rgb-verde")!, size);
        // Flush with the border: the band runs from the very edge to 4 % of the side; transparent inside.
        Assert.Equal(255, frame.Get(0, 500).A);
        Assert.Equal(255, frame.Get(999, 500).A);
        Assert.Equal(255, frame.Get(500, 0).A);
        Assert.Equal(255, frame.Get(0, 0).A);
        Assert.Equal(255, frame.Get(20, 500).A);
        Assert.Equal(0, frame.Get(60, 500).A);
        Assert.Equal(0, frame.Get(500, 500).A);
        // Top centre green, right centre blue-ish, bottom centre magenta, left centre orange (hue grows clockwise).
        var top = frame.Get(500, 20);
        Assert.True(top.G > 200 && top.R < 60 && top.B < 60);
        var bottom = frame.Get(500, 980);
        Assert.True(bottom.R > 200 && bottom.B > 200 && bottom.G < 60);
        var right = frame.Get(980, 500);
        Assert.True(right.B > 200 && right.R < 60);
        var left = frame.Get(20, 500);
        Assert.True(left.R > 200 && left.G > 100 && left.B < 60); // orange, as in the reference

        // The other starts of the reference: magenta, yellow and cyan at the top.
        Assert.True(SprayFrames.Render(SprayFrames.Find("rgb-magenta")!, 200).Get(100, 4).B > 200);
        Assert.True(SprayFrames.Render(SprayFrames.Find("rgb-amarillo")!, 200).Get(100, 4).G > 200);
        Assert.True(SprayFrames.Render(SprayFrames.Find("rgb-cian")!, 200).Get(100, 4) is { G: > 200, B: > 200, R: < 60 });

        // Solid colours are one colour all round.
        var red = SprayFrames.Render(SprayFrames.Find("rojo")!, 200);
        Assert.Equal(red.Get(4, 100), red.Get(100, 196));
        Assert.Equal(9, SprayFrames.Solids.Count);
    }

    [Fact]
    public void ALayerIsBlendedOverThePictureWithoutChangingIt()
    {
        var picture = Disc(64, 20);
        var copy = (byte[])picture.Pixels.Clone();
        var frame = SprayFrames.Render(SprayFrames.Find("blanco")!, 64);
        var composed = ImageOps.Over(picture, frame);
        Assert.Equal(copy, picture.Pixels); // the picture layer is untouched
        Assert.Equal((250, 250, 250, 255), ToTuple(composed.Get(1, 32))); // the frame band, right on the edge
        Assert.Equal((220, 30, 30, 255), ToTuple(composed.Get(32, 32))); // the picture inside the frame
        Assert.Equal(0, composed.Get(8, 8).A); // between the band and the picture stays transparent
    }

    [Fact]
    public void BackgroundRemovalFollowsAGradientBackdropAndStopsAtTheOutline()
    {
        // A vertical gradient backdrop (light blue to pink) with a character: black outline around a skin-coloured face
        // that has a white eye highlight (same white as nothing in the backdrop) — the backdrop goes, the face stays.
        var img = new RgbaImage(120, 120);
        for (var y = 0; y < 120; y++)
        {
            for (var x = 0; x < 120; x++)
            {
                var t = y / 119.0;
                img.Set(x, y, (byte)(160 + (90 * t)), (byte)(200 - (40 * t)), (byte)(250 - (40 * t)), 255);
                var d = Math.Sqrt(((x - 60) * (x - 60)) + ((y - 60) * (y - 60)));
                if (d < 34)
                {
                    img.Set(x, y, 20, 15, 25, 255); // outline
                }

                if (d < 30)
                {
                    img.Set(x, y, 250, 215, 190, 255); // face
                }
            }
        }

        img.Set(55, 55, 255, 255, 255, 255); // eye highlight
        var result = Assert.Single(BackgroundRemover.Remove([img]));
        Assert.Equal(0, result.Get(2, 2).A);       // top of the gradient
        Assert.Equal(0, result.Get(117, 117).A);   // bottom of the gradient (far from the border colour of the top)
        Assert.Equal(0, result.Get(60, 10).A);     // between the border and the character
        Assert.Equal(255, result.Get(60, 60).A);   // face
        Assert.Equal(255, result.Get(55, 55).A);   // eye highlight kept
        Assert.Equal(255, result.Get(60, 28).A);   // outline kept
    }

    [Fact]
    public void ATwoToneBackdropIsRecognised()
    {
        // Left half dark blue, right half yellow, a green figure in the middle.
        var img = new RgbaImage(80, 80);
        for (var y = 0; y < 80; y++)
        {
            for (var x = 0; x < 80; x++)
            {
                img.Set(x, y, x < 40 ? (byte)20 : (byte)240, x < 40 ? (byte)30 : (byte)220, x < 40 ? (byte)120 : (byte)30, 255);
                if (x is > 25 and < 55 && y is > 25 and < 55)
                {
                    img.Set(x, y, 30, 200, 60, 255);
                }
            }
        }

        Assert.True(BackgroundRemover.EstimateBackdrop(img).Count >= 2);
        var result = Assert.Single(BackgroundRemover.Remove([img]));
        Assert.Equal(0, result.Get(5, 40).A);
        Assert.Equal(0, result.Get(75, 40).A);
        Assert.Equal(255, result.Get(40, 40).A);
    }

    [Fact]
    public void TheCutEdgeLosesTheBackdropColour()
    {
        // A red figure on white with a soft, half-white edge: after removal the edge pixel is red, half transparent.
        var img = RgbaImage.Solid(40, 40, 255, 255, 255);
        for (var y = 10; y < 30; y++)
        {
            for (var x = 10; x < 30; x++)
            {
                img.Set(x, y, 220, 20, 20, 255);
            }

            img.Set(9, y, 238, 138, 138, 255); // mixed red and white
        }

        var result = Assert.Single(BackgroundRemover.Remove([img]));
        var edge = result.Get(9, 20);
        Assert.InRange(edge.A, 60, 220);
        Assert.InRange(edge.R, 200, 240);
        Assert.InRange(edge.G, 0, 60); // no white fringe left in it
        Assert.Equal((220, 20, 20, 255), ToTuple(result.Get(20, 20)));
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

    [Fact]
    public void AFramedPictureLosesItsMarginAndTheBackdropInside()
    {
        // A meme-like picture: black margin, white backdrop inside it, a character with an outline and a white highlight.
        var img = RgbaImage.Solid(100, 100, 10, 10, 10);
        for (var y = 6; y < 94; y++)
        {
            for (var x = 6; x < 94; x++)
            {
                img.Set(x, y, 252, 252, 252, 255);
                var d = Math.Sqrt(((x - 50) * (x - 50)) + ((y - 50) * (y - 50)));
                if (d < 25)
                {
                    img.Set(x, y, 30, 25, 40, 255);
                }

                if (d < 22)
                {
                    img.Set(x, y, 120, 210, 200, 255);
                }
            }
        }

        img.Set(50, 45, 252, 252, 252, 255); // highlight inside the character: same white as the backdrop
        var result = Assert.Single(BackgroundRemover.Remove([img]));
        Assert.Equal(0, result.Get(2, 2).A);    // margin
        Assert.Equal(0, result.Get(12, 12).A);  // white backdrop inside the margin
        Assert.Equal(255, result.Get(50, 60).A); // character
        Assert.Equal(255, result.Get(50, 45).A); // highlight kept
    }

    [Fact]
    public void ATransparentStillSprayIsNotTakenForALenticularOne()
    {
        // The colour under the transparency differs per mipmap (it is filled in before compressing): only what shows counts.
        var spray = SprayBuilder.BuildForGame("estatico", [Disc(256, 70)], SprayBuilder.AnimationFps);
        Assert.True(spray.Info.MipCount > 1);
        Assert.Null(SprayBuilder.ReadLenticularLevels(spray.Vtf));
        var lenti = SprayBuilder.BuildLenticular("lenti", [Disc(256, 70), Disc(128, 20, 20, 30, 220)]);
        Assert.Equal(2, SprayBuilder.ReadLenticularLevels(lenti.Vtf)!.Count);
    }

    [Fact]
    public void AGapInTheOutlineDoesNotLetTheBackdropIntoAWhiteJacket()
    {
        // White backdrop; a character outlined in black whose jacket is the same white; the outline has a 3 px gap.
        var img = RgbaImage.Solid(120, 120, 255, 255, 255);
        for (var y = 0; y < 120; y++)
        {
            for (var x = 0; x < 120; x++)
            {
                var d = Math.Sqrt(((x - 60) * (x - 60)) + ((y - 60) * (y - 60)));
                if (d is >= 36 and < 40 && !(y < 60 && Math.Abs(x - 60) <= 1))
                {
                    img.Set(x, y, 15, 15, 20, 255); // outline with a gap at the top
                }
            }
        }

        var result = Assert.Single(BackgroundRemover.Remove([img]));
        Assert.Equal(0, result.Get(5, 5).A);      // the backdrop goes
        Assert.Equal(255, result.Get(60, 70).A);  // the white jacket inside the outline stays
        Assert.Equal(255, result.Get(45, 60).A);
        Assert.Equal(255, result.Get(60, 98).A);  // the outline stays
    }

    [Fact]
    public void WhenTheCutWouldTakeTheCharacterNothingIsRemoved()
    {
        // The backdrop's gradient runs straight into the character (no outline at all): rather than eat it, keep it.
        var img = new RgbaImage(100, 100);
        for (var y = 0; y < 100; y++)
        {
            for (var x = 0; x < 100; x++)
            {
                var d = Math.Sqrt(((x - 50) * (x - 50)) + ((y - 50) * (y - 50)));
                var v = (byte)Math.Clamp(255 - (d < 45 ? (45 - d) * 3.5 : 0), 0, 255);
                img.Set(x, y, v, v, (byte)Math.Max(0, v - 40), 255);
            }
        }

        var result = Assert.Single(BackgroundRemover.Remove([img]));
        Assert.Equal(255, result.Get(50, 50).A);
    }

    /// <summary>A black backdrop and a character whose hair is black too (a disc of skin with a black fringe around it).</summary>
    private static (RgbaImage Image, float[] Mask) BlackHairOnBlack()
    {
        var img = RgbaImage.Solid(100, 100, 6, 6, 8);
        var mask = new float[100 * 100];
        for (var y = 0; y < 100; y++)
        {
            for (var x = 0; x < 100; x++)
            {
                var d = Math.Sqrt(((x - 50) * (x - 50)) + ((y - 50) * (y - 50)));
                if (d < 20)
                {
                    img.Set(x, y, 245, 210, 190, 255); // face
                }
                else if (d < 34)
                {
                    img.Set(x, y, 14, 12, 16, 255); // hair, almost the backdrop's black
                }

                // What a segmentation network says: the face and hair are the character, soft on the hair tips.
                mask[(y * 100) + x] = d < 32 ? 1f : d < 35 ? 0.2f : 0f;
            }
        }

        return (img, mask);
    }

    [Fact]
    public void TheSubjectMaskRescuesHairOfTheBackdropsColour()
    {
        var (img, mask) = BlackHairOnBlack();
        var byColour = Assert.Single(BackgroundRemover.Remove([img]));
        Assert.Equal(0, byColour.Get(50, 20).A); // colours alone take the black hair for backdrop

        var result = Assert.Single(BackgroundRemover.Remove([img], _ => mask));
        Assert.Equal(255, result.Get(50, 20).A);  // hair kept
        Assert.Equal(255, result.Get(50, 50).A);  // face kept
        Assert.Equal(0, result.Get(3, 3).A);      // backdrop gone
        Assert.InRange(result.Get(50, 16).A, 60, 254); // hair tip: soft, not cut
        Assert.Equal((14, 12, 16), (result.Get(50, 20).R, result.Get(50, 20).G, result.Get(50, 20).B)); // its own colour
    }

    [Fact]
    public void OnABusyBackdropTheMaskDecides()
    {
        // A noisy, multicolour backdrop the colour method cannot read; the mask marks the centre square.
        var rng = new Random(3);
        var img = new RgbaImage(80, 80);
        var mask = new float[80 * 80];
        for (var y = 0; y < 80; y++)
        {
            for (var x = 0; x < 80; x++)
            {
                img.Set(x, y, (byte)rng.Next(256), (byte)rng.Next(256), (byte)rng.Next(256), 255);
                var inside = x is >= 15 and < 65 && y is >= 15 and < 65; // a character filling ~40 % of the spray
                mask[(y * 80) + x] = inside ? 1f : 0f;
            }
        }

        var result = Assert.Single(BackgroundRemover.Remove([img], _ => mask));
        Assert.Equal(0, result.Get(5, 5).A);
        Assert.Equal(255, result.Get(40, 40).A);
        Assert.Equal(img.Get(40, 40), result.Get(40, 40)); // the subject's pixels are untouched
    }

    [Fact]
    public void AMaskThatMissesTheSubjectIsNotTrusted()
    {
        // White backdrop and a big red figure the network does not recognise (it marks almost nothing): the colour cut is used.
        var img = RgbaImage.Solid(60, 60, 255, 255, 255);
        for (var y = 10; y < 50; y++)
        {
            for (var x = 10; x < 50; x++)
            {
                img.Set(x, y, 200, 30, 30, 255);
            }
        }

        var almostNothing = new float[60 * 60];
        almostNothing[(30 * 60) + 30] = 1f;
        almostNothing[(31 * 60) + 30] = 1f;
        var byColour = Assert.Single(BackgroundRemover.Remove([img]));
        var result = Assert.Single(BackgroundRemover.Remove([img], _ => almostNothing));
        Assert.Equal(byColour.Pixels, result.Pixels);
        Assert.Equal(255, result.Get(15, 15).A);

        var everything = Enumerable.Repeat(1f, 60 * 60).ToArray();
        Assert.Equal(byColour.Pixels, Assert.Single(BackgroundRemover.Remove([img], _ => everything)).Pixels);
    }

    [Fact]
    public void APictureThatIsAlreadyTransparentIsLeftAlone()
    {
        var png = Disc(64, 20);
        var called = false;
        var result = Assert.Single(BackgroundRemover.Remove([png], _ => { called = true; return new float[64 * 64]; }));
        Assert.False(called);
        Assert.Equal(png.Pixels, result.Pixels);
    }

    private static (byte, byte, byte, byte) ToTuple((byte R, byte G, byte B, byte A) p) => (p.R, p.G, p.B, p.A);
}
