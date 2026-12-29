namespace ModLoader.App.Infrastructure.Scenes;

/// <summary>
/// The pixels of a living scene: 480x270 art pixels in memory, no smoothing. Drawing here is a few array writes, so a whole
/// scene with rain, reflections and lights costs about a millisecond. Colours are 0xAARRGGBB; everything ends up opaque.
/// </summary>
public sealed class PixelCanvas
{
    public const int Width = 480;
    public const int Height = 270;

    /// <summary>Row where the ground starts: what the page puts on the floor stands from here down.</summary>
    public const int Ground = 196;

    private static readonly byte[] Order = [0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5];

    public uint[] Pixels { get; } = new uint[Width * Height];

    /// <summary>Threshold 0-15 of the ordered pattern at a point: what makes soft light look like old games.</summary>
    public static int Pattern(int x, int y) => Order[((y & 3) << 2) | (x & 3)];

    public void Dot(double x, double y, uint color)
    {
        int px = (int)x, py = (int)y;
        if ((uint)px < Width && (uint)py < Height && x >= 0 && y >= 0)
        {
            Pixels[(py * Width) + px] = color | 0xFF000000;
        }
    }

    public void Box(double x, double y, int w, int h, uint color)
    {
        int x0 = (int)Math.Floor(x), y0 = (int)Math.Floor(y);
        int x1 = Math.Min(Width, x0 + w), y1 = Math.Min(Height, y0 + h);
        x0 = Math.Max(0, x0);
        y0 = Math.Max(0, y0);
        if (x1 <= x0)
        {
            return;
        }

        for (var row = y0; row < y1; row++)
        {
            Pixels.AsSpan((row * Width) + x0, x1 - x0).Fill(color | 0xFF000000);
        }
    }

    /// <summary>A see-through box (<paramref name="alpha"/> 0-255).</summary>
    public void Veil(double x, double y, int w, int h, uint color, int alpha)
    {
        int x0 = Math.Max(0, (int)Math.Floor(x)), y0 = Math.Max(0, (int)Math.Floor(y));
        int x1 = Math.Min(Width, (int)Math.Floor(x) + w), y1 = Math.Min(Height, (int)Math.Floor(y) + h);
        for (var row = y0; row < y1; row++)
        {
            for (var i = (row * Width) + x0; i < (row * Width) + x1; i++)
            {
                Pixels[i] = Mix(Pixels[i], color, alpha);
            }
        }
    }

    public static uint Mix(uint below, uint above, int alpha)
    {
        var keep = 256 - alpha;
        var rb = (((below & 0xFF00FF) * (uint)keep) + ((above & 0xFF00FF) * (uint)alpha)) >> 8;
        var g = (((below & 0x00FF00) * (uint)keep) + ((above & 0x00FF00) * (uint)alpha)) >> 8;
        return 0xFF000000 | (rb & 0xFF00FF) | (g & 0x00FF00);
    }

    /// <summary>Adds light to a pixel: on something dark it takes its colour, on something bright it hardly shows.</summary>
    /// <param name="strength">0-1.</param>
    public static uint Shine(uint below, uint light, double strength)
    {
        var s = (uint)Math.Clamp(strength * 256, 0, 256);
        return 0xFF000000 | Channel(16) | Channel(8) | Channel(0);

        uint Channel(int at)
        {
            uint a = (below >> at) & 0xFF, b = (((light >> at) & 0xFF) * s) >> 8;
            return (a + b - (a * b / 255)) << at;
        }
    }

    public void Line(double x0, double y0, double x1, double y1, uint color, int thick = 1)
    {
        var steps = Math.Max(1, (int)Math.Ceiling(Math.Max(Math.Abs(x1 - x0), Math.Abs(y1 - y0))));
        for (var i = 0; i <= steps; i++)
        {
            var t = (double)i / steps;
            Box(x0 + ((x1 - x0) * t), y0 + ((y1 - y0) * t), thick, thick, color);
        }
    }

    public void Disc(double cx, double cy, double radius, uint color)
    {
        for (var y = (int)(cy - radius); y <= cy + radius; y++)
        {
            var half = Math.Sqrt(Math.Max(0, (radius * radius) - ((y - cy) * (y - cy))));
            Box(cx - half, y, (int)(half * 2) + 1, 1, color);
        }
    }

    /// <summary>Soft round light with the ordered pattern.</summary>
    public void Glow(double cx, double cy, double radius, uint color, int alpha, double flat = 1)
    {
        int x0 = Math.Max(0, (int)(cx - radius)), x1 = Math.Min(Width - 1, (int)(cx + radius));
        int y0 = Math.Max(0, (int)(cy - (radius * flat))), y1 = Math.Min(Height - 1, (int)(cy + (radius * flat)));
        for (var y = y0; y <= y1; y++)
        {
            var dy = (y - cy) / flat;
            for (var x = x0; x <= x1; x++)
            {
                var d = 1 - (Math.Sqrt(((x - cx) * (x - cx)) + (dy * dy)) / radius);
                if (d > 0)
                {
                    var level = (int)((d * 3.4) + (Pattern(x, y) / 16.0));
                    if (level > 0)
                    {
                        var i = (y * Width) + x;
                        Pixels[i] = Mix(Pixels[i], color, Math.Min(255, alpha * level / 3));
                    }
                }
            }
        }
    }

