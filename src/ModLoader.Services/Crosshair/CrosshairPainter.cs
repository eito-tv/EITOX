using ModLoader.Services.Flashlight;
using ModLoader.Sprays;

namespace ModLoader.Services.Crosshair;

/// <summary>A place on the crosshair, in pixels of the screen from its middle.</summary>
public readonly record struct Area(double Left, double Top, double Right, double Bottom)
{
    public double Width => Right - Left;
    public double Height => Bottom - Top;

    /// <summary>The farthest it gets from the middle, sideways or up and down.</summary>
    public double Reach => Math.Max(Math.Max(-Left, Right), Math.Max(-Top, Bottom));

    public static Area Around(IEnumerable<Area> areas)
    {
        var all = areas.ToList();
        return all.Count == 0 ? default : new Area(all.Min(a => a.Left), all.Min(a => a.Top), all.Max(a => a.Right), all.Max(a => a.Bottom));
    }
}

/// <summary>Draws a crosshair. What the player sees in EITOX and what reaches the game are the same drawing.</summary>
public static class CrosshairPainter
{
    /// <summary>The measures of the pieces are for a screen this tall; in others it takes the same part of the screen.</summary>
    public const int ScreenLines = 1080;

    /// <summary>The interface of the game divides the height of any screen in this many units.</summary>
    private const double PixelsPerUnit = ScreenLines / 480.0;

    /// <summary>Of the texture in each unit: enough for a screen of 4K.</summary>
    private const int DetailPerUnit = 4;

    /// <summary>How far from the middle it can get, in pixels: more would cover the game.</summary>
    public const double MostReach = 120;

    private const int MostSide = 128;

    /// <summary>Every piece in its place.</summary>
    /// <param name="pictures">The pictures of the pieces, by their file.</param>
    /// <param name="side">Pixels of the drawing.</param>
    /// <param name="span">What it covers of the screen, in its pixels, with the middle in the middle.</param>
    public static RgbaImage Paint(CrosshairLook look, IReadOnlyDictionary<string, RgbaImage> pictures, int side, double span)
    {
        ArgumentNullException.ThrowIfNull(look);
        ArgumentNullException.ThrowIfNull(pictures);
        var canvas = RgbaImage.Solid(side, side, 0, 0, 0, 0);
        var scale = side / span;
        foreach (var piece in look.Pieces)
        {
            var picture = piece.File is { } file ? pictures.GetValueOrDefault(file) : null;
            if (piece.Kind is not PieceKind.Picture)
            {
                Draw(canvas, scale, piece);
            }
            else if (picture is not null)
            {
                Draw(canvas, scale, piece, picture);
            }
        }

        if (look.Outline > 0)
        {
            AddOutline(canvas, look.Outline * scale);
        }

        var opacity = Math.Clamp(look.Opacity, 0, 100);
        for (var i = 3; i < canvas.Pixels.Length; i += 4)
        {
            canvas.Pixels[i] = (byte)(canvas.Pixels[i] * opacity / 100);
        }

        return canvas;
    }

    /// <summary>What the pieces take, without the black edge.</summary>
    public static Area AreaOf(IEnumerable<CrosshairPiece> pieces, IReadOnlyDictionary<string, RgbaImage> pictures)
    {
        ArgumentNullException.ThrowIfNull(pieces);
        ArgumentNullException.ThrowIfNull(pictures);
        return Area.Around(pieces.Select(p => AreaOf(p, p.File is { } f ? pictures.GetValueOrDefault(f) : null)));
    }

