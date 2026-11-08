namespace ModLoader.Sprays;

/// <summary>A frame of the spray editor: an RGB ring (the hue goes once around it) or a solid colour.</summary>
/// <param name="StartHue">RGB frames: hue (0–360) at the top centre; it grows clockwise around the frame.</param>
public sealed record FrameStyle(string Id, string Name, bool Solid, double StartHue = 0, byte R = 0, byte G = 0, byte B = 0);

/// <summary>
/// The frames offered by «Agregar marco»: square, straight corners, a band 4 % of the side wide running right along the
/// edge (placed over the canvas it sits flush with the spray's border), transparent everywhere else, so it goes over the
/// picture as its own layer.
/// </summary>
public static class SprayFrames
{
    /// <summary>Margin between the edge of the frame picture and the band: none, the frame is flush with the border.</summary>
    public const double Inset = 0;

    /// <summary>Width of the band, as a share of the side (the proportion of the reference frames).</summary>
    public const double Thickness = 0.04;

    public static readonly IReadOnlyList<FrameStyle> Rgb =
    [
        new("rgb-verde", "RGB · verde arriba", false, 120),
        new("rgb-magenta", "RGB · magenta arriba", false, 300),
        new("rgb-amarillo", "RGB · amarillo arriba", false, 60),
        new("rgb-cian", "RGB · cian arriba", false, 180),
        new("rgb-rojo", "RGB · rojo arriba", false, 0),
        new("rgb-azul", "RGB · azul arriba", false, 240),
    ];

    public static readonly IReadOnlyList<FrameStyle> Solids =
    [
        new("rojo", "Rojo", true, R: 235, G: 30, B: 40),
        new("amarillo", "Amarillo", true, R: 250, G: 220, B: 20),
        new("rosa", "Rosa", true, R: 245, G: 60, B: 160),
        new("verde", "Verde", true, R: 40, G: 210, B: 70),
        new("azul", "Azul", true, R: 30, G: 80, B: 240),
        new("cian", "Cian", true, R: 20, G: 220, B: 235),
        new("morado", "Morado", true, R: 140, G: 50, B: 230),
        new("blanco", "Blanco", true, R: 250, G: 250, B: 250),
        new("negro", "Negro", true, R: 18, G: 18, B: 22),
    ];

    public static FrameStyle? Find(string id) => Rgb.Concat(Solids).FirstOrDefault(s => s.Id == id);

    /// <summary>The frame as a <paramref name="size"/> × <paramref name="size"/> picture with anti-aliased edges.</summary>
    public static RgbaImage Render(FrameStyle style, int size)
    {
        ArgumentNullException.ThrowIfNull(style);
        var img = new RgbaImage(size, size);
        var outer = size * Inset;
        var inner = outer + Math.Max(1.5, size * Thickness);
        var c = size / 2.0;
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                // Coverage of the band [outer, inner) from the edge, measured to the nearest side (box filter of one pixel).
                var cover = Coverage(x, y, size, outer, inner);
                if (cover <= 0)
                {
                    continue;
                }

                byte r, g, b;
                if (style.Solid)
                {
                    (r, g, b) = (style.R, style.G, style.B);
                }
                else
                {
                    // Angle clockwise from the top centre, 0–360.
                    var angle = (Math.Atan2(x + 0.5 - c, -(y + 0.5 - c)) * 180 / Math.PI + 360) % 360;
                    (r, g, b) = Hue((style.StartHue + angle) % 360);
                }

                img.Set(x, y, r, g, b, ImageOps.ClampByte(cover * 255));
            }
        }

        return img;
    }

    private static double Coverage(int x, int y, int size, double outer, double inner)
    {
        // Distance from the pixel's edges to the nearest side of the picture, sampled 4×4 inside the pixel.
        var hits = 0;
        for (var sy = 0; sy < 4; sy++)
        {
            for (var sx = 0; sx < 4; sx++)
            {
                var px = x + ((sx + 0.5) / 4);
                var py = y + ((sy + 0.5) / 4);
                var d = Math.Min(Math.Min(px, size - px), Math.Min(py, size - py));
                if (d >= outer && d < inner)
                {
                    hits++;
                }
            }
        }

        return hits / 16.0;
    }

    /// <summary>Fully saturated colour of hue <paramref name="h"/> (0–360).</summary>
    private static (byte R, byte G, byte B) Hue(double h)
    {
        var x = 1 - Math.Abs((h / 60 % 2) - 1);
        var (r, g, b) = h switch
        {
            < 60 => (1.0, x, 0.0),
            < 120 => (x, 1.0, 0.0),
            < 180 => (0.0, 1.0, x),
            < 240 => (0.0, x, 1.0),
            < 300 => (x, 0.0, 1.0),
            _ => (1.0, 0.0, x),
        };
        return (ImageOps.ClampByte(r * 255), ImageOps.ClampByte(g * 255), ImageOps.ClampByte(b * 255));
    }
}
