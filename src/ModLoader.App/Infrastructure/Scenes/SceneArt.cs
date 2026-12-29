using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ModLoader.App.Infrastructure.Scenes;

/// <summary>What a light of a layer is (the art marks them with the alpha value, see scripts/arte/escenarios.py).</summary>
public enum SceneLight
{
    Bulb = 254,
    Window = 253,
    Neon = 252,
}

/// <summary>One lamp, window or letter that can go off: the pixels it takes and what they look like without light.</summary>
public sealed record SceneLamp(int X, int Y, int[] Pixels, uint[] Off);

/// <summary>A full-size layer of a scene. Only its opaque runs are kept, so putting it down is a handful of copies.</summary>
public sealed class SceneLayer
{
    private const uint Dark = 0xFF141226;
    private readonly Dictionary<SceneLight, IReadOnlyList<SceneLamp>> _lamps = [];
    private readonly bool[] _panes = new bool[PixelCanvas.Width * PixelCanvas.Height];

    public SceneLayer(uint[] pixels)
    {
        ArgumentNullException.ThrowIfNull(pixels);
        Pixels = pixels;
        foreach (var light in Enum.GetValues<SceneLight>())
        {
            _lamps[light] = FindLamps(pixels, (uint)light);
        }

        foreach (var pane in _lamps[SceneLight.Window].SelectMany(w => w.Pixels))
        {
            _panes[pane] = true;
        }

        for (var i = 0; i < pixels.Length; i++)
        {
            pixels[i] = pixels[i] >> 24 > 127 ? pixels[i] | 0xFF000000 : 0;
        }

        var runs = new List<(int, int)>();
        for (var y = 0; y < PixelCanvas.Height; y++)
        {
            var row = y * PixelCanvas.Width;
            for (var x = 0; x < PixelCanvas.Width; x++)
            {
                var start = x;
                while (x < PixelCanvas.Width && pixels[row + x] != 0)
                {
                    x++;
                }

                if (x > start)
                {
                    runs.Add((row + start, x - start));
                }
            }
        }

        Runs = [.. runs];
    }

    public uint[] Pixels { get; }
    public (int Start, int Length)[] Runs { get; }

    public IReadOnlyList<SceneLamp> Lamps(SceneLight light) => _lamps[light];

    /// <summary>Whether that pixel is the glass of a window with light: what moves inside is seen there.</summary>
    public bool IsPane(int x, int y) => _panes[(y * PixelCanvas.Width) + x];

    /// <summary>Groups the marked pixels that are at most two apart: the panes of a window or the bulbs of a letter are one light.</summary>
    private static List<SceneLamp> FindLamps(uint[] pixels, uint mark)
    {
        var seen = new bool[pixels.Length];
        var lamps = new List<SceneLamp>();
        var next = new Queue<int>();
        for (var i = 0; i < pixels.Length; i++)
        {
            if (seen[i] || pixels[i] >> 24 != mark)
            {
                continue;
            }

            var found = new List<int>();
            seen[i] = true;
            next.Enqueue(i);
            while (next.TryDequeue(out var p))
            {
                found.Add(p);
                int px = p % PixelCanvas.Width, py = p / PixelCanvas.Width;
                for (var y = Math.Max(0, py - 2); y <= Math.Min(PixelCanvas.Height - 1, py + 2); y++)
                {
                    for (var x = Math.Max(0, px - 2); x <= Math.Min(PixelCanvas.Width - 1, px + 2); x++)
                    {
                        var q = (y * PixelCanvas.Width) + x;
                        if (!seen[q] && pixels[q] >> 24 == mark)
                        {
                            seen[q] = true;
                            next.Enqueue(q);
                        }
                    }
                }
            }

            lamps.Add(new SceneLamp((int)found.Average(p => p % PixelCanvas.Width), (int)found.Average(p => p / PixelCanvas.Width),
                [.. found], [.. found.Select(p => PixelCanvas.Mix(pixels[p], Dark, 176))]));
        }

        return lamps;
    }
}

/// <summary>A small picture with frames, left to right.</summary>
public sealed record SceneSprite(uint[] Pixels, int Stride, int Width, int Height, int Frames)
{
    /// <summary>As <see cref="SceneLayer.IsPane"/>, for the windows of something that moves.</summary>
    public bool IsPane(int frame, int x, int y) => x >= 0 && x < Width && y >= 0 && y < Height
        && Pixels[(y * Stride) + (frame * Width) + x] >> 24 == (uint)SceneLight.Window;
}

/// <summary>Reads the pictures of the scenes from the program. Safe off the interface thread.</summary>
public static class SceneArt
{
    public static SceneLayer Layer(string scene, string name)
    {
        var (pixels, w, h) = Read($"Escenas/{scene}/{name}");
        return w == PixelCanvas.Width && h == PixelCanvas.Height ? new SceneLayer(pixels)
            : throw new InvalidOperationException($"Escenas/{scene}/{name}.png tiene que medir {PixelCanvas.Width}x{PixelCanvas.Height}.");
    }

    public static SceneSprite Sprite(string name, int frames)
    {
        var (pixels, w, h) = Read(name);
        return new SceneSprite(pixels, w, w / frames, h, frames);
    }

    private static (uint[] Pixels, int Width, int Height) Read(string path)
    {
        using var stream = Application.GetResourceStream(new Uri($"pack://application:,,,/EITOX;component/Assets/{path}.png")).Stream;
        var frame = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames[0];
        var source = new FormatConvertedBitmap(frame, PixelFormats.Bgra32, null, 0);
        var pixels = new uint[source.PixelWidth * source.PixelHeight];
        source.CopyPixels(pixels, source.PixelWidth * 4, 0);
        return (pixels, source.PixelWidth, source.PixelHeight);
    }
}
