using ModLoader.Backgrounds;
using ModLoader.Services.SteamLook;
using ModLoader.Sprays;
using ModLoader.Steam;

namespace ModLoader.Tests.Sprays;

public class WatermarkTests
{
    private static RgbaImage Plain(int width, int height, byte r, byte g, byte b, byte a = 255)
    {
        var image = new RgbaImage(width, height);
        for (var i = 0; i < image.Pixels.Length; i += 4)
        {
            (image.Pixels[i], image.Pixels[i + 1], image.Pixels[i + 2], image.Pixels[i + 3]) = (r, g, b, a);
        }

        return image;
    }

    private static byte[] At(RgbaImage image, int x, int y) => image.Pixels[(((y * image.Width) + x) * 4)..((((y * image.Width) + x) * 4) + 4)];

    [Fact]
    public void GoesSmallInTheBottomRightCornerAndLeavesTheRestAlone()
    {
        var picture = Watermark.Put(Plain(1920, 1088, 10, 20, 30), Plain(64, 64, 250, 0, 0));
        var (x, y, side) = Watermark.Place(1920, 1088);

        Assert.True(At(picture, (int)(x + (side / 2)), (int)(y + (side / 2)))[0] > 200);
        Assert.Equal([10, 20, 30, 255], At(picture, 5, 5));
        Assert.Equal([10, 20, 30, 255], At(picture, 1919, 1087));
        Assert.Equal([10, 20, 30, 255], At(picture, (int)x - 3, (int)y - 3));
        Assert.InRange(side * side / (1920.0 * 1088), 0, 0.02);
    }

    [Fact]
    public void ATinyPictureStaysAsItIs()
    {
        var picture = Watermark.Put(Plain(40, 40, 1, 2, 3), Plain(64, 64, 250, 0, 0));

        Assert.All(Enumerable.Range(0, 40), n => Assert.Equal([1, 2, 3, 255], At(picture, n, n)));
    }

    [Fact]
    public void ABackgroundHasItOnlyWhenAsked()
    {
        var source = Plain(320, 180, 10, 20, 30);
        var logo = Plain(64, 64, 250, 0, 0);
        var (x, y, side) = Watermark.Place(320, 180);
        var centre = ((int)(x + (side / 2)), (int)(y + (side / 2)));

        Assert.Equal(10, At(BackgroundRenderer.Render(source, BackgroundEdits.None, 320, 180), centre.Item1, centre.Item2)[0]);
        Assert.True(At(BackgroundRenderer.Render(source, BackgroundEdits.None, 320, 180, logo), centre.Item1, centre.Item2)[0] > 200);
        Assert.Equal(10, source.Pixels[0]);
    }

    [Fact]
    public void TheLogoOfTheGameInSteamNeverHasIt()
    {
        var state = SteamArtState.Empty;
        var logo = Plain(64, 64, 250, 0, 0);

        Assert.Equal(SteamArtPainter.Preview(state, SteamArtKind.Logo, 200).Pixels, SteamArtPainter.Preview(state, SteamArtKind.Logo, 200, logo).Pixels);
        Assert.NotEqual(SteamArtPainter.Preview(state, SteamArtKind.Wide, 200).Pixels, SteamArtPainter.Preview(state, SteamArtKind.Wide, 200, logo).Pixels);
    }
}
