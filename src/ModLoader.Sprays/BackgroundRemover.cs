namespace ModLoader.Sprays;

/// <summary>
/// Offline background removal for sprays, tuned for characters (anime art above all) on a backdrop:
/// <list type="bullet">
/// <item>The background is learnt from the image border: up to <see cref="MaxColours"/> dominant colours, so two-tone,
/// gradient or slightly textured backdrops are recognised, not only flat ones.</item>
/// <item>It is removed by growing inwards from the border: a pixel goes if it is close to one of those colours, or if it
/// continues a smooth gradient from the background pixel next to it. The character's outline (line art) stops the growth,
/// so the same colour inside the character (eye highlights, a white shirt, the gaps it encloses) is kept.</item>
/// <item>Along the cut, pixels mixed with the backdrop (hair tips, anti-aliased lines) get partial transparency and the
/// backdrop's colour is taken out of them, so no white or coloured fringe is left.</item>
/// </list>
/// On its own it reads colours, not shapes: with a <c>subject</c> mask (a segmentation network that knows what a
/// character is) both are combined, see <see cref="Remove(IReadOnlyList{RgbaImage}, Func{RgbaImage, float[]}?, int)"/>.
/// </summary>
public static class BackgroundRemover
{
    /// <summary>Default colour distance (RGB, 0–441) still considered background.</summary>
    public const int DefaultTolerance = 48;

    /// <summary>Most backdrop colours learnt from the border.</summary>
    public const int MaxColours = 6;

    /// <summary>Removes the background of every frame, using the backdrop learnt from the first one. The inputs are not changed.</summary>
    public static IReadOnlyList<RgbaImage> Remove(IReadOnlyList<RgbaImage> frames, int tolerance = DefaultTolerance) =>
        Remove(frames, subject: null, tolerance);

    /// <summary>
    /// Removes the background keeping the subject first. <paramref name="subject"/> gives, per pixel, how much it belongs
    /// to the character (0–1, soft on hair); combined with the colour method:
    /// <list type="bullet">
    /// <item>Plain backdrop: a pixel stays if <em>either</em> method keeps it. The colour cut gives exact, clean edges on
    /// the backdrop; the mask rescues what has the backdrop's colour but is the character (black hair on black, a white
    /// sleeve on white).</item>
    /// <item>Busy backdrop: the mask decides (colours cannot), read generously: faint values on hair tips are raised, so
    /// fine strands keep their soft edge instead of being cut.</item>
    /// <item>A mask that finds no subject, or takes the whole picture (an object the network does not know), is not trusted:
    /// the colour method alone is used.</item>
    /// </list>
    /// A picture whose border is already transparent is left as it is.
    /// </summary>
    public static IReadOnlyList<RgbaImage> Remove(IReadOnlyList<RgbaImage> frames, Func<RgbaImage, float[]>? subject, int tolerance = DefaultTolerance)
    {
        ArgumentNullException.ThrowIfNull(frames);
        if (frames.Count == 0 || EstimateBackdrop(frames[0]) is not { Count: > 0 } backdrop)
        {
            return [.. frames.Select(Copy)];
        }

        return [.. frames.Select(f =>
        {
            var byColour = Remove(f, backdrop, tolerance);
            return subject is null ? byColour : WithSubject(f, byColour, subject(f), IsFlat(f, backdrop[0], tolerance));
        })];
    }

    /// <summary>Share of the picture the mask must hold (1 %–97 %) to be trusted.</summary>
    private const double MinSubject = 0.01;
    private const double MaxSubject = 0.97;

    /// <summary>The mask must hold at least this share of what the colour cut keeps, or it missed the subject.</summary>
    private const double MinOfColour = 0.2;

