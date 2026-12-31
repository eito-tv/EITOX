using System.Globalization;
using ModLoader.Sprays;

namespace ModLoader.Backgrounds;

/// <summary>
/// The player's adjustments of a menu background. The frame is always the output's 16:9 shape: <see cref="Zoom"/> (1 = the
/// largest frame that fits, up to 4) narrows it and <see cref="PanX"/> / <see cref="PanY"/> (-1 to 1, 0 = centred) move it
/// within the picture. Light and colour go from -100 to 100 as in Sprays (<see cref="ImageEdits"/>); <see cref="Darken"/>
/// (0 to 100) darkens the left side, where the menu's options are, and <see cref="Blur"/> (0 to 100) softens the picture.
/// </summary>
public sealed record BackgroundEdits
{
    public static readonly BackgroundEdits None = new();

    public const double MaxZoom = 4;

    public double Zoom { get; init; } = 1;
    public double PanX { get; init; }
    public double PanY { get; init; }
    public int Brightness { get; init; }
    public int Contrast { get; init; }
    public int Saturation { get; init; }
    public int Darken { get; init; }
    public int Blur { get; init; }

    public bool IsNone => this == None;

    /// <summary>
    /// The part of a <paramref name="sourceWidth"/> x <paramref name="sourceHeight"/> picture that becomes the background, with
    /// the shape of the output (<paramref name="outputWidth"/> x <paramref name="outputHeight"/>), always inside the picture.
    /// </summary>
    public (int X, int Y, int Width, int Height) Frame(int sourceWidth, int sourceHeight, int outputWidth, int outputHeight)
    {
        var aspect = outputWidth / (double)outputHeight;
        double fullW, fullH;
        if (sourceWidth / (double)sourceHeight > aspect)
        {
            fullH = sourceHeight;
            fullW = sourceHeight * aspect;
        }
        else
        {
            fullW = sourceWidth;
            fullH = sourceWidth / aspect;
        }

        var zoom = Math.Clamp(Zoom, 1, MaxZoom);
        var w = Math.Max(2, (int)Math.Round(fullW / zoom));
        var h = Math.Max(2, (int)Math.Round(fullH / zoom));
        w = Math.Min(w, sourceWidth);
        h = Math.Min(h, sourceHeight);
        var x = (int)Math.Round(((sourceWidth - w) / 2.0) * (1 + Math.Clamp(PanX, -1, 1)));
        var y = (int)Math.Round(((sourceHeight - h) / 2.0) * (1 + Math.Clamp(PanY, -1, 1)));
        return (Math.Clamp(x, 0, sourceWidth - w), Math.Clamp(y, 0, sourceHeight - h), w, h);
    }

    /// <summary>
    /// RAD Video Tools filters for a video, which cannot be processed frame by frame without another program: brightness and
    /// saturation (multipliers that match the picture's sliders at mid grey) and, for positive values, contrast. Darken and
    /// blur have no RAD equivalent and are not offered for videos.
    /// </summary>
    public IReadOnlyList<string> VideoFilters()
    {
        var args = new List<string>();
        if (Brightness != 0)
        {
            // ImageEdits adds up to ±60 levels; at mid grey that is the same as multiplying by (128 ± 60) / 128.
            var m = (128 + (Brightness * 0.6)) / 128;
            args.Add(string.Create(CultureInfo.InvariantCulture, $"/Brightness{m:0.###}"));
        }

        if (Saturation != 0)
        {
            args.Add(string.Create(CultureInfo.InvariantCulture, $"/Saturation{1 + (Saturation / 100.0):0.###}"));
        }

        if (Contrast > 0)
        {
            // RAD's contrast boost goes from 0 to 0.5 (0.1 = strong); the slider's 100 maps to 0.25 («very strong»).
            args.Add(string.Create(CultureInfo.InvariantCulture, $"/Contrast{Contrast / 400.0:0.###}"));
        }

        return args;
    }
}

/// <summary>Draws a picture as a menu background with <see cref="BackgroundEdits"/>, at the output size.</summary>
public static class BackgroundRenderer
{
    /// <param name="mark">The logo of the corner; null without it.</param>
    public static RgbaImage Render(RgbaImage source, BackgroundEdits edits, int width, int height, RgbaImage? mark = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(edits);
        var (fx, fy, fw, fh) = edits.Frame(source.Width, source.Height, width, height);
        var scaleX = width / (double)fw;
        var scaleY = height / (double)fh;
        var img = ImageOps.Place(source, width, height, scaleX, scaleY, -fx * scaleX, -fy * scaleY);
        Opaque(img);

        if (edits.Brightness != 0 || edits.Contrast != 0 || edits.Saturation != 0)
        {
            img = new ImageEdits { Brightness = edits.Brightness, Contrast = edits.Contrast, Saturation = edits.Saturation }.Apply(img);
        }

        if (edits.Blur > 0)
        {
            // Up to 1/120 of the width (16 px at 1920), so the preview and the final file look alike.
            var radius = (int)Math.Round(edits.Blur / 100.0 * width / 120.0);
            if (radius > 0)
            {
                img = BoxBlur(img, radius);
            }
        }

        if (edits.Darken > 0)
        {
            DarkenLeft(img, edits.Darken / 100.0);
        }

        return mark is null ? img : Watermark.Put(img, mark);
    }

