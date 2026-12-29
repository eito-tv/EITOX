using System.Windows;
using ModLoader.Config.Autoexec;

namespace ModLoader.App.Infrastructure.Scenes;

/// <summary>Who shows a contour: how it stands on the stage and how fast it moves (art: scripts/arte/contornos.py).</summary>
internal sealed class GlowFigure
{
    /// <summary>Air the art leaves around the figure: the light fades inside it.</summary>
    public const int Air = 5;

    private static readonly Dictionary<string, (int Frames, double PerSecond)> Moves = new()
    {
        ["survivor"] = (4, 4), ["hurt"] = (8, 6), ["ability"] = (4, 10), ["survivor_vomit"] = (4, 7),
        ["health_high"] = (4, 4), ["health_med"] = (4, 4), ["health_low"] = (8, 10), ["health_crit"] = (4, 7),
        ["ghost"] = (12, 7), ["infected"] = (12, 7), ["infected_vomit"] = (4, 7), ["witch_idle"] = (12, 7), ["witch_angry"] = (4, 8),
        ["item"] = (11, 7.5), ["item_far"] = (11, 7.5), ["thirdstrike"] = (11, 7.5), ["corredor"] = (8, 14),
    };

    private static readonly Dictionary<string, GlowFigure> Known = [];

    /// <summary>For each pixel of the strip: 0 nothing, 1-4 steps away from the figure, 255 the figure.</summary>
    private readonly byte[] _steps;

    private GlowFigure(string id)
    {
        (var frames, PerSecond) = Moves[id];
        Art = SceneArt.Sprite($"Contornos/{id}", frames);
        _steps = Steps(Art);
        Health = id switch { "health_high" => 0.9, "health_med" => 0.5, "health_low" => 0.25, "health_crit" => 0.08, _ => null };
        SeeThrough = id == "ghost";
    }

    public SceneSprite Art { get; }
    public double PerSecond { get; }

    /// <summary>How full its health bar is; null without a bar.</summary>
    public double? Health { get; }

    public bool SeeThrough { get; }

    public static GlowFigure Get(string id) => Known.TryGetValue(id, out var known) ? known : Known[id] = new GlowFigure(id);

    /// <param name="centre">Column of its middle.</param>
    /// <param name="feet">Row it stands on.</param>
    /// <param name="light">Colour of the contour, 0xRRGGBB.</param>
    /// <param name="strength">0 off, 1 full.</param>
    /// <param name="hollow">Only the contour, without the figure.</param>
    public void Paint(PixelCanvas art, int centre, int feet, double t, int light, double strength, bool hollow = false)
    {
        var frame = PixelArt.Wrap((int)(t * PerSecond), Art.Frames);
        int left = centre - (Art.Width / 2), top = feet - Art.Height + Air;
        for (var y = 0; y < Art.Height; y++)
        {
            var row = top + y;
            if ((uint)row >= PixelCanvas.Height)
            {
                continue;
            }

            for (var x = 0; x < Art.Width; x++)
            {
                var column = left + x;
                var from = (y * Art.Stride) + (frame * Art.Width) + x;
                if ((uint)column >= PixelCanvas.Width || _steps[from] == 0 || (hollow && _steps[from] == 255))
                {
                    continue;
                }

                ref var pixel = ref art.Pixels[(row * PixelCanvas.Width) + column];
                pixel = _steps[from] == 255
                    ? PixelCanvas.Mix(pixel, Art.Pixels[from], SeeThrough ? 120 : 256)
                    : PixelCanvas.Shine(pixel, (uint)light, strength * _steps[from] switch { 1 => 1, 2 => 0.8, 3 => 0.42, _ => 0.18 });
            }
        }
    }

    private static byte[] Steps(SceneSprite art)
    {
        var steps = new byte[art.Pixels.Length];
        for (var i = 0; i < steps.Length; i++)
        {
            steps[i] = art.Pixels[i] >> 24 > 127 ? (byte)255 : (byte)0;
        }

        for (byte step = 1; step <= 4; step++)
        {
            var before = step == 1 ? (byte)255 : (byte)(step - 1);
            for (var y = 0; y < art.Height; y++)
            {
                for (var x = 0; x < art.Stride; x++)
                {
                    // Inside its own frame: the light of one does not reach the next.
                    int i = (y * art.Stride) + x, column = x % art.Width;
                    if (steps[i] == 0 && ((column > 0 && steps[i - 1] == before) || (column < art.Width - 1 && steps[i + 1] == before)
                        || (y > 0 && steps[i - art.Stride] == before) || (y < art.Height - 1 && steps[i + art.Stride] == before)))
                    {
                        steps[i] = step;
                    }
                }
            }
        }

        return steps;
    }
}

