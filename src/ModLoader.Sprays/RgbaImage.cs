namespace ModLoader.Sprays;

/// <summary>Straight (non-premultiplied) 8-bit RGBA pixels, row-major, top-down.</summary>
public sealed class RgbaImage
{
    public RgbaImage(int width, int height, byte[]? pixels = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        Width = width;
        Height = height;
        Pixels = pixels ?? new byte[width * height * 4];
        if (Pixels.Length != width * height * 4)
        {
            throw new ArgumentException("El búfer no coincide con las dimensiones.", nameof(pixels));
        }
    }

    public int Width { get; }
    public int Height { get; }
    public byte[] Pixels { get; }

    public static RgbaImage Solid(int w, int h, byte r, byte g, byte b, byte a = 255)
    {
        var img = new RgbaImage(w, h);
        for (var i = 0; i < img.Pixels.Length; i += 4)
        {
            img.Pixels[i] = r;
            img.Pixels[i + 1] = g;
            img.Pixels[i + 2] = b;
            img.Pixels[i + 3] = a;
        }

        return img;
    }

    public (byte R, byte G, byte B, byte A) Get(int x, int y)
    {
        var i = ((y * Width) + x) * 4;
        return (Pixels[i], Pixels[i + 1], Pixels[i + 2], Pixels[i + 3]);
    }

    public void Set(int x, int y, byte r, byte g, byte b, byte a)
    {
        var i = ((y * Width) + x) * 4;
        Pixels[i] = r;
        Pixels[i + 1] = g;
        Pixels[i + 2] = b;
        Pixels[i + 3] = a;
    }

    public bool HasTransparency()
    {
        for (var i = 3; i < Pixels.Length; i += 4)
        {
            if (Pixels[i] < 255)
            {
                return true;
            }
        }

        return false;
    }
}

public enum FitMode
{
    /// <summary>Whole image visible, transparent bars where the aspect ratio differs.</summary>
    Contain,

    /// <summary>Fill the canvas, cropping the overflow.</summary>
    Cover,

    /// <summary>Distort to the canvas size.</summary>
    Stretch,
}

public static class ImageOps
{
    public static bool IsPowerOfTwo(int n) => n > 0 && (n & (n - 1)) == 0;

    /// <summary>Area-averaging resample onto a target canvas using the given fit mode (alpha-weighted colour).</summary>
    public static RgbaImage Fit(RgbaImage src, int width, int height, FitMode mode)
    {
        ArgumentNullException.ThrowIfNull(src);
        double sx = (double)width / src.Width, sy = (double)height / src.Height;
        double scaleX, scaleY;
        switch (mode)
        {
            case FitMode.Contain:
                scaleX = scaleY = Math.Min(sx, sy);
                break;
            case FitMode.Cover:
                scaleX = scaleY = Math.Max(sx, sy);
                break;
            default:
                scaleX = sx;
                scaleY = sy;
                break;
        }

        var offX = (width - (src.Width * scaleX)) / 2;
        var offY = (height - (src.Height * scaleY)) / 2;
        return Place(src, width, height, scaleX, scaleY, offX, offY);
    }

    /// <summary>
    /// Draws <paramref name="src"/> on a transparent canvas scaled by (<paramref name="scaleX"/>, <paramref name="scaleY"/>) with its
    /// top-left corner at (<paramref name="offX"/>, <paramref name="offY"/>) canvas pixels; whatever falls outside is cut.
    /// </summary>
    public static RgbaImage Place(RgbaImage src, int width, int height, double scaleX, double scaleY, double offX, double offY)
    {
        ArgumentNullException.ThrowIfNull(src);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(scaleX);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(scaleY);
        var dst = new RgbaImage(width, height);

        for (var y = 0; y < height; y++)
        {
            // Source span covered by this destination pixel.
            var y0 = (y - offY) / scaleY;
            var y1 = (y + 1 - offY) / scaleY;
            for (var x = 0; x < width; x++)
            {
                var x0 = (x - offX) / scaleX;
                var x1 = (x + 1 - offX) / scaleX;
                if (x1 <= 0 || y1 <= 0 || x0 >= src.Width || y0 >= src.Height)
                {
                    continue;
                }

                double r = 0, g = 0, b = 0, a = 0, area = 0;
                for (var syi = (int)Math.Floor(Math.Max(0, y0)); syi < Math.Min(src.Height, Math.Ceiling(y1)); syi++)
                {
                    var wy = Math.Min(syi + 1, y1) - Math.Max(syi, y0);
                    for (var sxi = (int)Math.Floor(Math.Max(0, x0)); sxi < Math.Min(src.Width, Math.Ceiling(x1)); sxi++)
                    {
                        var w = (Math.Min(sxi + 1, x1) - Math.Max(sxi, x0)) * wy;
                        if (w <= 0)
                        {
                            continue;
                        }

                        var (pr, pg, pb, pa) = src.Get(sxi, syi);
                        var wa = w * pa;
                        r += pr * wa;
                        g += pg * wa;
                        b += pb * wa;
                        a += wa;
                        area += w;
                    }
                }

                // Coverage of the destination pixel by the source image (edges of Contain become partially transparent).
                var coverage = area / ((x1 - x0) * (y1 - y0));
                if (a > 0)
                {
                    dst.Set(x, y, ClampByte(r / a), ClampByte(g / a), ClampByte(b / a), ClampByte(a / area * coverage));
                }
            }
        }

        return dst;
    }

