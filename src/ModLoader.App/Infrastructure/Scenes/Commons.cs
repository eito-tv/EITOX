using System.Collections.Concurrent;

namespace ModLoader.App.Infrastructure.Scenes;

/// <summary>What a shape is doing.</summary>
internal enum Act
{
    Walk,
    Stand,
    Beat,
    Run,
}

/// <summary>How the shapes look in a place: their colour, the edge the light touches and the side it comes from (1 right, -1 left).</summary>
internal readonly record struct Shade(uint Body, uint Edge, int From = 1, int Alpha = 255);

/// <summary>One of them at a moment. <paramref name="X"/> is its middle.</summary>
internal readonly record struct Common(int Body, Act Act, int Frame, double X, bool Left);

/// <summary>
/// The common infected of the scenes, only as dark shapes against the light (DU36). One set per height, drawn by
/// scripts/arte/comunes.py. What they do depends only on the time and a seed, like everything in the scenes.
/// </summary>
internal sealed class Commons
{
    private const int Bodies = 5, PerBody = 24;

    /// <summary>First frame and how many, in the order of <see cref="Act"/>.</summary>
    private static readonly (int At, int Count)[] Frames = [(0, 8), (8, 4), (12, 4), (16, 8)];

    private static readonly ConcurrentDictionary<int, Commons> Sets = new();
    private readonly SceneSprite _art;
    private readonly int _height;

    private Commons(int height) => (_height, _art) = (height, SceneArt.Sprite($"Escenas/cosas/comunes-{height}", Bodies * PerBody));

    /// <summary>Those of a height in art pixels: 8, 11, 17, 22, 27 or 44. Read once, off the interface thread.</summary>
    public static Commons Of(int height) => Sets.GetOrAdd(height, static h => new Commons(h));

    /// <summary>Crosses from one side to the other, stops now and then and goes on. The ends have to be out of sight.</summary>
    public Common Crossing(double t, int seed, double x0, double x1, double pace)
    {
        double speed = pace * (0.7 + (Life.Chance(seed) * 0.6)), walks = 5 + (Life.Chance(seed + 1) * 6), rests = 1.5 + (Life.Chance(seed + 2) * 3);
        var at = t + (Life.Chance(seed + 3) * 60);
        var turn = Life.Loop(at, walks + rests);
        var gone = ((Math.Floor(at / (walks + rests)) * walks) + Math.Min(turn, walks)) * speed;
        var along = Life.Loop(gone + (Life.Chance(seed + 4) * (x1 - x0)), x1 - x0);
        var left = Life.Chance(seed + 5) > 0.5;
        return At(seed, t, turn < walks, gone, left ? x1 - along : x0 + along, left);
    }

    /// <summary>Goes to and fro in a place it cannot leave: a roof, a platform.</summary>
    public Common Pacing(double t, int seed, double x0, double x1, double pace)
    {
        double speed = pace * (0.7 + (Life.Chance(seed) * 0.6)), go = (x1 - x0) / speed, rest = 2 + (Life.Chance(seed + 1) * 5);
        var s = Life.Loop(t + (Life.Chance(seed + 2) * 40), 2 * (go + rest));
        var back = s >= go + rest;
        var gone = Math.Min(back ? s - go - rest : s, go) * speed;
        return At(seed, t, gone < x1 - x0, gone, back ? x1 - gone : x0 + gone, back);
    }

    /// <summary>Stays, swaying.</summary>
    public static Common Waiting(double t, int seed, double x, Act act = Act.Stand) =>
        new((int)(Life.Chance(seed) * Bodies), act, (int)((t * (act == Act.Beat ? 4.5 : 2.2)) + (Life.Chance(seed + 6) * 4)), x, Life.Chance(seed + 5) > 0.5);

    /// <summary>Runs without stopping, <paramref name="gone"/> pixels already.</summary>
    public Common Running(int seed, double x, double gone, bool left) =>
        new((int)(Life.Chance(seed) * Bodies), Act.Run, (int)(gone / (_height * 1.25) * 8), x, left);

    private Common At(int seed, double t, bool walks, double gone, double x, bool left) => new((int)(Life.Chance(seed + 7) * Bodies),
        walks ? Act.Walk : Act.Stand, walks ? (int)(gone / (_height * 0.6) * 8) : (int)(t * 2.2), x, left);

    /// <summary>Several crossing at once; the last ones, <paramref name="deep"/> rows closer to us.</summary>
    public void Cross(PixelCanvas art, double t, Shade shade, int count, int seed, double x0, double x1, double y, double pace, int deep = 0, Func<int, int, bool>? inside = null)
    {
        for (var k = 0; k < count; k++)
        {
            Draw(art, Crossing(t, seed + (k * 11), x0, x1, pace), y + (deep * k / Math.Max(1, count - 1)), shade, 0, inside);
        }
    }

    /// <summary>Puts one down with its feet on the row above <paramref name="y"/>. <paramref name="sunk"/> rows of it are under the water, the corn or a wall.</summary>
    /// <param name="inside">Only where this is true: the glass of the lit windows (<see cref="SceneLayer.IsPane"/>).</param>
    public void Draw(PixelCanvas art, Common one, double y, Shade shade, int sunk = 0, Func<int, int, bool>? inside = null)
    {
        var (at, count) = Frames[(int)one.Act];
        var cell = (((one.Body * PerBody) + at + PixelArt.Wrap(one.Frame, count)) * _art.Width);
        int size = _art.Width, left = (int)Math.Floor(one.X) - (int)(size * (one.Act == Act.Beat ? 0.5 : one.Left ? 0.56 : 0.44)), ground = (int)Math.Floor(y), top = ground - _art.Height + sunk;
        for (var sy = 0; sy < _art.Height; sy++)
        {
            var py = top + sy;
            if (py < 0 || py >= Math.Min(ground, PixelCanvas.Height))
            {
                continue;
            }

            for (var sx = 0; sx < size; sx++)
            {
                var px = left + sx;
                if ((uint)px < PixelCanvas.Width && Is(sx, sy))
                {
                    var i = (py * PixelCanvas.Width) + px;
                    if (inside?.Invoke(px, py) == false)
                    {
                        continue;
                    }

                    var color = (!Is(sx + shade.From, sy) && (_height > 11 || !Is(sx, sy - 1))) || !Is(sx, sy - 1) && !Is(sx + shade.From, sy - 1) ? shade.Edge : shade.Body;
                    art.Pixels[i] = shade.Alpha >= 255 ? color | 0xFF000000 : PixelCanvas.Mix(art.Pixels[i], color, shade.Alpha);
                }
            }
        }

        bool Is(int sx, int sy) => sx >= 0 && sx < size && sy >= 0 && _art.Pixels[(sy * _art.Stride) + cell + (one.Left ? size - 1 - sx : sx)] >> 24 > 127;
    }
}