    /// <summary>A beam of light from a point: <paramref name="angle"/> in radians (0 is right, up is positive), fading away.</summary>
    public void Beam(double x, double y, double angle, double spread, double length, uint color, int alpha)
    {
        double cos = Math.Cos(angle), sin = -Math.Sin(angle), tan = Math.Tan(spread);
        double fx = x + (cos * length), fy = y + (sin * length), wide = (tan * length) + 2;
        int x0 = Math.Max(0, (int)(Math.Min(x, fx) - wide)), x1 = Math.Min(Width - 1, (int)(Math.Max(x, fx) + wide));
        int y0 = Math.Max(0, (int)(Math.Min(y, fy) - wide)), y1 = Math.Min(Height - 1, (int)(Math.Max(y, fy) + wide));
        for (var py = y0; py <= y1; py++)
        {
            for (var px = x0; px <= x1; px++)
            {
                double dx = px - x, dy = py - y, along = (dx * cos) + (dy * sin);
                if (along < 0 || along > length)
                {
                    continue;
                }

                var off = Math.Abs((dy * cos) - (dx * sin)) / ((along * tan) + 1);
                if (off < 1)
                {
                    var power = (1 - (along / length)) * (off < 0.5 ? 1 : 0.55);
                    var level = (int)((power * 4) + (Pattern(px, py) / 16.0));
                    var i = (py * Width) + px;
                    Pixels[i] = Mix(Pixels[i], color, alpha * level / 4);
                }
            }
        }
    }

    /// <summary>Turns the rows above <paramref name="line"/> upside down below it, moving like water.</summary>
    public void Mirror(int line, int rows, double t, uint water, int tint, double squeeze = 1, double wave = 1.6)
    {
        Span<uint> row = stackalloc uint[Width];
        for (var k = 0; k < rows && line + k < Height; k++)
        {
            var from = line - 1 - (int)(k * squeeze);
            if (from < 0)
            {
                return;
            }

            Pixels.AsSpan(from * Width, Width).CopyTo(row);
            var shift = (int)Math.Round(Math.Sin((k * 0.9) + (t * 2.1)) * wave * (0.4 + ((double)k / rows)));
            var to = (line + k) * Width;
            var dim = Math.Min(255, tint + (k * 40 / rows));
            for (var x = 0; x < Width; x++)
            {
                Pixels[to + x] = Mix(row[Math.Clamp(x + shift, 0, Width - 1)], water, dim);
            }
        }
    }

    /// <summary>The same reflection, but only a trace of it over what is there: wet asphalt.</summary>
    public void Wet(int line, int rows, double t, int alpha, double squeeze = 1.6)
    {
        for (var k = 0; k < rows && line + k < Height; k++)
        {
            var from = line - 6 - (int)(k * squeeze);
            if (from < 0)
            {
                return;
            }

            var shift = (int)Math.Round(Math.Sin((k * 1.3) + (t * 3)) * 1.4);
            for (var x = 0; x < Width; x++)
            {
                var i = ((line + k) * Width) + x;
                var strength = alpha * (rows - k) / rows;
                Pixels[i] = Mix(Pixels[i], Pixels[(from * Width) + Math.Clamp(x + shift, 0, Width - 1)], strength);
            }
        }
    }

    public void Draw(SceneLayer layer)
    {
        foreach (var (start, length) in layer.Runs)
        {
            layer.Pixels.AsSpan(start, length).CopyTo(Pixels.AsSpan(start, length));
        }
    }

    /// <summary>The layer moved to the right, going round: what leaves by one side comes in by the other.</summary>
    public void Draw(SceneLayer layer, int shift)
    {
        foreach (var (start, length) in layer.Runs)
        {
            int row = start / Width * Width, x = start - row + shift;
            var fits = Math.Clamp(Width - x, 0, length); // before the right edge
            layer.Pixels.AsSpan(start, fits).CopyTo(Pixels.AsSpan(row + Math.Min(x, Width - 1)));
            layer.Pixels.AsSpan(start + fits, length - fits).CopyTo(Pixels.AsSpan(row + Math.Max(0, x - Width)));
        }
    }

    /// <param name="rows">Only its first rows: the rest is under the water.</param>
    public void Draw(SceneSprite sprite, int frame, double x, double y, bool flip = false, int rows = int.MaxValue)
    {
        int left = (int)Math.Floor(x), top = (int)Math.Floor(y), cell = PixelArt.Wrap(frame, sprite.Frames) * sprite.Width;
        for (var sy = 0; sy < Math.Min(rows, sprite.Height); sy++)
        {
            var py = top + sy;
            if ((uint)py >= Height)
            {
                continue;
            }

            for (var sx = 0; sx < sprite.Width; sx++)
            {
                var px = left + sx;
                var color = sprite.Pixels[(sy * sprite.Stride) + cell + (flip ? sprite.Width - 1 - sx : sx)];
                if ((uint)px < Width && color >> 24 > 127)
                {
                    Pixels[(py * Width) + px] = color | 0xFF000000;
                }
            }
        }
    }

    /// <summary>Lights up (or darkens) everything: lightning, an explosion, a lamp failing.</summary>
    public void Flash(uint color, int alpha) => Veil(0, 0, Width, Height, color, alpha);
}
