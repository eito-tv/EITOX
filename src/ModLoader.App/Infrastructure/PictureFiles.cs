using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using ModLoader.Core;
using ModLoader.Sprays;

namespace ModLoader.App.Infrastructure;

/// <summary>The pictures the player brings to an editor («Sprays», «Linterna»): from a file or copied from another program.</summary>
public static class PictureFiles
{
    public const string Filter = "Imágenes y vídeos|*.png;*.jpg;*.jpeg;*.gif;*.bmp;*.webp;*.tif;*.tiff;*.mp4;*.webm";

    /// <summary>Most GIF frames loaded (a 10-second GIF at 50 FPS); a longer one is cut there and the user is told.</summary>
    public const int MaxGifFrames = 500;

    /// <summary>Longest side kept of a picture: nothing in the game needs more.</summary>
    public const int MaxEdge = 2048;

    /// <summary>Pixels all loaded GIF frames may hold together (~190 MB); frames of big GIFs are reduced to fit it.</summary>
    private const long PixelBudget = 48_000_000;

    private static readonly string[] Extensions = [".png", ".jpg", ".jpeg", ".gif", ".bmp", ".webp", ".tif", ".tiff", ".mp4", ".webm"];

    public static bool IsSupported(string path) => Extensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    /// <summary>A picture or a GIF (not a video), no bigger than what is needed.</summary>
    public static LoadedImage Decode(string path, int maxFrames = MaxGifFrames, int maxEdge = MaxEdge)
    {
        LoadedImage loaded;
        try
        {
            loaded = WicImageLoader.Load(path, maxFrames, sampleFps: null, PixelBudget);
        }
        catch (Exception ex) when (ex is NotSupportedException or FormatException or ArgumentException or InvalidOperationException or IOException or OverflowException)
        {
            throw new ModLoaderException(ErrorCode.InvalidFormat, $"No se pudo leer la imagen: {ex.Message}");
        }

        return loaded with { Frames = LimitSize(loaded.Frames, maxEdge) };
    }

    public static IReadOnlyList<RgbaImage> LimitSize(IReadOnlyList<RgbaImage> frames, int maxEdge = MaxEdge)
    {
        ArgumentNullException.ThrowIfNull(frames);
        var first = frames[0];
        var edge = Math.Max(first.Width, first.Height);
        if (edge <= maxEdge)
        {
            return frames;
        }

        var w = Math.Max(1, (int)Math.Round(first.Width * (double)maxEdge / edge));
        var h = Math.Max(1, (int)Math.Round(first.Height * (double)maxEdge / edge));
        return [.. frames.Select(f => ImageOps.Fit(f, w, h, FitMode.Stretch))];
    }

    /// <summary>
    /// The PNG copy keeps transparency (browsers and editors provide it); otherwise the plain bitmap. Pictures over
    /// <see cref="PixelBudget"/> pixels are refused before they are converted, like big GIFs from a file.
    /// </summary>
    public static RgbaImage? FromClipboard()
    {
        BitmapSource? source = null;
        if (Clipboard.GetData("PNG") is MemoryStream png)
        {
            source = BitmapDecoder.Create(png, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnDemand).Frames[0];
        }
        else if (Clipboard.ContainsImage())
        {
            source = Clipboard.GetImage();
        }

        if (source is null)
        {
            return null;
        }

        if ((long)source.PixelWidth * source.PixelHeight > PixelBudget)
        {
            throw new ModLoaderException(ErrorCode.Unsupported,
                $"La imagen pegada es demasiado grande ({source.PixelWidth} × {source.PixelHeight} px). El máximo es {PixelBudget / 1_000_000} megapíxeles: redúcela antes de pegarla.");
        }

        return WicImageLoader.ToRgba(source);
    }

    /// <summary>A PNG saved by EITOX.</summary>
    public static RgbaImage FromPng(byte[] png)
    {
        using var stream = new MemoryStream(png);
        try
        {
            return WicImageLoader.ToRgba(BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames[0]);
        }
        catch (Exception ex) when (ex is NotSupportedException or FormatException or ArgumentException or InvalidOperationException or IOException or OverflowException)
        {
            throw new ModLoaderException(ErrorCode.InvalidFormat, $"No se pudo leer la imagen: {ex.Message}");
        }
    }

    public static byte[] ToPng(RgbaImage image)
    {
        using var stream = new MemoryStream();
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(WicImageLoader.ToBitmap(image)));
        encoder.Save(stream);
        return stream.ToArray();
    }
}
