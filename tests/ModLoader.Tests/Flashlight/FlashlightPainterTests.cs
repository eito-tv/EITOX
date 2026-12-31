using ModLoader.Services.Editing;
using ModLoader.Services.Flashlight;
using ModLoader.Sprays;

namespace ModLoader.Tests.Flashlight;

/// <summary>What the light looks like and how much it gives.</summary>
public class FlashlightPainterTests
{
    private const int Side = 128;

    /// <summary>A light like the one of the game: flat in the middle, soft, and with nothing near the edge.</summary>
    private static RgbaImage GameLight()
    {
        var img = RgbaImage.Solid(Side, Side, 0, 0, 0);
        for (var y = 0; y < Side; y++)
        {
            for (var x = 0; x < Side; x++)
            {
                var r = Math.Sqrt(Math.Pow(x + 0.5 - (Side / 2.0), 2) + Math.Pow(y + 0.5 - (Side / 2.0), 2)) / (Side / 2.0);
                var v = (byte)(165 * Math.Clamp((0.8 - r) / 0.4, 0, 1));
                img.Set(x, y, v, v, v, 255);
            }
        }

        return img;
    }

    private static readonly double GameAmount = FlashlightPainter.LightOf(GameLight());

    private static Painted Paint(FlashlightLook look, RgbaImage? light = null, params PlacedPicture[] pictures) =>
        FlashlightPainter.Paint(look, light, pictures, Side, GameAmount);

    /// <summary>The farthest point from the middle with any light, as a share of half the texture.</summary>
    private static double Farthest(RgbaImage img)
    {
        var far = 0.0;
        for (var y = 0; y < img.Height; y++)
        {
            for (var x = 0; x < img.Width; x++)
            {
                if (img.Get(x, y) is var c && c.R + c.G + c.B > 12)
                {
                    far = Math.Max(far, Math.Sqrt(Math.Pow(x + 0.5 - (Side / 2.0), 2) + Math.Pow(y + 0.5 - (Side / 2.0), 2)) / (Side / 2.0));
                }
            }
        }

        return far;
    }

    [Fact]
    public void ACopyOfTheGamesLightWithoutChangesIsTheSameLight()
    {
        var game = GameLight();
        var painted = Paint(FlashlightLook.Copy, game);

        Assert.InRange(painted.Amount, 0.98, 1.001);
        foreach (var (x, y) in new[] { (64, 64), (30, 64), (64, 20), (5, 64) })
        {
            Assert.InRange(painted.Image.Get(x, y).R, game.Get(x, y).R - 2, game.Get(x, y).R + 2);
        }
    }

    [Fact]
    public void ItCanGiveMoreLightThanTheGamesUpToWhatATextureCan()
    {
        var game = GameLight();
        var brighter = Paint(FlashlightLook.Copy with { Brightness = 50 }, game);
        Assert.InRange(brighter.Amount, 1.7, 2.05);
        Assert.True(brighter.Image.Get(64, 64).R > game.Get(64, 64).R + 40);

        var white = RgbaImage.Solid(64, 64, 255, 255, 255);
        var most = Paint(new FlashlightLook { Light = LightKind.None, Softness = 0, Brightness = 100 }, null, new PlacedPicture(white, 0, 0, 1, 1));
        Assert.Equal(255, most.Image.Get(64, 64).R);
        Assert.True(most.Amount > 3);
    }

    [Fact]
    public void ItCanOpenMoreThanTheGamesAndNeverAsASquare()
    {
        var game = GameLight();
        Assert.InRange(Farthest(game), 0.72, 0.82);
        var bigger = Farthest(Paint(FlashlightLook.Copy with { Size = 125 }, game).Image);
        Assert.InRange(bigger, 0.92, 1.0);

        // Even a square light, as big as it gets.
        var square = Paint(FlashlightLook.Copy with { Size = FlashlightPainter.MostSize }, RgbaImage.Solid(Side, Side, 200, 200, 200)).Image;
        Assert.InRange(Farthest(square), 0.95, 1.0);
        Assert.Equal((0, 0, 0, 255), square.Get(8, 8));
    }

    [Fact]
    public void DarkerIsDarkerEverywhere()
    {
        var game = GameLight();
        var painted = Paint(FlashlightLook.Copy with { Brightness = -50 }, game);

        Assert.InRange(painted.Amount, 0.45, 0.55);
        Assert.True(painted.Image.Get(64, 64).R < game.Get(64, 64).R - 20);
    }

    [Fact]
    public void TheEdgeIsAlwaysBlackSoTheLightIsNeverASquare()
    {
        var white = RgbaImage.Solid(8, 8, 255, 255, 255);
        foreach (var ring in Enum.GetValues<RingKind>())
        {
            var painted = Paint(new FlashlightLook { Light = LightKind.None, Ring = ring, Size = 100, Softness = 0 }, null, new PlacedPicture(white, -0.5, -0.5, 2, 2)).Image;
            for (var i = 0; i < Side; i++)
            {
                foreach (var (x, y) in new[] { (i, 0), (i, Side - 1), (0, i), (Side - 1, i) })
                {
                    Assert.Equal((0, 0, 0, 255), painted.Get(x, y));
                }
            }
        }
    }