    /// <summary>What a piece takes.</summary>
    public static Area AreaOf(CrosshairPiece piece, RgbaImage? picture = null)
    {
        ArgumentNullException.ThrowIfNull(piece);
        double half = piece.Size / 2, line = piece.Thickness / 2;
        IEnumerable<(double X, double Y)> Box(double left, double top, double right, double bottom) => [(left, top), (right, top), (right, bottom), (left, bottom)];
        IEnumerable<(double X, double Y)> corners = piece.Kind switch
        {
            PieceKind.Cross => [.. Box(piece.Gap, -line, half, line), .. piece.Arms >= 2 ? Box(-half, -line, -piece.Gap, line) : [],
                .. piece.Arms >= 3 ? Box(-line, piece.Gap, line, half) : [], .. piece.Arms >= 4 ? Box(-line, -half, line, -piece.Gap) : []],
            PieceKind.Line => Box(-half, -line, half, line),
            PieceKind.Arrow => Box(-half, piece.Gap, half, piece.Gap + half + ArrowDepth(piece)),
            PieceKind.Picture => picture is not null && SizeOf(piece, picture) is var (w, h) ? Box(-w / 2, -h / 2, w / 2, h / 2) : [(0, 0)],
            _ => Box(-half, -half, half, half),
        };
        var (sin, cos) = Math.SinCos(piece.Kind is PieceKind.Dot or PieceKind.Circle ? 0 : piece.Turn * Math.PI / 180); // a circle takes the same however it is turned
        var turned = corners.Select(c => (X: (c.X * cos) - (c.Y * sin), Y: (c.X * sin) + (c.Y * cos))).ToList();
        return new Area(turned.Min(c => c.X) + piece.X, turned.Min(c => c.Y) + piece.Y, turned.Max(c => c.X) + piece.X, turned.Max(c => c.Y) + piece.Y);
    }

    // ---------- For the game ----------

    /// <summary>Units of the interface its square takes: the smallest where it fits.</summary>
    public static int SideInGame(CrosshairLook look, IReadOnlyDictionary<string, RgbaImage> pictures)
    {
        ArgumentNullException.ThrowIfNull(look);
        var needed = (AreaOf(look.Pieces, pictures).Reach + look.Outline + 1) * 2 / PixelsPerUnit;
        var side = 16;
        while (side < needed && side < MostSide)
        {
            side *= 2;
        }

        return side;
    }

    /// <summary>The same, for a texture made by <see cref="ForGame"/>.</summary>
    /// <param name="width">Its pixels.</param>
    public static int SideInGame(int width) => width / DetailPerUnit;

    /// <summary>What a square of the interface covers of the screen, in its pixels.</summary>
    public static double SpanOf(int sideInGame) => sideInGame * PixelsPerUnit;

    /// <summary>The square it takes in the game, drawn as fine as its texture.</summary>
    public static (RgbaImage Image, int SideInGame) ForGame(CrosshairLook look, IReadOnlyDictionary<string, RgbaImage> pictures)
    {
        var side = SideInGame(look, pictures);
        return (Paint(look, pictures, side * DetailPerUnit, SpanOf(side)), side);
    }

    /// <summary>The colours reach under what is not seen: without it, the edges get dark when the game makes it smaller.</summary>
    public static byte[] Texture(RgbaImage image) =>
        VtfFile.Write([ImageOps.BleedTransparent(image)], VtfFormat.Bgra8888, mipmaps: true, VtfOptions.NoLod | VtfOptions.ClampS | VtfOptions.ClampT | VtfOptions.EightBitAlpha);

    // ---------- Pieces ----------

    private static double ArrowDepth(CrosshairPiece piece) => piece.Thickness * 1.4142;

    /// <summary>In the piece: its middle in 0 and without turning.</summary>
    private static bool Contains(CrosshairPiece p, double x, double y)
    {
        var half = p.Size / 2;
        double far = Math.Max(Math.Abs(x), Math.Abs(y)), near = Math.Min(Math.Abs(x), Math.Abs(y));
        switch (p.Kind)
        {
            case PieceKind.Dot:
                return (x * x) + (y * y) <= half * half;
            case PieceKind.Line:
                return Math.Abs(y) <= p.Thickness / 2 && Math.Abs(x) <= half && Math.Abs(x) >= p.Gap;
            case PieceKind.Cross:
                var isArm = near <= p.Thickness / 2 && far <= half && far >= p.Gap;
                return isArm && (far <= p.Thickness / 2 // the middle, of them all
                    || (Math.Abs(x) >= Math.Abs(y) ? x > 0 || p.Arms >= 2 : y > 0 ? p.Arms >= 3 : p.Arms >= 4));
            case PieceKind.Square:
                return far <= half && far >= half - p.Thickness && (p.Gap <= 0 || near >= p.Gap);
            case PieceKind.Circle:
                var r = Math.Sqrt((x * x) + (y * y));
                return r <= half && r >= half - p.Thickness && (p.Gap <= 0 || near >= p.Gap);
            case PieceKind.Arrow:
                var under = y - p.Gap - Math.Abs(x);
                return Math.Abs(x) <= half && under >= 0 && under <= ArrowDepth(p);
            case PieceKind.Heart:
                return LightShapes.Contains(LightShape.Heart, x / half, y / half);
            case PieceKind.Star:
                return LightShapes.Contains(LightShape.Star, x / half, y / half);
            default:
                return false;
        }
    }