    /// <summary>See <see cref="Remove(IReadOnlyList{RgbaImage}, Func{RgbaImage, float[]}?, int)"/>.</summary>
    public static RgbaImage WithSubject(RgbaImage src, RgbaImage byColour, float[] mask, bool plainBackdrop)
    {
        ArgumentNullException.ThrowIfNull(src);
        ArgumentNullException.ThrowIfNull(byColour);
        ArgumentNullException.ThrowIfNull(mask);
        if (mask.Length != src.Width * src.Height)
        {
            throw new ArgumentException("La máscara no coincide con la imagen.", nameof(mask));
        }

        // The network only knows what it was trained on (characters): when it sees almost nothing, the whole picture, or far
        // less than the colour cut found standing out from the backdrop (an animal, an object, a meme), it is not trusted.
        var share = mask.Average(m => (double)m);
        var byColourShare = byColour.Pixels.Where((_, i) => i % 4 == 3).Average(a => a / 255.0);
        if (share < MinSubject || share > MaxSubject || share < byColourShare * MinOfColour)
        {
            return byColour;
        }

        var dst = new RgbaImage(src.Width, src.Height, (byte[])src.Pixels.Clone());
        var s = src.Pixels;
        var c = byColour.Pixels;
        var d = dst.Pixels;
        for (var i = 0; i < mask.Length; i++)
        {
            var p = i * 4;

            // Generous reading of the mask: from 0.05 it starts to count, from 0.55 it is fully subject. Hair tips and
            // anti-aliased lines, which the network marks with low values, keep a soft but visible edge.
            var subjectAlpha = Math.Clamp((mask[i] - 0.05) / 0.5, 0, 1);
            var colourAlpha = c[p + 3] / 255.0;
            var keep = plainBackdrop ? Math.Max(subjectAlpha, colourAlpha) : subjectAlpha;

            // Where the colour method kept the pixel, its colour already has the backdrop taken out of the edge; elsewhere
            // (rescued hair, a busy backdrop) the original colour is kept.
            if (plainBackdrop && c[p + 3] > 0)
            {
                d[p] = c[p];
                d[p + 1] = c[p + 1];
                d[p + 2] = c[p + 2];
            }

            d[p + 3] = ImageOps.ClampByte(s[p + 3] * keep);
        }

        return dst;
    }

    /// <summary>Most frequent opaque colour along the border; null when the border is already transparent.</summary>
    public static (byte R, byte G, byte B)? EstimateBackground(RgbaImage img) =>
        EstimateBackdrop(img) is { Count: > 0 } colours ? colours[0] : null;

    /// <summary>
    /// The backdrop's colours, most frequent first: the 5-bit colour buckets of the opaque border pixels, merged when close,
    /// kept while each covers at least 3 % of the border (the first always). Empty when the border is transparent.
    /// </summary>
    public static IReadOnlyList<(byte R, byte G, byte B)> EstimateBackdrop(RgbaImage img)
    {
        ArgumentNullException.ThrowIfNull(img);
        var buckets = new Dictionary<int, (long R, long G, long B, int N)>();
        var total = 0;
        foreach (var (x, y) in Border(img.Width, img.Height))
        {
            var (r, g, b, a) = img.Get(x, y);
            if (a <= 8)
            {
                continue;
            }

            total++;
            var key = ((r >> 3) << 10) | ((g >> 3) << 5) | (b >> 3);
            buckets.TryGetValue(key, out var s);
            buckets[key] = (s.R + r, s.G + g, s.B + b, s.N + 1);
        }

        var clusters = new List<(double R, double G, double B, int N)>();
        foreach (var bucket in buckets.Values.OrderByDescending(v => v.N))
        {
            var (r, g, b) = ((double)bucket.R / bucket.N, (double)bucket.G / bucket.N, (double)bucket.B / bucket.N);
            var near = clusters.FindIndex(c => Math.Sqrt(Sq(c.R - r) + Sq(c.G - g) + Sq(c.B - b)) < DefaultTolerance / 2.0);
            if (near >= 0)
            {
                var c = clusters[near];
                var n = c.N + bucket.N;
                clusters[near] = (((c.R * c.N) + (r * bucket.N)) / n, ((c.G * c.N) + (g * bucket.N)) / n, ((c.B * c.N) + (b * bucket.N)) / n, n);
            }
            else
            {
                clusters.Add((r, g, b, bucket.N));
            }
        }

        return [.. clusters
            .OrderByDescending(c => c.N)
            .Where((c, i) => i == 0 || c.N >= total * 0.03)
            .Take(MaxColours)
            .Select(c => (ImageOps.ClampByte(c.R), ImageOps.ClampByte(c.G), ImageOps.ClampByte(c.B)))];
    }