    /// <summary>2×2 box filter (alpha-weighted) used to build mipmaps.</summary>
    public static RgbaImage HalfSize(RgbaImage src)
    {
        ArgumentNullException.ThrowIfNull(src);
        var w = Math.Max(1, src.Width / 2);
        var h = Math.Max(1, src.Height / 2);
        var dst = new RgbaImage(w, h);
        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w; x++)
            {
                double r = 0, g = 0, b = 0, a = 0;
                var n = 0;
                for (var dy = 0; dy < 2; dy++)
                {
                    for (var dx = 0; dx < 2; dx++)
                    {
                        var px = Math.Min(src.Width - 1, (x * 2) + dx);
                        var py = Math.Min(src.Height - 1, (y * 2) + dy);
                        var (pr, pg, pb, pa) = src.Get(px, py);
                        r += pr * pa;
                        g += pg * pa;
                        b += pb * pa;
                        a += pa;
                        n++;
                    }
                }

                dst.Set(x, y, a > 0 ? ClampByte(r / a) : (byte)0, a > 0 ? ClampByte(g / a) : (byte)0, a > 0 ? ClampByte(b / a) : (byte)0, ClampByte(a / n));
            }
        }

        return dst;
    }

    /// <summary>Smallest rectangle holding every visible pixel (alpha above 8); null when nothing is visible.</summary>
    public static (int X, int Y, int Width, int Height)? VisibleBounds(RgbaImage src)
    {
        ArgumentNullException.ThrowIfNull(src);
        int minX = src.Width, minY = src.Height, maxX = -1, maxY = -1;
        for (var y = 0; y < src.Height; y++)
        {
            for (var x = 0; x < src.Width; x++)
            {
                if (src.Pixels[(((y * src.Width) + x) * 4) + 3] > 8)
                {
                    minX = Math.Min(minX, x);
                    maxX = Math.Max(maxX, x);
                    minY = Math.Min(minY, y);
                    maxY = Math.Max(maxY, y);
                }
            }
        }

        return maxX < 0 ? null : (minX, minY, maxX - minX + 1, maxY - minY + 1);
    }

    /// <summary>Union of what any of <paramref name="frames"/> shows (they share one size); null when nothing is visible.</summary>
    public static (int X, int Y, int Width, int Height)? VisibleBounds(IEnumerable<RgbaImage> frames)
    {
        ArgumentNullException.ThrowIfNull(frames);
        int minX = int.MaxValue, minY = int.MaxValue, maxX = -1, maxY = -1;
        foreach (var f in frames)
        {
            if (VisibleBounds(f) is { } b)
            {
                minX = Math.Min(minX, b.X);
                minY = Math.Min(minY, b.Y);
                maxX = Math.Max(maxX, b.X + b.Width);
                maxY = Math.Max(maxY, b.Y + b.Height);
            }
        }

        return maxX < 0 ? null : (minX, minY, maxX - minX, maxY - minY);
    }

    /// <summary>
    /// Crops the fully transparent margins. Every frame is cut by the same rectangle (the union of what any frame shows),
    /// so an animation stays aligned. Frames with nothing visible are returned unchanged.
    /// </summary>
    public static IReadOnlyList<RgbaImage> TrimTransparent(IReadOnlyList<RgbaImage> frames)
    {
        ArgumentNullException.ThrowIfNull(frames);
        return VisibleBounds(frames) is { } b ? [.. frames.Select(f => Crop(f, b.X, b.Y, b.Width, b.Height))] : frames;
    }

    /// <summary>
    /// Copy whose fully transparent pixels take the colour of the nearest visible ones (grown outwards a few pixels at a
    /// time, the rest filled with the average visible colour). What shows does not change; it stops black from bleeding
    /// into the edges when the texture is filtered or block-compressed. Returns <paramref name="src"/> when nothing is transparent.
    /// </summary>
    public static RgbaImage BleedTransparent(RgbaImage src, int passes = 8)
    {
        ArgumentNullException.ThrowIfNull(src);
        var w = src.Width;
        var h = src.Height;
        var px = src.Pixels;
        var known = new bool[w * h];
        long sr = 0, sg = 0, sb = 0, visible = 0;
        var any = false;
        for (var i = 0; i < known.Length; i++)
        {
            known[i] = px[(i * 4) + 3] > 0;
            if (known[i])
            {
                sr += px[i * 4];
                sg += px[(i * 4) + 1];
                sb += px[(i * 4) + 2];
                visible++;
            }
            else
            {
                any = true;
            }
        }

        if (!any || visible == 0)
        {
            return src;
        }

        var dst = new RgbaImage(w, h, (byte[])px.Clone());
        var o = dst.Pixels;
        var next = (bool[])known.Clone();
        for (var pass = 0; pass < passes; pass++)
        {
            var grew = false;
            for (var y = 0; y < h; y++)
            {
                for (var x = 0; x < w; x++)
                {
                    var i = (y * w) + x;
                    if (known[i])
                    {
                        continue;
                    }

                    int r = 0, g = 0, b = 0, n = 0;
                    for (var dy = -1; dy <= 1; dy++)
                    {
                        var yy = y + dy;
                        if (yy < 0 || yy >= h)
                        {
                            continue;
                        }

                        for (var dx = -1; dx <= 1; dx++)
                        {
                            var xx = x + dx;
                            var j = (yy * w) + xx;
                            if (xx < 0 || xx >= w || !known[j])
                            {
                                continue;
                            }

                            r += o[j * 4];
                            g += o[(j * 4) + 1];
                            b += o[(j * 4) + 2];
                            n++;
                        }
                    }

                    if (n > 0)
                    {
                        o[i * 4] = (byte)(r / n);
                        o[(i * 4) + 1] = (byte)(g / n);
                        o[(i * 4) + 2] = (byte)(b / n);
                        next[i] = true;
                        grew = true;
                    }
                }
            }

            Array.Copy(next, known, known.Length);
            if (!grew)
            {
                break;
            }
        }

        byte mr = (byte)(sr / visible), mg = (byte)(sg / visible), mb = (byte)(sb / visible);
        for (var i = 0; i < known.Length; i++)
        {
            if (!known[i])
            {
                o[i * 4] = mr;
                o[(i * 4) + 1] = mg;
                o[(i * 4) + 2] = mb;
            }
        }

        return dst;
    }

    /// <summary>
    /// «Ajustar»: where to draw a <paramref name="width"/> × <paramref name="height"/> picture on a square canvas of side
    /// <paramref name="canvas"/> so that <paramref name="content"/> (what it shows; the whole picture when null) is centred at
    /// the largest size that fits, without cutting or stretching it. Transparent margins around the content may reach past
    /// the canvas, where they show nothing. Returns the picture's rectangle in canvas units.
    /// </summary>
    public static (double X, double Y, double Width, double Height) FitContent(int width, int height, (int X, int Y, int Width, int Height)? content, double canvas)
    {
        var c = content ?? (0, 0, width, height);
        var s = Math.Min(canvas / c.Width, canvas / c.Height);
        var x = ((canvas - (c.Width * s)) / 2) - (c.X * s);
        var y = ((canvas - (c.Height * s)) / 2) - (c.Y * s);
        return (x, y, width * s, height * s);
    }

    /// <summary>
    /// <paramref name="image"/> over a flat, fully opaque colour (no gradient, no effect). The result is opaque; soft edges
    /// (hair, antialiasing) blend into the colour. The source is not changed, so switching colours never degrades it.
    /// </summary>
    public static RgbaImage OnBackground(RgbaImage image, byte r, byte g, byte b)
    {
        ArgumentNullException.ThrowIfNull(image);
        return Over(RgbaImage.Solid(image.Width, image.Height, r, g, b), image);
    }

    /// <summary><paramref name="top"/> blended over <paramref name="bottom"/> (same size, straight alpha).</summary>
    public static RgbaImage Over(RgbaImage bottom, RgbaImage top)
    {
        ArgumentNullException.ThrowIfNull(bottom);
        ArgumentNullException.ThrowIfNull(top);
        if (bottom.Width != top.Width || bottom.Height != top.Height)
        {
            throw new ArgumentException("Las dos capas deben medir lo mismo.", nameof(top));
        }

        var dst = new RgbaImage(bottom.Width, bottom.Height, (byte[])bottom.Pixels.Clone());
        var d = dst.Pixels;
        var s = top.Pixels;
        for (var i = 0; i < d.Length; i += 4)
        {
            var sa = s[i + 3] / 255.0;
            if (sa <= 0)
            {
                continue;
            }

            var da = d[i + 3] / 255.0;
            var oa = sa + (da * (1 - sa));
            for (var c = 0; c < 3; c++)
            {
                d[i + c] = ClampByte(((s[i + c] * sa) + (d[i + c] * da * (1 - sa))) / oa);
            }

            d[i + 3] = ClampByte(oa * 255);
        }

        return dst;
    }

    /// <summary>Quarter turns clockwise (0–3).</summary>
    public static RgbaImage Rotate(RgbaImage src, int quarterTurns)
    {
        ArgumentNullException.ThrowIfNull(src);
        var turns = ((quarterTurns % 4) + 4) % 4;
        if (turns == 0)
        {
            return src;
        }

        var w = src.Width;
        var h = src.Height;
        var dst = turns == 2 ? new RgbaImage(w, h) : new RgbaImage(h, w);
        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w; x++)
            {
                var (dx, dy) = turns switch
                {
                    1 => (h - 1 - y, x),
                    2 => (w - 1 - x, h - 1 - y),
                    _ => (y, w - 1 - x),
                };
                Buffer.BlockCopy(src.Pixels, ((y * w) + x) * 4, dst.Pixels, ((dy * dst.Width) + dx) * 4, 4);
            }
        }

        return dst;
    }

    /// <summary>Mirror image, left to right (<paramref name="horizontal"/>) or top to bottom.</summary>
    public static RgbaImage Flip(RgbaImage src, bool horizontal)
    {
        ArgumentNullException.ThrowIfNull(src);
        var w = src.Width;
        var h = src.Height;
        var dst = new RgbaImage(w, h);
        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w; x++)
            {
                var (sx, sy) = horizontal ? (w - 1 - x, y) : (x, h - 1 - y);
                Buffer.BlockCopy(src.Pixels, ((sy * w) + sx) * 4, dst.Pixels, ((y * w) + x) * 4, 4);
            }
        }

        return dst;
    }

    public static RgbaImage Crop(RgbaImage src, int x, int y, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(src);
        if (x < 0 || y < 0 || width < 1 || height < 1 || x + width > src.Width || y + height > src.Height)
        {
            throw new ArgumentOutOfRangeException(nameof(width), "El recorte se sale de la imagen.");
        }

        var dst = new RgbaImage(width, height);
        for (var row = 0; row < height; row++)
        {
            Buffer.BlockCopy(src.Pixels, (((y + row) * src.Width) + x) * 4, dst.Pixels, row * width * 4, width * 4);
        }

        return dst;
    }

    public static byte ClampByte(double v) => (byte)Math.Clamp((int)Math.Round(v), 0, 255);

    /// <summary>
    /// Re-times an animation for a fixed playback rate: for every tick of <paramref name="fps"/> (0, 1/fps, 2/fps… seconds),
    /// the index of the frame on screen at that moment, given each frame's delay in milliseconds. A long frame repeats;
    /// frames shorter than a tick may be skipped. At most <paramref name="maxFrames"/> ticks.
    /// </summary>
    public static IReadOnlyList<int> SampleAtRate(IReadOnlyList<int> delaysMs, int fps, int maxFrames)
    {
        ArgumentNullException.ThrowIfNull(delaysMs);
        if (delaysMs.Count == 0 || fps < 1 || maxFrames < 1)
        {
            return [];
        }

        var total = delaysMs.Sum(d => (long)Math.Max(1, d));
        var ticks = (int)Math.Clamp((long)Math.Ceiling(total * fps / 1000.0), 1, maxFrames);
        var result = new List<int>(ticks);
        var frame = 0;
        long frameEnd = Math.Max(1, delaysMs[0]);
        for (var t = 0; t < ticks; t++)
        {
            var at = t * 1000L / fps;
            while (at >= frameEnd && frame < delaysMs.Count - 1)
            {
                frame++;
                frameEnd += Math.Max(1, delaysMs[frame]);
            }

            result.Add(frame);
        }

        return result;
    }
}