    private static void Draw(RgbaImage canvas, double scale, CrosshairPiece piece)
    {
        const int fine = 4; // samples a side in each pixel, for a smooth edge
        var (red, green, blue) = ((byte)(piece.Color >> 16), (byte)(piece.Color >> 8), (byte)piece.Color);
        ForEach(canvas, scale, piece, AreaOf(piece), (at, x, y) =>
        {
            var inside = 0;
            for (var i = 0; i < fine * fine; i++)
            {
                var (px, py) = Local(piece, x + (((i % fine) + 0.5) / fine / scale), y + (((i / fine) + 0.5) / fine / scale));
                inside += Contains(piece, px, py) ? 1 : 0;
            }

            Over(canvas, at, red, green, blue, inside * 255 / (fine * fine));
        });
    }

    private static (double Width, double Height) SizeOf(CrosshairPiece piece, RgbaImage picture)
    {
        var size = piece.Size / Math.Max(picture.Width, picture.Height);
        return (picture.Width * size, picture.Height * size);
    }

    private static void Draw(RgbaImage canvas, double scale, CrosshairPiece piece, RgbaImage picture)
    {
        var (width, height) = SizeOf(piece, picture);
        // Made to its size first (a big photo is averaged, not skipped through) and then turned.
        var small = ImageOps.Fit(picture, Math.Max(1, (int)Math.Round(width * scale)), Math.Max(1, (int)Math.Round(height * scale)), FitMode.Stretch);
        ForEach(canvas, scale, piece, AreaOf(piece, picture), (at, x, y) =>
        {
            var (px, py) = Local(piece, x + (0.5 / scale), y + (0.5 / scale));
            Sample(small, (((px / width) + 0.5) * small.Width) - 0.5, (((py / height) + 0.5) * small.Height) - 0.5, out var c);
            Over(canvas, at, c.R, c.G, c.B, c.A);
        });
    }

    /// <summary>Between its four nearest pixels; outside there is nothing.</summary>
    private static void Sample(RgbaImage image, double x, double y, out (byte R, byte G, byte B, int A) color)
    {
        var (left, top) = ((int)Math.Floor(x), (int)Math.Floor(y));
        double r = 0, g = 0, b = 0, a = 0;
        for (var i = 0; i < 4; i++)
        {
            var (px, py) = (left + (i % 2), top + (i / 2));
            if (px < 0 || py < 0 || px >= image.Width || py >= image.Height)
            {
                continue;
            }

            var from = ((py * image.Width) + px) * 4;
            var weight = (1 - Math.Abs(x - px)) * (1 - Math.Abs(y - py)) * image.Pixels[from + 3];
            r += image.Pixels[from] * weight;
            g += image.Pixels[from + 1] * weight;
            b += image.Pixels[from + 2] * weight;
            a += weight;
        }

        color = a <= 0 ? default : (ImageOps.ClampByte(r / a), ImageOps.ClampByte(g / a), ImageOps.ClampByte(b / a), ImageOps.ClampByte(a));
    }

    /// <summary>From the crosshair to the piece before it was moved and turned.</summary>
    private static (double X, double Y) Local(CrosshairPiece piece, double x, double y)
    {
        (x, y) = (x - piece.X, y - piece.Y);
        if (piece.Turn == 0)
        {
            return (x, y);
        }

        var (sin, cos) = Math.SinCos(-piece.Turn * Math.PI / 180);
        return ((x * cos) - (y * sin), (x * sin) + (y * cos));
    }

