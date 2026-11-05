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

    /// <summary>
    /// Crops the fully transparent margins. Every frame is cut by the same rectangle (the union of what any frame shows),
    /// so an animation stays aligned. Frames with nothing visible are returned unchanged.
    /// </summary>
    public static IReadOnlyList<RgbaImage> TrimTransparent(IReadOnlyList<RgbaImage> frames)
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

        return maxX < 0 ? frames : [.. frames.Select(f => Crop(f, minX, minY, maxX - minX, maxY - minY))];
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
