namespace ModLoader.Sprays;

/// <summary>
/// The simple edits of the spray editor, kept apart from the picture so they can be changed or undone at any time:
/// quarter turns, mirroring and the basic light and colour sliders (each from -100 to 100; sharpness from 0 to 100).
/// Transparency is never touched.
/// </summary>
public sealed record ImageEdits
{
    public static readonly ImageEdits None = new();

    /// <summary>Quarter turns clockwise (0–3).</summary>
    public int Rotation { get; init; }
    public bool FlipHorizontal { get; init; }
    public bool FlipVertical { get; init; }
    public int Brightness { get; init; }
    public int Contrast { get; init; }
    public int Saturation { get; init; }
    public int Exposure { get; init; }
    public int Sharpness { get; init; }

    /// <summary>Text drawn over the picture (white letters with a dark outline, transparent around), or null.</summary>
    public RgbaImage? Text { get; init; }

    /// <summary>The words of <see cref="Text"/>, to show and edit them again.</summary>
    public string TextContent { get; init; } = string.Empty;

    public bool HasColorChanges => Brightness != 0 || Contrast != 0 || Saturation != 0 || Exposure != 0 || Sharpness != 0;

    public bool IsNone => this == None;

    public ImageEdits RotatedRight() => this with { Rotation = (Rotation + 1) % 4 };

    /// <summary>Mirrors what is on screen left to right, whatever the rotation.</summary>
    public ImageEdits Mirrored() => Rotation % 2 == 0 ? this with { FlipHorizontal = !FlipHorizontal } : this with { FlipVertical = !FlipVertical };

    public ImageEdits WithoutColor() => this with { Brightness = 0, Contrast = 0, Saturation = 0, Exposure = 0, Sharpness = 0 };

    public ImageEdits WithText(RgbaImage? text, string content) => this with { Text = text, TextContent = text is null ? string.Empty : content };

    /// <summary>The picture with these edits: mirror, turn, light and colour, sharpness, then the text on top.</summary>
    public RgbaImage Apply(RgbaImage src)
    {
        ArgumentNullException.ThrowIfNull(src);
        var img = src;
        if (FlipHorizontal)
        {
            img = ImageOps.Flip(img, horizontal: true);
        }

        if (FlipVertical)
        {
            img = ImageOps.Flip(img, horizontal: false);
        }

        img = ImageOps.Rotate(img, Rotation);
        if (Brightness != 0 || Contrast != 0 || Saturation != 0 || Exposure != 0)
        {
            img = AdjustColor(img);
        }

        if (Sharpness > 0)
        {
            img = Sharpen(img, Sharpness / 100.0);
        }

        if (Text is not null)
        {
            img = StampText(img, Text);
        }

        return img;
    }

    /// <summary>
    /// The text across the lower part of what the picture shows: as wide as 90 % of the visible area (never taller than a
    /// quarter of it), its bottom a little above the bottom of the visible area. A picture with transparent margins keeps
    /// them; the text is blended over it.
    /// </summary>
    private static RgbaImage StampText(RgbaImage img, RgbaImage text)
    {
        var area = ImageOps.VisibleBounds(img) ?? (0, 0, img.Width, img.Height);
        var scale = Math.Min(area.Width * 0.9 / text.Width, area.Height * 0.25 / text.Height);
        var w = text.Width * scale;
        var h = text.Height * scale;
        var x = area.X + ((area.Width - w) / 2);
        var y = area.Y + area.Height - h - (area.Height * 0.04);
        var layer = ImageOps.Place(text, img.Width, img.Height, scale, scale, x, y);
        return ImageOps.Over(img, layer);
    }

    private RgbaImage AdjustColor(RgbaImage src)
    {
        // A lookup table per channel value for exposure, brightness and contrast; saturation mixes with the grey level.
        var exposure = Math.Pow(2, Exposure / 50.0); // ±2 stops
        var brightness = Brightness * 0.6; // up to ±60 levels
        var contrast = Contrast >= 0 ? 1 + (Contrast / 50.0) : 1 + (Contrast / 125.0); // ×3 … ×0.2
        var lut = new byte[256];
        for (var v = 0; v < 256; v++)
        {
            var x = (v * exposure) + brightness;
            x = ((x - 128) * contrast) + 128;
            lut[v] = ImageOps.ClampByte(x);
        }

        var saturation = 1 + (Saturation / 100.0); // 0 (grey) … 2
        var dst = new RgbaImage(src.Width, src.Height, (byte[])src.Pixels.Clone());
        var p = dst.Pixels;
        for (var i = 0; i < p.Length; i += 4)
        {
            double r = lut[p[i]], g = lut[p[i + 1]], b = lut[p[i + 2]];
            if (Saturation != 0)
            {
                var grey = (0.299 * r) + (0.587 * g) + (0.114 * b);
                r = grey + ((r - grey) * saturation);
                g = grey + ((g - grey) * saturation);
                b = grey + ((b - grey) * saturation);
            }

            p[i] = ImageOps.ClampByte(r);
            p[i + 1] = ImageOps.ClampByte(g);
            p[i + 2] = ImageOps.ClampByte(b);
        }

        return dst;
    }

    /// <summary>Unsharp mask on the colour (3×3 blur, alpha-weighted so transparent neighbours add no dark rim).</summary>
    private static RgbaImage Sharpen(RgbaImage src, double amount)
    {
        var w = src.Width;
        var h = src.Height;
        var s = src.Pixels;
        var dst = new RgbaImage(w, h, (byte[])s.Clone());
        var d = dst.Pixels;
        var k = amount * 1.5;
        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w; x++)
            {
                var i = ((y * w) + x) * 4;
                if (s[i + 3] == 0)
                {
                    continue;
                }

                double r = 0, g = 0, b = 0, wsum = 0;
                for (var dy = -1; dy <= 1; dy++)
                {
                    var yy = Math.Clamp(y + dy, 0, h - 1);
                    for (var dx = -1; dx <= 1; dx++)
                    {
                        var j = ((yy * w) + Math.Clamp(x + dx, 0, w - 1)) * 4;
                        var a = s[j + 3];
                        r += s[j] * a;
                        g += s[j + 1] * a;
                        b += s[j + 2] * a;
                        wsum += a;
                    }
                }

                d[i] = ImageOps.ClampByte(s[i] + ((s[i] - (r / wsum)) * k));
                d[i + 1] = ImageOps.ClampByte(s[i + 1] + ((s[i + 1] - (g / wsum)) * k));
                d[i + 2] = ImageOps.ClampByte(s[i + 2] + ((s[i + 2] - (b / wsum)) * k));
            }
        }

        return dst;
    }
}