    /// <summary>The pixels a piece can touch: where they are in the drawing and in the crosshair (their corner).</summary>
    private static void ForEach(RgbaImage canvas, double scale, CrosshairPiece piece, Area area, Action<int, double, double> paint)
    {
        int First(double from, int length) => Math.Clamp((int)Math.Floor((from * scale) + (length / 2.0)) - 1, 0, length);
        int Last(double to, int length) => Math.Clamp((int)Math.Ceiling((to * scale) + (length / 2.0)) + 1, 0, length);
        int left = First(area.Left, canvas.Width), right = Last(area.Right, canvas.Width);
        Parallel.For(First(area.Top, canvas.Height), Last(area.Bottom, canvas.Height), y =>
        {
            for (var x = left; x < right; x++)
            {
                paint(((y * canvas.Width) + x) * 4, (x - (canvas.Width / 2.0)) / scale, (y - (canvas.Height / 2.0)) / scale);
            }
        });
    }

    private static void Over(RgbaImage canvas, int at, byte red, byte green, byte blue, int alpha)
    {
        if (alpha == 0)
        {
            return;
        }

        var pixels = canvas.Pixels;
        var under = pixels[at + 3] * (255 - alpha) / 255.0;
        var whole = alpha + under;
        byte Mix(byte top, byte bottom) => ImageOps.ClampByte(((top * alpha) + (bottom * under)) / whole);
        (pixels[at], pixels[at + 1], pixels[at + 2], pixels[at + 3]) = (Mix(red, pixels[at]), Mix(green, pixels[at + 1]), Mix(blue, pixels[at + 2]), ImageOps.ClampByte(whole));
    }

    // ---------- The black edge ----------

    /// <summary>Black under what is drawn, up to <paramref name="width"/> pixels from it.</summary>
    private static void AddOutline(RgbaImage canvas, double width)
    {
        var (w, h) = (canvas.Width, canvas.Height);
        var distance = new double[w * h];
        for (var i = 0; i < distance.Length; i++)
        {
            // A pixel half covered has the edge in its middle: that keeps it smooth.
            var alpha = canvas.Pixels[(i * 4) + 3] / 255.0;
            distance[i] = alpha >= 1 ? 0 : alpha <= 0 ? 1e20 : Math.Pow(Math.Max(0, 0.5 - alpha), 2);
        }

        Parallel.For(0, w, x => Spread(distance, x, w, h));
        Parallel.For(0, h, y => Spread(distance, y * w, 1, w));
        for (var i = 0; i < distance.Length; i++)
        {
            var black = Math.Clamp(width + 0.5 - Math.Sqrt(distance[i]), 0, 1) * 255;
            var at = i * 4;
            double alpha = canvas.Pixels[at + 3], under = black * (255 - alpha) / 255, whole = alpha + under;
            if (under > 0)
            {
                for (var c = 0; c < 3; c++)
                {
                    canvas.Pixels[at + c] = ImageOps.ClampByte(canvas.Pixels[at + c] * alpha / whole);
                }

                canvas.Pixels[at + 3] = ImageOps.ClampByte(whole);
            }
        }
    }

    /// <summary>
    /// The square of the distance to the nearest drawn pixel along a row or a column (Felzenszwalb and Huttenlocher, «Distance
    /// Transforms of Sampled Functions»): it takes the same time with any width.
    /// </summary>
    private static void Spread(double[] values, int start, int step, int count)
    {
        var from = new double[count];
        for (var i = 0; i < count; i++)
        {
            from[i] = values[start + (i * step)];
        }

        var (vertex, bounds, k) = (new int[count], new double[count + 1], 0);
        (bounds[0], bounds[1]) = (double.NegativeInfinity, double.PositiveInfinity);
        for (var q = 1; q < count; q++)
        {
            double cross;
            do
            {
                var p = vertex[k];
                cross = (from[q] + ((double)q * q) - from[p] - ((double)p * p)) / (2.0 * (q - p));
            }
            while (cross <= bounds[k] && --k >= 0);

            vertex[++k] = q;
            (bounds[k], bounds[k + 1]) = (cross, double.PositiveInfinity);
        }

        k = 0;
        for (var q = 0; q < count; q++)
        {
            while (bounds[k + 1] < q)
            {
                k++;
            }

            values[start + (q * step)] = ((double)(q - vertex[k]) * (q - vertex[k])) + from[vertex[k]];
        }
    }
}
