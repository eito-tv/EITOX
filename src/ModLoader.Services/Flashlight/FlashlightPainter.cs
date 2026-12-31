using ModLoader.Services.Editing;
using ModLoader.Sprays;

namespace ModLoader.Services.Flashlight;

/// <param name="Image">What is seen on the wall, on black.</param>
/// <param name="Amount">The light it gives, as a share of the game's own (1 = the same).</param>
public sealed record Painted(RgbaImage Image, double Amount)
{
    /// <summary>With this little the player would see nothing in the dark.</summary>
    public bool IsAlmostDark => Amount < 0.08;
}

/// <summary>
/// Paints the flashlight: the light behind, the pictures over it, a round edge, the ring and the brightness. The game takes
/// the texture as light, so black is dark. It can be bigger and brighter than the game's own flashlight (DU39): the only limit
/// is the texture, how far it gets and how white it can be.
/// </summary>
public static class FlashlightPainter
{
    /// <summary>The side of the game's own texture.</summary>
    public const int TextureSide = 512;

    /// <summary>The light of the game's own flashlight (<see cref="LightOf"/>), measured in the version of 2026-12: only for when it cannot be read.</summary>
    public const double UsualGameLight = 0.099;

    /// <summary>The most <see cref="FlashlightLook.Size"/> can be: the light of the game, which does not fill its texture, does at 135.</summary>
    public const int MostSize = 150;

    /// <summary>How the game turns the value of a texture into light: measured in it, 6.3 times for 6.4 worked out.</summary>
    private const double Gamma = 2.2;

    /// <summary>The ring, in shares of the radius: its middle and half its width.</summary>
    private const double RingAt = 0.93, RingHalf = 0.045;

    private static readonly double[] Linear = [.. Enumerable.Range(0, 256).Select(v => Math.Pow(v / 255.0, Gamma))];

    /// <summary>The average light of a texture: 0 black, 1 all white. It does not depend on its size.</summary>
    public static double LightOf(RgbaImage image)
    {
        ArgumentNullException.ThrowIfNull(image);
        double sum = 0;
        for (var i = 0; i < image.Pixels.Length; i += 4)
        {
            sum += Luma(Linear[image.Pixels[i]], Linear[image.Pixels[i + 1]], Linear[image.Pixels[i + 2]]);
        }

        return sum / (image.Width * image.Height);
    }

    /// <param name="light">The picture of <see cref="LightKind.Picture"/>.</param>
    /// <param name="pictures">Bottom first.</param>
    /// <param name="side">512 for the game; less to show it while it is being made.</param>
    /// <param name="gameLight"><see cref="LightOf"/> the game's own flashlight.</param>
    public static Painted Paint(FlashlightLook look, RgbaImage? light, IReadOnlyList<PlacedPicture> pictures, int side = TextureSide, double gameLight = UsualGameLight)
    {
        ArgumentNullException.ThrowIfNull(look);
        ArgumentNullException.ThrowIfNull(pictures);
        var size = Math.Clamp(look.Size, 10, MostSize) / 100.0;
        // What is bigger than the texture is cut round: the light itself cannot go past it.
        var width = Math.Min(1, size);
        // …and fades before it, or the cut would be seen.
        var softness = Math.Max(Math.Clamp(look.Softness, 0, 100) / 100.0, size - 1);
        var canvas = RgbaImage.Solid(side, side, 0, 0, 0);
        if (look.Light is LightKind.Picture && light is not null)
        {
            canvas = ImageOps.Over(canvas, Tint(Place(new PlacedPicture(light, 0, 0, 1, 1), side, size), look.LightColor, 1));
        }

        if (look.Light is LightKind.Smooth)
        {
            canvas = Tint(RgbaImage.Solid(side, side, 255, 255, 255), look.LightColor, Math.Clamp(look.LightLevel, 0, 100) / 100.0);
        }

        foreach (var picture in pictures.Where(p => p.Width > 0 && p.Height > 0))
        {
            canvas = ImageOps.Over(canvas, Place(picture, side, size));
        }

        Finish(canvas, look, width, softness);
        BlackenEdge(canvas);
        // Two stops darker or brighter at the ends, in light and not in the value of the pixel.
        var bright = Scaled(canvas, Math.Pow(Math.Pow(2, Math.Clamp(look.Brightness, -100, 100) / 50.0), 1 / Gamma));
        return new Painted(bright, gameLight > 0 ? LightOf(bright) / gameLight : 1);
    }

    /// <summary>The texture for the game, turned so that it is upright with the weapons the player chose.</summary>
    public static byte[] Texture(RgbaImage image, WeaponGroup upright)
    {
        ArgumentNullException.ThrowIfNull(image);
        // Without compressing, as the game's own: a light fades slowly and compressed it is seen in steps.
        return VtfFile.Write([upright is WeaponGroup.Rifles ? ImageOps.Rotate(image, 3) : image], VtfFormat.Bgr888, mipmaps: true, VtfOptions.NoLod);
    }

    /// <summary>A texture of the game as the player sees it with those weapons.</summary>
    public static RgbaImage Upright(RgbaImage texture, WeaponGroup upright) => ImageOps.Rotate(texture, upright is WeaponGroup.Rifles ? 1 : 0);