    private static RgbaImage Remove(RgbaImage src, IReadOnlyList<(byte R, byte G, byte B)> backdrop, int tolerance)
    {
        var w = src.Width;
        var h = src.Height;
        var px = src.Pixels;
        var dst = Copy(src);

        // The method depends on the backdrop: a plain one (most of the border is one colour: white, black, a green or blue
        // screen…) is removed with the full tolerance, following its gradients; a busy one only where it clearly is the
        // backdrop. Keeping the character comes first: if what is left is almost nothing, a stricter pass is tried, and if
        // that also eats the character, nothing is removed at all.
        var flat = IsFlat(src, backdrop[0], tolerance);
        var mode = flat ? new Mode(tolerance, Gradient: true, Gap: 2) : new Mode((int)(tolerance * 0.75), Gradient: false, Gap: 2);
        var (removed, colours, toBackdrop, nearest) = Mask(px, w, h, backdrop, mode);
        if (AteTheCharacter(removed, toBackdrop, tolerance))
        {
            (removed, colours, toBackdrop, nearest) = Mask(px, w, h, backdrop, new Mode(tolerance / 2, Gradient: false, Gap: 2));
            if (AteTheCharacter(removed, toBackdrop, tolerance))
            {
                return dst;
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

            // The rim of what stays (2 px): a pixel mixed with the backdrop gets the matching transparency, and the
            // backdrop's share of its colour is taken out (no light or coloured fringe around hair and lines). How much
            // of it is foreground: its distance to the backdrop against that of the clearest foreground pixel next to it.
            var x = i % w;
            var y = i / w;
            if (!NearRemoved(removed, w, h, x, y, 2))
            {
                continue;
            }

            var foreground = ClearestForeground(removed, toBackdrop, w, h, x, y, 3);
            var alpha = toBackdrop[i] <= tolerance * 0.5 ? 0 : foreground > tolerance ? Math.Clamp(toBackdrop[i] / foreground, 0, 1) : 1;
            if (alpha >= 0.98)
            {
                continue;
            }

            if (alpha <= 0.02)
            {
                dst.Pixels[p + 3] = 0;
                continue;
            }

            var bg = colours[nearest[i]];
            dst.Pixels[p] = ImageOps.ClampByte((px[p] - ((1 - alpha) * bg.R)) / alpha);
            dst.Pixels[p + 1] = ImageOps.ClampByte((px[p + 1] - ((1 - alpha) * bg.G)) / alpha);
            dst.Pixels[p + 2] = ImageOps.ClampByte((px[p + 2] - ((1 - alpha) * bg.B)) / alpha);
            dst.Pixels[p + 3] = ImageOps.ClampByte(px[p + 3] * alpha);
        }

        return dst;
    }

    /// <summary>Least share of the picture that must stay: below it the cut took the character too.</summary>
    private const double MinKept = 0.04;

    /// <param name="Tolerance">Colour distance still taken as backdrop.</param>
    /// <param name="Gradient">Follow smooth gradients of the backdrop (only for plain backdrops).</param>
    /// <param name="Gap">The backdrop only advances where it is at least 2·Gap+1 px wide, so it never slips through a small
    /// gap in the character's outline into a jacket or hair of the same colour; the strip it leaves along the lines is taken
    /// afterwards.</param>
    private readonly record struct Mode(int Tolerance, bool Gradient, int Gap);

    /// <summary>Plain backdrop: at least 85 % of the opaque border is close to its main colour.</summary>
    private static bool IsFlat(RgbaImage img, (byte R, byte G, byte B) main, int tolerance)
    {
        int total = 0, close = 0;
        foreach (var (x, y) in Border(img.Width, img.Height))
        {
            var p = ((y * img.Width) + x) * 4;
            if (img.Pixels[p + 3] <= 8)
            {
                continue;
            }

            total++;
            close += Distance(img.Pixels, p, main) <= tolerance ? 1 : 0;
        }

        return total > 0 && close >= total * 0.85;
    }

    /// <summary>
    /// Almost nothing is left (under <see cref="MinKept"/>) although part of what went was not the backdrop's colour: the
    /// cut took the character. A picture that is only backdrop (an empty GIF frame) may go entirely.
    /// </summary>
    private static bool AteTheCharacter(bool[] removed, float[] toBackdrop, int tolerance)
    {
        var kept = 0;
        var notBackdrop = 0;
        for (var i = 0; i < removed.Length; i++)
        {
            if (!removed[i])
            {
                kept++;
            }
            else if (toBackdrop[i] > tolerance * 0.5)
            {
                notBackdrop++;
            }
        }

        return kept < removed.Length * MinKept && notBackdrop > removed.Length * 0.02;
    }

    /// <summary>What is backdrop, grown from the border (and from inside a rectangular margin, see <see cref="FramedBackdrop"/>).</summary>
    private static (bool[] Removed, List<(byte R, byte G, byte B)> Colours, float[] ToBackdrop, byte[] Nearest) Mask(
        byte[] px, int w, int h, IReadOnlyList<(byte R, byte G, byte B)> backdrop, Mode mode)
    {
        var removed = new bool[w * h];
        var colours = backdrop.ToList();
        var (toBackdrop, nearest) = Distances(px, colours);
        Grow(px, w, h, removed, toBackdrop, mode, [.. Border(w, h).Select(p => (p.Y * w) + p.X)]);

        // A picture inside a frame (a black border around a white backdrop, a screenshot with margins): once the outer
        // border is gone, what is left may be framed by a second, uniform backdrop. Only then (the cut runs along the edges
        // of a rectangle, never along the outline of a character) that second backdrop goes too.
        if (FramedBackdrop(px, w, h, removed) is { } inner)
        {
            colours.AddRange(inner.Colours);
            (toBackdrop, nearest) = Distances(px, colours);
            Grow(px, w, h, removed, toBackdrop, mode, inner.Seeds);
        }

        return (removed, colours, toBackdrop, nearest);
    }

    /// <summary>Distance of each pixel to the closest of <paramref name="colours"/>, and which one it is.</summary>
    private static (float[] Distance, byte[] Nearest) Distances(byte[] px, List<(byte R, byte G, byte B)> colours)
    {
        var n = px.Length / 4;
        var distance = new float[n];
        var nearest = new byte[n];
        for (var i = 0; i < n; i++)
        {
            var best = double.MaxValue;
            for (var c = 0; c < colours.Count; c++)
            {
                var d = Distance(px, i * 4, colours[c]);
                if (d < best)
                {
                    best = d;
                    nearest[i] = (byte)c;
                }
            }

            distance[i] = (float)best;
        }

        return (distance, nearest);
    }

    /// <summary>
    /// Marks as removed everything reachable from <paramref name="seeds"/> through background: pixels close to the backdrop,
    /// or (for plain backdrops) continuing a smooth gradient of it: close to the background pixel they are reached from and
    /// not too far from the backdrop either; an outline is never that. The growth only goes through pixels whose
    /// surroundings (<see cref="Mode.Gap"/> px around) all look like backdrop, so a gap of a few pixels in the outline does
    /// not let it into the character; then it takes the backdrop strip left along the outline, one pixel at a time.
    /// </summary>
    private static void Grow(byte[] px, int w, int h, bool[] removed, float[] toBackdrop, Mode mode, IReadOnlyList<int> seeds)
    {
        var tolerance = mode.Tolerance;
        var loose = tolerance * (mode.Gradient ? 2.5 : 1.5);

        bool Wide(int i)
        {
            var x = i % w;
            var y = i / w;
            for (var dy = -mode.Gap; dy <= mode.Gap; dy++)
            {
                var yy = y + dy;
                if (yy < 0 || yy >= h)
                {
                    continue;
                }

                for (var dx = -mode.Gap; dx <= mode.Gap; dx++)
                {
                    var xx = x + dx;
                    if (xx >= 0 && xx < w && px[(((yy * w) + xx) * 4) + 3] > 8 && toBackdrop[(yy * w) + xx] > loose)
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        bool IsBackground(int i, int from)
        {
            var p = i * 4;
            if (px[p + 3] <= 8 || toBackdrop[i] <= tolerance)
            {
                return true;
            }

            return mode.Gradient && from >= 0 && toBackdrop[i] <= tolerance * 2.5 && Distance(px, p, px, from * 4) <= tolerance * 0.35;
        }

        var queue = new Queue<int>();
        foreach (var i in seeds)
        {
            if (!removed[i] && IsBackground(i, -1) && Wide(i))
            {
                removed[i] = true;
                queue.Enqueue(i);
            }
        }

        var grown = new List<int>();
        while (queue.Count > 0)
        {
            var i = queue.Dequeue();
            grown.Add(i);
            var x = i % w;
            var y = i / w;
            Span<int> next = [x > 0 ? i - 1 : -1, x < w - 1 ? i + 1 : -1, y > 0 ? i - w : -1, y < h - 1 ? i + w : -1];
            foreach (var n in next)
            {
                if (n >= 0 && !removed[n] && IsBackground(n, i) && Wide(n))
                {
                    removed[n] = true;
                    queue.Enqueue(n);
                }
            }
        }

        // The strip along the outline that the width rule left: clearly backdrop pixels next to what was removed.
        var front = grown;
        for (var step = 0; step < mode.Gap && front.Count > 0; step++)
        {
            var added = new List<int>();
            foreach (var i in front)
            {
                var x = i % w;
                var y = i / w;
                for (var dy = -1; dy <= 1; dy++)
                {
                    for (var dx = -1; dx <= 1; dx++)
                    {
                        var xx = x + dx;
                        var yy = y + dy;
                        if (xx < 0 || yy < 0 || xx >= w || yy >= h)
                        {
                            continue;
                        }

                        var n = (yy * w) + xx;
                        if (!removed[n] && (px[(n * 4) + 3] <= 8 || toBackdrop[n] <= tolerance))
                        {
                            removed[n] = true;
                            added.Add(n);
                        }
                    }
                }
            }

            front = added;
        }
    }

    /// <summary>
    /// After the outer backdrop is gone: when it was only a margin (what is left spans at least 70 % of the picture) and what
    /// is left is a filled rectangle (at least 90 % of its edge pixels lie on the sides of its bounding box) whose edge is
    /// mostly one colour (60 %),
    /// that colour is a second backdrop; returns it with the edge pixels to grow it from. Null otherwise (a character's
    /// outline is not a rectangle, so it is never taken for a backdrop).
    /// </summary>
    private static (IReadOnlyList<(byte R, byte G, byte B)> Colours, IReadOnlyList<int> Seeds)? FramedBackdrop(byte[] px, int w, int h, bool[] removed)
    {
        int minX = w, minY = h, maxX = -1, maxY = -1;
        var kept = 0;
        for (var i = 0; i < removed.Length; i++)
        {
            if (!removed[i])
            {
                kept++;
                minX = Math.Min(minX, i % w);
                maxX = Math.Max(maxX, i % w);
                minY = Math.Min(minY, i / w);
                maxY = Math.Max(maxY, i / w);
            }
        }

        // The first backdrop must have been a margin around the picture: what is left spans at least 70 % of it.
        if (kept == 0 || kept == removed.Length || (maxX - minX + 1) * (maxY - minY + 1) < removed.Length * 0.7)
        {
            return null;
        }

        var edge = new List<int>();
        var onSides = 0;
        for (var i = 0; i < removed.Length; i++)
        {
            var x = i % w;
            var y = i / w;
            if (removed[i] || !((x > 0 && removed[i - 1]) || (x < w - 1 && removed[i + 1]) || (y > 0 && removed[i - w]) || (y < h - 1 && removed[i + w])))
            {
                continue;
            }

            edge.Add(i);
            if (x - minX <= 2 || maxX - x <= 2 || y - minY <= 2 || maxY - y <= 2)
            {
                onSides++;
            }
        }

        if (edge.Count == 0 || onSides < edge.Count * 0.9)
        {
            return null;
        }

        var counts = new Dictionary<int, (long R, long G, long B, int N)>();
        foreach (var i in edge)
        {
            var p = i * 4;
            var key = ((px[p] >> 3) << 10) | ((px[p + 1] >> 3) << 5) | (px[p + 2] >> 3);
            counts.TryGetValue(key, out var s);
            counts[key] = (s.R + px[p], s.G + px[p + 1], s.B + px[p + 2], s.N + 1);
        }

        var top = counts.Values.MaxBy(v => v.N);
        if (top.N < edge.Count * 0.6)
        {
            return null;
        }

        return ([((byte)(top.R / top.N), (byte)(top.G / top.N), (byte)(top.B / top.N))], edge);
    }

    private static bool NearRemoved(bool[] removed, int w, int h, int x, int y, int radius)
    {
        for (var dy = -radius; dy <= radius; dy++)
        {
            var yy = y + dy;
            if (yy < 0 || yy >= h)
            {
                continue;
            }

            for (var dx = -radius; dx <= radius; dx++)
            {
                var xx = x + dx;
                if (xx >= 0 && xx < w && removed[(yy * w) + xx])
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Largest distance to the backdrop among the kept pixels within <paramref name="radius"/>: the pure foreground nearby.</summary>
    private static double ClearestForeground(bool[] removed, float[] toBackdrop, int w, int h, int x, int y, int radius)
    {
        double best = 0;
        for (var dy = -radius; dy <= radius; dy++)
        {
            var yy = y + dy;
            if (yy < 0 || yy >= h)
            {
                continue;
            }

            for (var dx = -radius; dx <= radius; dx++)
            {
                var xx = x + dx;
                var j = (yy * w) + xx;
                if (xx >= 0 && xx < w && !removed[j])
                {
                    best = Math.Max(best, toBackdrop[j]);
                }
            }
        }

        return best;
    }

    private static double Sq(double v) => v * v;

    private static double Distance(byte[] px, int p, (byte R, byte G, byte B) c) =>
        Math.Sqrt(Sq(px[p] - c.R) + Sq(px[p + 1] - c.G) + Sq(px[p + 2] - c.B));

    private static double Distance(byte[] a, int p, byte[] b, int q) =>
        Math.Sqrt(Sq(a[p] - b[q]) + Sq(a[p + 1] - b[q + 1]) + Sq(a[p + 2] - b[q + 2]));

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