    [Fact]
    public void ThePictureGoesOverTheLightWhereItIsPlacedAndTheOrderCounts()
    {
        var red = RgbaImage.Solid(8, 8, 200, 0, 0);
        var blue = RgbaImage.Solid(8, 8, 0, 0, 200);
        var painted = Paint(new FlashlightLook { Light = LightKind.Smooth, LightLevel = 40 }, null,
            new PlacedPicture(red, 0.25, 0.4, 0.25, 0.2), new PlacedPicture(blue, 0.4, 0.4, 0.2, 0.2)).Image;

        Assert.True(painted.Get(40, 64) is { R: > 60, G: 0, B: 0 });
        Assert.True(painted.Get(60, 64) is { R: 0, G: 0, B: > 60 }); // both are there: the last one is on top
        Assert.True(painted.Get(64, 90) is { R: > 0 } p && p.R == p.G); // the light behind, without a picture
    }

    [Fact]
    public void AStretchedPictureKeepsItsPlace()
    {
        var half = new RgbaImage(2, 1);
        half.Set(0, 0, 255, 0, 0, 255);
        half.Set(1, 0, 0, 255, 0, 255);
        var painted = Paint(new FlashlightLook { Light = LightKind.None }, null, new PlacedPicture(half, 0.2, 0.45, 0.6, 0.1)).Image;

        Assert.True(painted.Get(40, 64) is { R: > 100, G: 0 });
        Assert.True(painted.Get(88, 64) is { R: 0, G: > 100 });
        Assert.Equal(0, painted.Get(64, 40).R);
    }

    [Fact]
    public void TheRingIsOfTheChosenColourAndFollowsTheSize()
    {
        static double Reach(RgbaImage img) => Enumerable.Range(0, Side / 2).Where(x => img.Get(x, Side / 2) is var p && p.R + p.G + p.B > 60).Min();
        var big = Paint(new FlashlightLook { Light = LightKind.None, Ring = RingKind.Color, RingColor = 0x00FF00 }).Image;
        var small = Paint(new FlashlightLook { Light = LightKind.None, Ring = RingKind.Color, RingColor = 0x00FF00, Size = 60 }).Image;

        Assert.True(Reach(small) > Reach(big) + 15);
        Assert.Equal(0, big.Get((int)Reach(big) + 1, Side / 2).R);
        Assert.Equal(0, big.Get(Side / 2, Side / 2).G);
    }

    [Fact]
    public void TheRainbowRingHasEveryColour()
    {
        var img = Paint(new FlashlightLook { Light = LightKind.None, Ring = RingKind.Rainbow }).Image;
        var seen = new HashSet<string>();
        for (var i = 0; i < img.Pixels.Length; i += 4)
        {
            var (r, g, b) = (img.Pixels[i], img.Pixels[i + 1], img.Pixels[i + 2]);
            if (Math.Max(r, Math.Max(g, b)) > 90)
            {
                seen.Add(r > g && r > b ? "rojo" : g > b ? "verde" : "azul");
            }
        }

        Assert.Equal(3, seen.Count);
    }

    [Fact]
    public void TheColourOfTheLightDoesNotTouchThePicture()
    {
        var white = RgbaImage.Solid(8, 8, 180, 180, 180);
        var img = Paint(new FlashlightLook { Light = LightKind.Smooth, LightColor = 0xFF0000, LightLevel = 50 }, null, new PlacedPicture(white, 0.4, 0.4, 0.2, 0.2)).Image;

        Assert.True(img.Get(64, 64) is var c && c.R == c.G && c.G == c.B && c.R > 60);
        Assert.True(img.Get(64, 90) is { R: > 30, G: 0, B: 0 });
    }

    [Fact]
    public void AnAlmostBlackLightSaysSo()
    {
        Assert.True(Paint(new FlashlightLook { Light = LightKind.None }).IsAlmostDark);
        Assert.False(Paint(FlashlightLook.Copy, GameLight()).IsAlmostDark);
    }

    [Theory]
    [InlineData(WeaponGroup.Rifles)]
    [InlineData(WeaponGroup.Pistols)]
    public void TheTextureIsTurnedForTheWeaponsThePlayerChose(WeaponGroup upright)
    {
        // A mark at the top of what the player sees.
        var img = RgbaImage.Solid(FlashlightPainter.TextureSide, FlashlightPainter.TextureSide, 0, 0, 0);
        for (var i = 0; i < 40 * 40; i++)
        {
            img.Set(236 + (i % 40), 40 + (i / 40), 255, 255, 255, 255);
        }

        var vtf = FlashlightPainter.Texture(img, upright);
        var info = VtfFile.ReadInfo(vtf);
        var back = VtfFile.ReadFrames(vtf)[0];

        Assert.Equal((FlashlightPainter.TextureSide, FlashlightPainter.TextureSide, 1, VtfFormat.Bgr888), (info.Width, info.Height, info.Frames, info.Format));
        Assert.True(info.MipCount > 1);
        // The game turns it a quarter to the right with rifles: it is written a quarter to the left.
        Assert.Equal(255, (upright == WeaponGroup.Rifles ? back.Get(60, 256) : back.Get(256, 60)).G);
        Assert.Equal(img.Pixels, FlashlightPainter.Upright(back, upright).Pixels);
    }
}