    /// <summary>How it will be seen: on a brick wall, in the dark. The light is as wide as the picture.</summary>
    public static RgbaImage OnWall(RgbaImage light, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(light);
        const int brickWide = 30, brickTall = 14;
        const double dark = 0.03;
        var wall = new RgbaImage(width, height);
        var side = Math.Min(width, height);
        for (var y = 0; y < height; y++)
        {
            var row = y / brickTall;
            for (var x = 0; x < width; x++)
            {
                var along = x + (row % 2 * brickWide / 2);
                var mortar = y % brickTall == 0 || along % brickWide == 0;
                // Each brick a little different, always the same.
                var tone = mortar ? 0.34 : 0.78 + ((((row * 7919) + (along / brickWide * 104729)) % 17) / 100.0) + (y % brickTall == 1 ? 0.1 : 0);
                var (lx, ly) = ((x - ((width - side) / 2.0)) * light.Width / side, (y - ((height - side) / 2.0)) * light.Height / side);
                var (r, g, b, _) = lx >= 0 && ly >= 0 && lx < light.Width && ly < light.Height ? light.Get((int)lx, (int)ly) : default;
                byte Lit(double paint, byte value) => ImageOps.ClampByte(255 * Math.Pow(paint * tone * (dark + Linear[value]), 1 / Gamma));
                wall.Set(x, y, Lit(0.80, r), Lit(0.84, g), Lit(0.92, b), 255);
            }
        }

        return wall;
    }

    /// <summary>The picture on a transparent canvas; the size of the light takes everything towards the middle.</summary>
    private static RgbaImage Place(PlacedPicture p, int side, double scale)
    {
        double X(double v) => (0.5 + ((v - 0.5) * scale)) * side;
        return ImageOps.Place(p.Picture, side, side, p.Width * scale * side / p.Picture.Width, p.Height * scale * side / p.Picture.Height, X(p.X), X(p.Y));
    }

    private static RgbaImage Tint(RgbaImage image, int color, double level)
    {
        double r = ((color >> 16) & 255) / 255.0 * level, g = ((color >> 8) & 255) / 255.0 * level, b = (color & 255) / 255.0 * level;
        var p = image.Pixels;
        for (var i = 0; i < p.Length; i += 4)
        {
            p[i] = ImageOps.ClampByte(p[i] * r);
            p[i + 1] = ImageOps.ClampByte(p[i + 1] * g);
            p[i + 2] = ImageOps.ClampByte(p[i + 2] * b);
        }

        return image;
    }

    /// <summary>The round edge and the ring.</summary>
    private static void Finish(RgbaImage canvas, FlashlightLook look, double width, double softness)
    {
        var side = canvas.Width;
        var radius = side / 2.0 * width;
        var hasRing = look.Ring is not RingKind.None;
        // With a ring, what is inside ends where it starts.
        var end = hasRing ? RingAt : 1;
        // At least a pixel and a half, so that a clean edge is not a staircase.
        var fade = Math.Max(softness * end, 1.5 / radius);
        var half = RingHalf * (1 + softness);
        var p = canvas.Pixels;
        for (var y = 0; y < side; y++)
        {
            for (var x = 0; x < side; x++)
            {
                double dx = x + 0.5 - (side / 2.0), dy = y + 0.5 - (side / 2.0);
                var r = Math.Sqrt((dx * dx) + (dy * dy)) / radius;
                var i = ((y * side) + x) * 4;
                var inside = Ease((end - r) / fade);
                double red = p[i] * inside, green = p[i + 1] * inside, blue = p[i + 2] * inside;
                if (hasRing)
                {
                    var ring = Ease(1 - (Math.Abs(r - RingAt) / half)) * Ease((1 - r) * radius / 1.5);
                    if (ring > 0)
                    {
                        var c = look.Ring is RingKind.Rainbow ? Hue(((Math.Atan2(dx, -dy) * 180 / Math.PI) + 360) % 360) : look.RingColor;
                        red += (((c >> 16) & 255) - red) * ring;
                        green += (((c >> 8) & 255) - green) * ring;
                        blue += ((c & 255) - blue) * ring;
                    }
                }

                (p[i], p[i + 1], p[i + 2], p[i + 3]) = (ImageOps.ClampByte(red), ImageOps.ClampByte(green), ImageOps.ClampByte(blue), 255);
            }
        }
    }

    /// <summary>The last row on each side: with light in it the game would show a square.</summary>
    private static void BlackenEdge(RgbaImage canvas)
    {
        var side = canvas.Width;
        for (var i = 0; i < side; i++)
        {
            canvas.Set(i, 0, 0, 0, 0, 255);
            canvas.Set(i, side - 1, 0, 0, 0, 255);
            canvas.Set(0, i, 0, 0, 0, 255);
            canvas.Set(side - 1, i, 0, 0, 0, 255);
        }
    }

    private static RgbaImage Scaled(RgbaImage image, double factor)
    {
        var table = Enumerable.Range(0, 256).Select(v => ImageOps.ClampByte(v * factor)).ToArray();
        var result = new RgbaImage(image.Width, image.Height);
        for (var i = 0; i < image.Pixels.Length; i += 4)
        {
            result.Pixels[i] = table[image.Pixels[i]];
            result.Pixels[i + 1] = table[image.Pixels[i + 1]];
            result.Pixels[i + 2] = table[image.Pixels[i + 2]];
            result.Pixels[i + 3] = 255;
        }

        return result;
    }

    private static double Luma(double r, double g, double b) => (0.2126 * r) + (0.7152 * g) + (0.0722 * b);

    private static double Ease(double t)
    {
        t = Math.Clamp(t, 0, 1);
        return t * t * (3 - (2 * t));
    }

    /// <summary>0xRRGGBB of a hue (0–360), as bright as it gets.</summary>
    private static int Hue(double h)
    {
        int Channel(double n)
        {
            var k = (n + (h / 60)) % 6;
            return (int)Math.Round(255 * (1 - Math.Clamp(Math.Min(k, 4 - k), 0, 1)));
        }

        return (Channel(5) << 16) | (Channel(3) << 8) | Channel(1);
    }
}
