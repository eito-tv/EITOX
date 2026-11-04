namespace ModLoader.Sprays;

/// <summary>
/// Simple, offline background removal for sprays: the background is the dominant colour of the image border, and it is
/// flood-filled from the edges inward, so the same colour inside the subject (not touching the edge) is kept. The pixels
/// just outside the removed area get a soft alpha ramp to avoid a jagged outline. Works best on flat or near-flat backgrounds.
/// </summary>
public static class BackgroundRemover
{
    /// <summary>Default colour distance (RGB, 0–441) still considered background.</summary>
    public const int DefaultTolerance = 48;

    /// <summary>Removes the background of every frame, using the background colour of the first one. The inputs are not changed.</summary>
    public static IReadOnlyList<RgbaImage> Remove(IReadOnlyList<RgbaImage> frames, int tolerance = DefaultTolerance)
    {
        ArgumentNullException.ThrowIfNull(frames);
        if (frames.Count == 0 || EstimateBackground(frames[0]) is not { } bg)
        {
            return [.. frames.Select(Copy)];
        }

        return [.. frames.Select(f => Remove(f, bg, tolerance))];
    }

    /// <summary>Most frequent opaque colour along the border (5-bit buckets, averaged); null when the border is already transparent.</summary>
    public static (byte R, byte G, byte B)? EstimateBackground(RgbaImage img)
    {
        ArgumentNullException.ThrowIfNull(img);
        var buckets = new Dictionary<int, (long R, long G, long B, int N)>();
        foreach (var (x, y) in Border(img.Width, img.Height))
        {
            var (r, g, b, a) = img.Get(x, y);
            if (a <= 8)
            {
                continue;
            }

            var key = ((r >> 3) << 10) | ((g >> 3) << 5) | (b >> 3);
            buckets.TryGetValue(key, out var s);
            buckets[key] = (s.R + r, s.G + g, s.B + b, s.N + 1);
        }

        if (buckets.Count == 0)
        {
            return null;
        }

        var best = buckets.Values.MaxBy(v => v.N);
        return ((byte)(best.R / best.N), (byte)(best.G / best.N), (byte)(best.B / best.N));
    }

    private static RgbaImage Remove(RgbaImage src, (byte R, byte G, byte B) bg, int tolerance)
    {
        var w = src.Width;
        var h = src.Height;
        var dst = Copy(src);
        var removed = new bool[w * h];
        var queue = new Queue<int>();

        bool IsBackground(int i)
        {
            var p = i * 4;
            return src.Pixels[p + 3] <= 8 || Distance(src.Pixels, p, bg) <= tolerance;
        }

        foreach (var (x, y) in Border(w, h))
        {
            var i = (y * w) + x;
            if (!removed[i] && IsBackground(i))
            {
                removed[i] = true;
                queue.Enqueue(i);
            }
        }

        while (queue.Count > 0)
        {
            var i = queue.Dequeue();
            var x = i % w;
            var y = i / w;
            Span<int> next = [x > 0 ? i - 1 : -1, x < w - 1 ? i + 1 : -1, y > 0 ? i - w : -1, y < h - 1 ? i + w : -1];
            foreach (var n in next)
            {
                if (n >= 0 && !removed[n] && IsBackground(n))
                {
                    removed[n] = true;
                    queue.Enqueue(n);
                }
            }
        }

        for (var i = 0; i < removed.Length; i++)
        {
            var p = i * 4;
            if (removed[i])
            {
                dst.Pixels[p + 3] = 0;
                continue;
            }

            // Soft edge: a kept pixel touching the removed area fades with how close it still is to the background colour.
            var x = i % w;
            var y = i / w;
            var touches = (x > 0 && removed[i - 1]) || (x < w - 1 && removed[i + 1]) || (y > 0 && removed[i - w]) || (y < h - 1 && removed[i + w]);
            var d = Distance(src.Pixels, p, bg);
            if (touches && d < tolerance * 2)
            {
                dst.Pixels[p + 3] = ImageOps.ClampByte(src.Pixels[p + 3] * (d - tolerance) / tolerance);
            }
        }

        return dst;
    }

    private static double Distance(byte[] px, int p, (byte R, byte G, byte B) c)
    {
        var dr = px[p] - c.R;
        var dg = px[p + 1] - c.G;
        var db = px[p + 2] - c.B;
        return Math.Sqrt((dr * dr) + (dg * dg) + (db * db));
    }

    private static IEnumerable<(int X, int Y)> Border(int w, int h)
    {
        for (var x = 0; x < w; x++)
        {
            yield return (x, 0);
            if (h > 1)
            {
                yield return (x, h - 1);
            }
        }

        for (var y = 1; y < h - 1; y++)
        {
            yield return (0, y);
            if (w > 1)
            {
                yield return (w - 1, y);
            }
        }
    }

    private static RgbaImage Copy(RgbaImage img) => new(img.Width, img.Height, (byte[])img.Pixels.Clone());
}