/// <summary>One figure on the stage and the light it has at each moment.</summary>
public sealed record GlowActor(string Id, Func<double, (int Color, double Strength)> Light);

/// <summary>The figures of a group in a row, at night, each one with its contour.</summary>
public sealed class GlowCast : ISceneGuest
{
    private const int Feet = 224;
    private IReadOnlyList<GlowActor> _actors = [];
    private int _chosen;

    public event Action? Changed;

    public void Show(IReadOnlyList<GlowActor> actors, int chosen)
    {
        _actors = actors;
        _chosen = chosen;
        Refresh();
    }

    /// <summary>A colour changed.</summary>
    public void Refresh() => Changed?.Invoke();

    public void Paint(PixelCanvas art, Int32Rect view, double t)
    {
        ArgumentNullException.ThrowIfNull(art);
        art.Veil(view.X, view.Y, view.Width + 1, view.Height + 1, 0x05070D, 150);
        for (var i = 0; i < _actors.Count; i++)
        {
            var centre = view.X + (int)((i + 0.5) * view.Width / _actors.Count);
            var figure = GlowFigure.Get(_actors[i].Id);
            var (color, strength) = _actors[i].Light(t);
            var half = (figure.Art.Width / 2) - GlowFigure.Air;
            if (i == _chosen)
            {
                art.Glow(centre, Feet, half + 26, 0xFFFFFF, 70, 0.32); // the spotlight on the one being changed
            }

            art.Veil(centre - half, Feet - 1, half * 2, 2, 0, 110);
            art.Veil(centre - half + 4, Feet + 1, (half * 2) - 8, 1, 0, 80);
            figure.Paint(art, centre, Feet, t, color, strength);
            var head = Feet - figure.Art.Height + (GlowFigure.Air * 2);
            if (figure.Health is { } health)
            {
                art.Box(centre - 17, head - 11, 34, 6, 0x05070D);
                art.Box(centre - 16, head - 10, 32, 4, 0x2A3346);
                art.Box(centre - 16, head - 10, Math.Max(2, (int)(32 * health)), 4, (uint)color);
                head -= 9;
            }

            if (i == _chosen)
            {
                Arrow(art, centre, head - 8 + (int)Math.Round(Math.Sin(t * 4)));
            }
        }
    }

    private static void Arrow(PixelCanvas art, int x, int y)
    {
        for (var k = 0; k < 4; k++)
        {
            art.Box(x - 4 + k, y - 4 + k, 9 - (k * 2), 1, 0x05070D);
            art.Box(x - 3 + k, y - 5 + k, 7 - (k * 2), 1, 0xF4F7FD);
        }
    }
}

/// <summary>The orange filter the game puts to the infected: only the light of each thing is left, on its own scale of orange.</summary>
public sealed class InfectedEyes : ISceneGuest
{
    public event Action? Changed
    {
        add { }
        remove { }
    }

    public void Paint(PixelCanvas art, Int32Rect view, double t)
    {
        ArgumentNullException.ThrowIfNull(art);
        foreach (ref var p in art.Pixels.AsSpan())
        {
            var light = ((((p >> 16) & 0xFF) * 77) + (((p >> 8) & 0xFF) * 150) + ((p & 0xFF) * 29)) >> 8;
            var orange = (Math.Min(255, 40 + (light * 5 / 4)) << 16) | ((14 + (light * 5 / 8)) << 8) | (light / 6);
            p = PixelCanvas.Mix(p, orange, 205);
        }
    }
}

/// <summary>
/// Somebody runs past: the body is where the player sees them and the line, where they really are. What there is between the two
/// is the delay of the connection, larger than life so that it can be seen.
/// </summary>
public sealed class DelayedRunner : ISceneGuest
{
    private const int Feet = 203;

    /// <summary>Art pixels per second, and per millisecond of delay.</summary>
    private const double Pace = 75, Gap = 0.45;

    private double _delayMs;

    public event Action? Changed;

    public double DelayMs
    {
        get => _delayMs;
        set
        {
            if (_delayMs != value)
            {
                _delayMs = value;
                Changed?.Invoke();
            }
        }
    }

    public void Paint(PixelCanvas art, Int32Rect view, double t)
    {
        ArgumentNullException.ThrowIfNull(art);
        var figure = GlowFigure.Get("corredor");
        var gap = (int)Math.Round(DelayMs * Gap);
        var seen = view.X - gap - (figure.Art.Width / 2) + PixelArt.Wrap((int)(t * Pace), view.Width + figure.Art.Width + gap);
        figure.Paint(art, seen, Feet, t, 0, 0);
        figure.Paint(art, seen + gap, Feet, t, 0x00E5FF, 1, hollow: true);
    }
}