    /// <summary>
    /// Darker towards the left, where the menu's options are: the whole picture a little (up to 20 %) and the left 60 % up
    /// to 80 % more at the edge.
    /// </summary>
    internal static void DarkenLeft(RgbaImage img, double strength)
    {
        var p = img.Pixels;
        var reach = img.Width * 0.6;
        for (var x = 0; x < img.Width; x++)
        {
            var side = Math.Max(0, 1 - (x / reach));
            var keep = 1 - (strength * (0.2 + (0.6 * side * side)));
            for (var y = 0; y < img.Height; y++)
            {
                var i = ((y * img.Width) + x) * 4;
                p[i] = ImageOps.ClampByte(p[i] * keep);
                p[i + 1] = ImageOps.ClampByte(p[i + 1] * keep);
                p[i + 2] = ImageOps.ClampByte(p[i + 2] * keep);
            }
        }
    }

    /// <summary>Three box passes each way: close to a Gaussian blur, fast at 1920 px.</summary>
    internal static RgbaImage BoxBlur(RgbaImage src, int radius)
    {
        var a = (byte[])src.Pixels.Clone();
        var b = new byte[a.Length];
        for (var pass = 0; pass < 3; pass++)
        {
            BoxPass(a, b, src.Width, src.Height, radius, horizontal: true);
            BoxPass(b, a, src.Width, src.Height, radius, horizontal: false);
        }

        return new RgbaImage(src.Width, src.Height, a);
    }

    private static void BoxPass(byte[] src, byte[] dst, int w, int h, int r, bool horizontal)
    {
        var lines = horizontal ? h : w;
        var length = horizontal ? w : h;
        var window = (2 * r) + 1;
        for (var line = 0; line < lines; line++)
        {
            int Index(int k) => horizontal ? ((line * w) + Math.Clamp(k, 0, length - 1)) * 4 : ((Math.Clamp(k, 0, length - 1) * w) + line) * 4;
            for (var c = 0; c < 4; c++)
            {
                var sum = 0;
                for (var k = -r; k <= r; k++)
                {
                    sum += src[Index(k) + c];
                }

                for (var k = 0; k < length; k++)
                {
                    dst[Index(k) + c] = (byte)((sum + (window / 2)) / window);
                    sum += src[Index(k + r + 1) + c] - src[Index(k - r) + c];
                }
            }
        }
    }

    /// <summary>A background has no transparency: the area-averaged edges are made fully opaque.</summary>
    private static void Opaque(RgbaImage img)
    {
        var p = img.Pixels;
        for (var i = 3; i < p.Length; i += 4)
        {
            p[i] = 255;
        }
    }

    /// <summary>A 24-bit BMP (RAD Video Tools reads BMPs); rows bottom-up, padded to 4 bytes.</summary>
    public static void WriteBmp(RgbaImage img, string path)
    {
        ArgumentNullException.ThrowIfNull(img);
        var row = ((img.Width * 3) + 3) & ~3;
        var size = 54 + (row * img.Height);
        using var fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20);
        using var w = new BinaryWriter(fs);
        w.Write((byte)'B');
        w.Write((byte)'M');
        w.Write(size);
        w.Write(0);
        w.Write(54);
        w.Write(40);
        w.Write(img.Width);
        w.Write(img.Height);
        w.Write((short)1);
        w.Write((short)24);
        w.Write(0);
        w.Write(row * img.Height);
        w.Write(2835);
        w.Write(2835);
        w.Write(0);
        w.Write(0);
        var line = new byte[row];
        var p = img.Pixels;
        for (var y = img.Height - 1; y >= 0; y--)
        {
            for (var x = 0; x < img.Width; x++)
            {
                var i = ((y * img.Width) + x) * 4;
                line[x * 3] = p[i + 2];
                line[(x * 3) + 1] = p[i + 1];
                line[(x * 3) + 2] = p[i];
            }

            w.Write(line);
        }
    }
}
