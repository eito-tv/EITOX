using ModLoader.Core;

namespace ModLoader.App.Infrastructure.Scenes;

// What happens in each place. The positions match the art of scripts/arte/escenarios.py; times are in seconds.

/// <summary>Dead Center: the mall after the evacuation. The infected wander among the shops and ride the escalators, which still work.</summary>
internal sealed class DeadCenterScene : LivingScene
{
    private const int Upstairs = 118;
    private static readonly Shade Dark = new(0x2E2036, 0x8A6468, -1), Close = new(0x241A2E, 0xA0787A, -1);
    private SceneSprite _bird = null!;
    private Commons _far = null!, _near = null!;

    public override string Id => "dead_center";
    public override string Name => "Dead Center";
    public override int Song => 1;
    public override SideDecor Side { get; } = new MallSide();

    protected override void LoadMore()
    {
        _bird = SceneArt.Sprite("Pixel/vida/cuervo", 4);
        (_far, _near) = (Commons.Of(22), Commons.Of(27));
    }

    protected override void Far(PixelCanvas art, double t)
    {
        for (var k = 0; k < 7; k++)                       // pigeons going round under the skylight
        {
            var a = (t * 0.55) + (k * 0.42);
            art.Draw(_bird, (int)((t * 9) + k), 236 + (Math.Cos(a) * (76 + (k * 4))), 26 + (Math.Sin(a) * 13) + (k % 3), Math.Sin(a) < 0);
        }
    }

    protected override void Middle(PixelCanvas art, double t)
    {
        Windows(art, Back, t);
        Neon(art, Back, t);
        _far.Draw(art, Commons.Waiting(t, 5, 30, Act.Beat), Upstairs - 1, Dark);          // somebody wants to get into the shoe shop
        _far.Cross(art, t, Dark, 7, 700, -16, 496, Upstairs, 6);
        _near.Cross(art, t, Close, 6, 740, -20, 500, 196, 7);
        _near.Draw(art, Commons.Waiting(t, 9, 438, Act.Beat), 196, Close);
        Rider(art, t, true, false);
        Rider(art, t + 31, false, false);
        foreach (var (x, lean) in ((int, double)[])[(150, -0.16), (240, 0), (330, 0.16)])
        {
            var alpha = 34 + (int)(Math.Sin((t * 0.4) + x) * 10);
            art.Beam(x, 30, (-Math.PI / 2) + lean, 0.16, 190, 0xFFF3C8, alpha);
        }
    }

    /// <summary>
    /// Comes in from the street, lets the escalator on the left take it up and leaves along the upper floor; the one on the
    /// right, the other way round. <paramref name="close"/>: only while it is on this side of the railing, or only behind it.
    /// </summary>
    private void Rider(PixelCanvas art, double t, bool up, bool close)
    {
        const double Walk = 7.5, Lap = 82;
        var s = Life.Loop(t, Lap);
        if (!up)
        {
            s = Lap - s;                                  // the same way backwards, on the other side
        }

        const double Arrives = 130 / Walk;
        var ride = (s - Arrives) / 20;
        double x = ride < 0 ? -20 + (s * Walk) : ride < 1 ? 110 + (ride * 74) : 184 + ((s - Arrives - 20) * Walk), y = ride is >= 0 and <= 1 ? PixelCanvas.Ground - (ride * 74) : ride < 0 ? 197 : Upstairs;
        if (ride <= 1 != close)
        {
            return;
        }

        var stands = ride is >= 0 and <= 1;
        var at = up ? x : 479 - x;
        _near.Draw(art, new Common(up ? 0 : 3, stands ? Act.Stand : Act.Walk, stands ? (int)(t * 2.2) : (int)(Math.Abs(x) / (27 * 0.6) * 8), at, false), y, ride > 1 ? Dark : Close);
    }

    protected override void Near(PixelCanvas art, double t)
    {
        for (var side = -1; side <= 1; side += 2)          // escalators
        {
            for (var k = 0; k < 11; k++)
            {
                var a = Life.Loop((k / 11.0) + (t * 0.05 * -side), 1);
                double x = (side < 0 ? 104 : 375) - (side * (a * 74)), y = PixelCanvas.Ground - 1 - (a * 74);
                art.Box(side < 0 ? x : x - 12, y, 13, 1, 0xF0DCEC);
                art.Box(side < 0 ? x : x - 12, y + 1, 13, 2, 0x8D7898);
            }
        }

        Rider(art, t, true, true);
        Rider(art, t + 31, false, true);
        Lamps(art, Front, SceneLight.Bulb, (_, k) => (k + (int)(t * 6)) % 3 > 0);
        for (var k = 0; k < 46; k++)                       // dust in the light
        {
            var y = Life.Loop((Life.Chance(k) * 200) + (t * (3 + (Life.Chance(k + 9) * 5))), 190);
            var x = 110 + (Life.Chance(k + 30) * 260) + (Math.Sin((t * 0.6) + k) * 9);
            art.Veil(x, y, 1, 1, 0xFFF8DC, 90 + (int)(Math.Sin((t * 2) + k) * 70));
        }

        var shine = Life.Loop(t, 6);                       // a glint runs along the car
        if (shine < 1)
        {
            for (var k = 0; k < 20; k++)
            {
                var x = 184 + (shine * 112) - (k * 0.5);
                art.Veil(x, 168 + k, 3, 1, 0xFFFFFF, x is > 180 and < 300 ? 90 : 0);
            }
        }

        Lamp(art, t);
        Life.Blown(art, t, 9, 14, 9, [0xFFF6E0, 0xC8394A, 0x7DB8E8], 70);
        for (var k = 0; k < 3; k++)                        // bits of the broken skylight that still fall
        {
            var s = Life.Loop(t + (k * 5.3), 13);
            var y = 30 + (s * s * 90);
            if (y < 200)
            {
                art.Box((k == 1 ? 203 : 274) + (k * 2), y, 1, 2, (int)(t * 18) % 2 == 0 ? 0xFFFFFFu : 0xBFE4F4u);
            }
        }
    }

    /// <summary>A lamp of the ceiling hangs by its wire, swings and throws sparks.</summary>
    private static void Lamp(PixelCanvas art, double t)
    {
        const double Long = 30;
        var swing = Math.Sin(t * 1.7) * 0.32;
        double x = 431 + (Math.Sin(swing) * Long), y = 62 + (Math.Cos(swing) * Long);
        var on = Life.Loop(t, 9) is not (> 6 and < 8.4) || Math.Sin(t * 41) > 0.3;
        art.Line(431, 62, x, y, 0x2A2036);
        if (on)
        {
            art.Beam(x, y + 3, -Math.PI / 2 + swing, 0.5, 70, 0xFFF3C8, 60);
        }

        art.Box(x - 7, y, 15, 2, 0x3F3350);
        art.Box(x - 5, y - 2, 11, 2, 0x6D5A70);
        art.Box(x - 5, y + 2, 11, 1, on ? 0xFFF6D8u : 0x6D5A70u);
        if (Life.Loop(t, 9) is > 6 and < 8.4)
        {
            for (var k = 0; k < 16; k++)
            {
                var a = Life.Loop((t * 1.9) + Life.Chance(k), 1);
                art.Box(x + ((Life.Chance(k + 7) - 0.5) * 34 * a), y + (a * a * 70), a < 0.3 ? 2 : 1, 1, k % 2 == 0 ? 0xFFF6C8u : 0xFFB43Au);
            }
        }
    }
}

/// <summary>Dark Carnival: the Ferris wheel, the roller coaster train, the bulb sign, fireworks and the infected among the stalls.</summary>
internal sealed class DarkCarnivalScene : LivingScene
{
    private static readonly uint[] Cabins = [0xFF5F6D, 0xFFD23D, 0x5FD0E8, 0x8DE07A, 0xC98AF0, 0xFF9A4D];
    private static readonly Shade Dark = new(0x1A0A26, 0xD0605A, 1);
    private readonly double[] _track = new double[PixelCanvas.Width + 1];
    private SceneSprite _cart = null!;
    private Commons _far = null!, _near = null!;

    public override string Id => "dark_carnival";
    public override string Name => "Dark Carnival";
    public override int Song => 2;
    public override SideDecor Side { get; } = new TentSide();
    protected override double Wind => 1.5;

    protected override void LoadMore()
    {
        _cart = SceneArt.Sprite("Escenas/cosas/vagon", 1);
        (_far, _near) = (Commons.Of(22), Commons.Of(27));
        for (var x = 0; x < _track.Length; x++)            // the same curve as montana() in the art
        {
            var t = (double)x / PixelCanvas.Width;
            _track[x] = 128 - (42 * Bump(t, 0.16, 0.11)) - (60 * Bump(t, 0.74, 0.1)) + (26 * Bump(t, 0.4, 0.1)) + (12 * Math.Sin(t * 9));
        }

        static double Bump(double t, double at, double wide) => Math.Exp(-((t - at) / wide) * ((t - at) / wide));
    }

    protected override void Sky(PixelCanvas art, double t) => Life.Stars(art, t, 46, 60, 3);

    protected override void Far(PixelCanvas art, double t)
    {
        foreach (var (x, speed) in ((int, double)[])[(206, 0.5), (300, 0.37)])
        {
            art.Beam(x, 176, (Math.PI / 2) + (Math.Sin((t * speed) + x) * 0.55), 0.045, 210, 0xFFD9F0, 74);
        }

        Life.Fireworks(art, t, [150, 236, 330], 150);
        Wheel(art, t, 78, 84, 66);
    }

    private static void Wheel(PixelCanvas art, double t, double cx, double cy, double r)
    {
        const int Spokes = 14;
        const uint Iron = 0x9A4A7C;
        art.Line(cx, cy, cx - 26, PixelCanvas.Ground, Iron, 3);
        art.Line(cx, cy, cx + 26, PixelCanvas.Ground, Iron, 3);
        for (var k = 1; k < 5; k++)
        {
            art.Line(cx - (k * 5.8), cy + (k * 25), cx + (k * 5.8), cy + (k * 25), 0x6D2F62);
        }

        var turn = t * 0.21;
        for (var k = 0; k < 180; k++)
        {
            var a = k * Math.PI / 90;
            art.Box(cx + (Math.Cos(a) * r), cy + (Math.Sin(a) * r), 2, 2, Iron);
            art.Box(cx + (Math.Cos(a) * (r - 7)), cy + (Math.Sin(a) * (r - 7)), 1, 1, 0xC76A86);
        }

        for (var k = 0; k < Spokes * 2; k++)                // the lattice between the two rims
        {
            double a = turn + (k * Math.PI / Spokes), b = a + (Math.PI / Spokes);
            var (r0, r1) = k % 2 == 0 ? (r, r - 7) : (r - 7, r);
            art.Line(cx + (Math.Cos(a) * r0), cy + (Math.Sin(a) * r0), cx + (Math.Cos(b) * r1), cy + (Math.Sin(b) * r1), 0x7D3B70);
        }

        for (var k = 0; k < Spokes; k++)
        {
            var a = turn + (k * Math.PI * 2 / Spokes);
            double x = cx + (Math.Cos(a) * r), y = cy + (Math.Sin(a) * r);
            art.Line(cx, cy, x, y, 0x7D3B70);
            for (var j = 1; j < 6; j++)                    // light bulbs running outwards
            {
                var lit = (j + (int)(t * 5)) % 5 < 2;
                art.Box(cx + (Math.Cos(a) * r * j / 6), cy + (Math.Sin(a) * r * j / 6), lit ? 2 : 1, lit ? 2 : 1, lit ? 0xFFF0B0u : 0xC9687Au);
            }

            var sway = Math.Round(Math.Sin((t * 1.4) + k) * 0.8);
            art.Box(x - 1, y, 3, 3, (k + (int)(t * 3)) % 2 == 0 ? 0xFFF0B0u : 0xFF8AA0u);
            art.Box(x - 3 + sway, y + 2, 7, 1, 0x351445);
            art.Box(x - 4 + sway, y + 3, 9, 2, Cabins[(k + 3) % Cabins.Length]);
            art.Box(x - 3 + sway, y + 5, 7, 3, 0xFFF3CF);
            if (k % 3 == 1)                                 // some did not get off
            {
                art.Box(x + sway + (Math.Sin((t * 2) + k) > 0 ? 1 : 0), y + 5, 2, 3, 0x2A1036);
            }

            art.Box(x - 4 + sway, y + 8, 9, 3, Cabins[k % Cabins.Length]);
            art.Box(x - 4 + sway, y + 11, 9, 1, 0x351445);
        }

        art.Disc(cx, cy, 5, 0xFFD23D);
        art.Disc(cx, cy, 2, 0xE4344A);
    }

    protected override void Middle(PixelCanvas art, double t)
    {
        Windows(art, Back, t);
        Lamps(art, Back, SceneLight.Bulb, (_, k) => (k + (int)(t * 5)) % 4 > 0);
        // The train climbs slowly and drops fast: the distance advances with the height already lost.
        const double Lap = 13;
        var s = Life.Loop(t, Lap);
        var head = -30 + (Life.Ease(s, 0, 5.2) * 90) + (Life.Ease(s, 4.6, 8) * 190) + (Life.Ease(s, 7.4, 11) * 100) + (Life.Ease(s, 10.4, 12.6) * 190);
        for (var k = 0; k < 6; k++)
        {
            var x = head - (k * 13);
            if (x is > 1 and < PixelCanvas.Width - 2)
            {
                art.Draw(_cart, 0, x - 6, _track[(int)x] - 10);
            }
        }

        _far.Cross(art, t, Dark, 10, 800, -20, 500, 194, 6, 3);         // behind the fence
        _far.Draw(art, Commons.Waiting(t, 14, 300, Act.Beat), 196, Dark);
    }

    protected override void Near(PixelCanvas art, double t)
    {
        var bad = (int)(t / 3) % 9;                        // one letter of the sign always fails
        Lamps(art, Front, SceneLight.Bulb, (lamp, k) =>
        {
            if (lamp.Pixels.Length < 12)
            {
                return ((lamp.X / 6) + (int)(t * 7)) % 4 > 0;
            }

            return k % 9 != bad || Math.Sin(t * 23) > -0.2 && Life.Loop(t, 3) > 0.4;
        });
        art.Glow(242, 116, 150, 0xFFC46B, 34, 0.3);
        _near.Cross(art, t, Dark, 4, 860, -24, 504, 200, 8, 3);
        for (var k = 0; k < 6; k++)                        // balloons that got away, from below the picture to above it
        {
            var a = Life.Loop((t * 0.03) + (k * 0.173), 1);
            double x = 40 + (k * 78) + (Math.Sin((t * 0.9) + (k * 2)) * 8), y = 276 - (a * 300);
            art.Box(x - 2, y, 6, 6, Cabins[k]);
            art.Box(x - 1, y - 1, 4, 8, Cabins[k]);
            art.Box(x - 1, y + 1, 1, 2, 0xFFFFFF);
            for (var j = 0; j < 10; j++)
            {
                art.Box(x + 1 + Math.Sin((t * 3) + (j * 0.6) + k), y + 7 + j, 1, 1, 0x2A1036);
            }
        }

        Life.Blown(art, t, 14, 12, 12, [0xFFD23D, 0xE4607A, 0x7BB8D8, 0xD9A3C8], 11);
    }
}

/// <summary>Swamp Fever: still water with everything upside down, the infected wading among the trees, an alligator, fish, fireflies and mist.</summary>
internal sealed class SwampFeverScene : LivingScene
{
    /// <summary>Row where the water starts.</summary>
    private const int Water = 170;

    private static readonly Shade Misty = new(0x1F5450, 0x1F5450), Porch = new(0x0E2329, 0x7FA27E, 1), Wading = new(0x0B1C22, 0x9CC49A, 1);
    private SceneSprite _bird = null!, _alligator = null!;
    private Commons _far = null!, _deck = null!, _near = null!;

    public override string Id => "swamp_fever";
    public override string Name => "Swamp Fever";
    public override int Song => 3;
    public override SideDecor Side { get; } = new CabinSide();

    protected override void LoadMore()
    {
        _bird = SceneArt.Sprite("Pixel/vida/cuervo", 4);
        _alligator = SceneArt.Sprite("Escenas/cosas/caiman", 1);
        (_far, _deck, _near) = (Commons.Of(17), Commons.Of(22), Commons.Of(27));
    }

    protected override void Far(PixelCanvas art, double t)
    {
        Life.Birds(art, _bird, t, 34, 13, 6, 4);
        _far.Cross(art, t, Misty, 9, 900, -14, 494, Water + 3, 3.2);      // among the trees of the back
        Life.Fog(art, t, 128, 26, 0xCFE3A6, 34, 0.8);
    }

    protected override void Middle(PixelCanvas art, double t)
    {
        Windows(art, Back, t);
        Shade room = new(0x5A3A28, 0x5A3A28);
        _deck.Cross(art, t, room, 2, 930, 206, 298, 157, 4, 0, Back.IsPane);
        var lamp = Math.Sin(t * 13) > 0.94 || Life.Loop(t, 7) < 0.12;
        Lamps(art, Back, SceneLight.Bulb, (_, _) => !lamp);
        if (!lamp)
        {
            art.Glow(248, 129, 26, 0xFFD878, 60);
        }

        _deck.Draw(art, _deck.Pacing(t, 941, 206, 292, 5), 158, Porch);
        for (var k = 0; k < 3; k++)                                       // on the walkway
        {
            _deck.Draw(art, _deck.Pacing(t, 951 + (k * 11), 314, 500, 5), 160, Porch with { From = -1 });
        }

        Life.Smoke(art, t, 279, 73, 60, -26, 0xBFD9B8, 120, 4);
        art.Mirror(Water, 27, t, 0x1F5B58, 96, 1.5, 2.2);
        Life.Glints(art, t, 300, 171, 194, 90, 26, 0xF4F0B4, 12);
        Life.Glints(art, t, 230, 171, 194, 440, 30, 0x8FCBA8, 90);
        for (var k = 0; k < 4; k++)                                       // and in the water up to the waist
        {
            var one = _near.Crossing(t, 971 + (k * 11), -20, 500, 4);
            var y = 178 + (k * 3);
            _near.Draw(art, one, y, Wading, 11);
            for (var j = 0; j < 3; j++)
            {
                var wide = 9 + (j * 5) + (int)(Math.Sin((t * 2) + j + k) * 2);
                art.Veil(one.X - (wide / 2.0), y + j, wide, 1, j == 0 ? 0xE4F4D8u : 0x8FCBA8u, 170 - (j * 50));
            }

            art.Veil(one.X - 4, y + 1, 8, 7, 0x0B1C22, 70);
        }

        var x = 500 - Life.Loop(t * 9, 640);               // the alligator goes under now and then
        var dive = Life.Loop(t, 16);
        var sunk = (int)((Life.Ease(dive, 12.6, 13.6) - Life.Ease(dive, 15, 16)) * _alligator.Height);
        art.Draw(_alligator, 0, x, 178 + sunk, false, _alligator.Height - sunk);

        for (var k = 0; k < 14; k++)
        {
            art.Veil(x + 40 + (k * 5), 184 + (k % 3), 4, 1, 0xBFE3BE, 130 - (k * 8));
        }

        var jump = Life.Loop(t + 3, 8);                    // a fish jumps
        var where = 120 + (Life.Chance((int)((t + 3) / 8)) * 260);
        if (jump < 0.8)
        {
            var up = Math.Sin(jump / 0.8 * Math.PI) * 18;
            art.Box(where + (jump * 14), 180 - up, 5, 2, 0xD5E8D8);
            art.Box(where + (jump * 14) - 2, 180 - up + (jump < 0.4 ? 1 : -1), 2, 2, 0x8FB8B0);
        }

        if (jump is > 0.7 and < 2.4)
        {
            var r = (jump - 0.7) * 16;
            art.Veil(where + 12 - r, 181, (int)(r * 2), 1, 0xE4F4D8, (int)(200 * (2.4 - jump) / 1.7));
            art.Veil(where + 12 - (r / 2), 183, (int)r, 1, 0xE4F4D8, (int)(140 * (2.4 - jump) / 1.7));
        }
    }

    protected override void Near(PixelCanvas art, double t)
    {
        Life.Fog(art, t, 150, 34, 0xA9D9B4, 26, 1.3);
        Life.Blown(art, t, 6, 5, 7, [0x8FAE5A, 0xC9A85C, 0x5A8A5A], 25);
        Life.Fireflies(art, t, 34, 60, 236, 0xE9FF8A, 21);
    }
}

/// <summary>Hard Rain: a real downpour, the flooded street, the neon that fails and a horde that only the lightning shows.</summary>
internal sealed class HardRainScene : LivingScene
{
    /// <summary>Seconds between bolts.</summary>
    private const double Storm = 7.5;

    private static readonly Shade Street = new(0x0A1417, 0x7FA8A0, 1);
    private SceneSprite _car = null!;
    private Commons _far = null!, _roof = null!, _near = null!;

    public override string Id => "hard_rain";
    public override string Name => "Hard Rain";
    public override int Song => 4;
    public override SideDecor Side { get; } = new MetalSide();
    protected override double Wind => 9;

    /// <summary>The bolt lights everything now, also the side menu.</summary>
    internal static bool IsLightning(double t) => Life.IsBolt(t, Storm);

    protected override void LoadMore()
    {
        _car = SceneArt.Sprite("Escenas/cosas/coche", 1);
        (_far, _roof, _near) = (Commons.Of(17), Commons.Of(22), Commons.Of(27));
    }

    protected override void Far(PixelCanvas art, double t)
    {
        Life.Bolt(art, t, Storm, 5, 176);
        var horde = IsLightning(t) ? new Shade(0x0A1417, 0x0A1417) : new Shade(0x2B5653, 0x2B5653);
        _far.Cross(art, t, horde, 26, 1000, -16, 496, 188, 5, 7);         // in the cane field
        Life.Rain(art, t * 0.8, 120, 0.5, 0x5B8C88, 0x5B8C88);
    }

    protected override void Middle(PixelCanvas art, double t)
    {
        Windows(art, Back, t);
        Neon(art, Back, t);
        Lamps(art, Back, SceneLight.Bulb, (_, _) => Life.Loop(t, 1.8) < 0.9);
        Life.Smoke(art, t, 112, 16, 34, -90, 0x7D9490, 130, 7, 3);
        Shade room = new(0x3F2A28, 0x3F2A28);
        _roof.Cross(art, t, room, 3, 1300, 30, 154, 142, 5, 0, Back.IsPane);     // in the sugar mill
        _roof.Draw(art, Commons.Waiting(t, 1330, 75, Act.Beat), 173, room, 0, Back.IsPane);
        _near.Cross(art, t, room, 5, 1340, 294, 440, 186, 5, 0, Back.IsPane);    // and inside the restaurant
        _near.Draw(art, Commons.Waiting(t, 1371, 415, Act.Beat), 186, room, 0, Back.IsPane);
        _roof.Draw(art, _roof.Pacing(t, 1381, 432, 438, 2), 128, Street);
        _near.Cross(art, t, Street with { Edge = 0x5F8A84 }, 5, 1400, -20, 500, 197, 6);
    }

    protected override void Near(PixelCanvas art, double t)
    {
        Neon(art, Front, t);
        Lamps(art, Front, SceneLight.Bulb, (lamp, k) => lamp.Y > 80 || (k + (int)(t * 6)) % 3 > 0);
        art.Glow(249, 54, 74, 0xFF7A4A, 40);
        art.Glow(352, 200, 70, 0xFFD98A, 60, 0.25);        // what comes out of the restaurant
        foreach (var x in (int[])[186, 444])               // street lamps through the rain
        {
            art.Beam(x, 92, -Math.PI / 2, 0.42, 108, 0xFFF0B8, 52);
        }

        art.Beam(152, 188, -0.05, 0.13, 120, 0xFFF2B8, 90);
        _near.Cross(art, t, Street, 5, 1460, -24, 504, 200, 8, 3);
        var pass = Life.Loop(t + 6, 21);                   // somebody still drives through town
        if (pass < 4.4)
        {
            var x = -90 + (pass * 140);
            art.Beam(x + 66, 206, -0.04, 0.12, 150, 0xFFF2B8, 110);
            art.Draw(_car, 0, x, 194 + (Math.Sin(t * 20) > 0.6 ? 1 : 0));
            for (var k = 0; k < 26; k++)
            {
                var a = Life.Loop((t * 2.2) + Life.Chance(k), 1);
                art.Veil(x + 6 - (a * 30) + (k % 2 * 44), 217 - (Math.Sin(a * Math.PI) * 9 * Life.Chance(k + 4)), 2, 1, 0xCFE8DC, (int)(200 * (1 - a)));
            }
        }

        art.Wet(PixelCanvas.Ground + 6, 62, t, 96);
        for (var k = 0; k < 14; k++)                       // the water runs down to the drain
        {
            var a = Life.Loop((t * 0.22) + Life.Chance(k + 9), 1);
            art.Veil(k % 2 == 0 ? a * 214 : 480 - (a * 248), PixelCanvas.Ground + 5 + (k % 3), 8, 1, 0xCFE8DC, 110);
        }

        Life.Splashes(art, t, 54, PixelCanvas.Ground + 4, 266, 0xCFE8DC);
        Drips(art, t);
        Life.Blown(art, t * 2.4, 6, 90, 40, [0x4F6B4A, 0x7A8A52], 40);
        Life.Rain(art, t, 270, 0.42, 0x7FA8A4, 0xCFE8E0);
        if (IsLightning(t))
        {
            art.Flash(0xD9F4EC, 44);
        }
    }

    /// <summary>What falls from the awning and the sign.</summary>
    private static void Drips(PixelCanvas art, double t)
    {
        for (var k = 0; k < 24; k++)
        {
            var a = Life.Loop((t * 1.7) + Life.Chance(k + 300), 1);
            var sign = k % 4 == 0;
            art.Veil(sign ? 206 + (k * 4) : 294 + (k * 6.1), (sign ? 77 : 144) + (a * a * (sign ? 118 : 50)), 1, 3, 0xCFE8DC, 150);
        }
    }
}

/// <summary>The Parish: the river at sunset, the infected on the bridge, jets, the boat, pigeons and an explosion now and then.</summary>
internal sealed class ParishScene : LivingScene
{
    private const double Lap = 22;
    private const int Deck = 148;
    private static readonly Shade Bridge = new(0x1C0E26, 0xB4614F, 1), Quay = new(0x21122C, 0xC9745A, 1);
    private SceneSprite _bird = null!, _jet = null!, _boat = null!;
    private Commons _tiny = null!, _grown = null!;

    public override string Id => "the_parish";
    public override string Name => "The Parish";
    public override int Song => 5;
    public override SideDecor Side { get; } = new FrenchSide();
    protected override double Wind => 1.6;

    protected override void LoadMore()
    {
        _bird = SceneArt.Sprite("Pixel/vida/cuervo", 4);
        _jet = SceneArt.Sprite("Escenas/cosas/caza", 1);
        _boat = SceneArt.Sprite("Escenas/cosas/bote", 1);
        _tiny = Commons.Of(11);
        _grown = Commons.Of(27);
    }

    private static double Blast(double t) => Life.Loop(t, Lap) - 8.6;

    protected override void Far(PixelCanvas art, double t)
    {
        Life.Smoke(art, t, 188, 158, 110, 60, 0x5B3A55, 120, 8, 2);
        Life.Smoke(art, t * 0.9, 330, 158, 90, 54, 0x6E4560, 100, 6, 8);
        Life.Birds(art, _bird, t, 58, 17, 9, 14);
        var pass = Life.Loop(t, Lap);
        for (var k = 0; k < 2; k++)
        {
            double x = -80 - (k * 58) + (pass * 78), y = 34 - (k * 12);
            for (var j = 0; j < 60; j++)
            {
                art.Veil(x - (j * 4), y + 7, 4, j < 24 ? 2 : 1, 0xFFF0DC, Math.Max(0, 190 - (j * 3)));
            }

            art.Draw(_jet, 0, x, y);
            art.Veil(x - 5, y + 7, 5 + ((int)(t * 20) % 3), 2, 0xFFD23D, 220);
        }

        art.Mirror(160, 36, t, 0xA45A62, 78, 1.35, 2.4);
        for (var k = 0; k < 9; k++)                         // the shadow of the bridge on the water
        {
            art.Veil(110 + (Math.Sin((k * 1.1) + (t * 2.1)) * 3), 171 + k, 260, 1, 0x4A2F55, 120 - (k * 11));
        }

        art.Draw(_boat, 0, 480 - Life.Loop(t * 7, 600), 150 + (Math.Sin(t * 1.2) > 0 ? 1 : 0));
        Life.Glints(art, t, 262, 161, 195, 100, 44, 0xFFF0B8, 33);
    }

    protected override void Middle(PixelCanvas art, double t)
    {
        Lamps(art, Back, SceneLight.Bulb, (_, _) => Life.Loop(t, 1.6) < 0.8);
        _tiny.Cross(art, t, Bridge, 13, 300, 108, 372, Deck, 4);
        var e = Blast(t);
        for (var k = 0; k < 7; k++)                         // the noise of the explosion brings more of them, running
        {
            var gone = (e - 1.6 - (k * 0.5) - (Life.Chance(k + 40) * 0.4)) * (30 + (Life.Chance(k + 50) * 5));
            if (gone is > 0 and < 270)
            {
                _tiny.Draw(art, _tiny.Running(k + 60, 374 - gone, gone, true), Deck, Bridge);
            }
        }

        if (e is > 0.3 and < 11)                            // what is left burning
        {
            Life.Fire(art, t, 168, Deck - 1, 12, (int)(15 * Math.Min(1, (11 - e) / 4)), 9);
        }

        Life.Explosion(art, e, 174, 143, 32, 0x5B3A55, 4);
        for (var k = 0; k < 5 && e is > 0.05 and < 4; k++)  // and throws some into the river
        {
            double x = 174 + ((k - 2) * 15 * e) + (k * 2), y = 142 - (e * (38 + (Life.Chance(k + 21) * 22))) + (e * e * 34);
            if (y < 172)
            {
                _tiny.Draw(art, new Common(k, k % 2 == 0 ? Act.Run : Act.Beat, (int)(t * 9) + k, x, k % 2 == 0), y, Bridge);
            }
            else if (y < 200)
            {
                art.Veil(x - ((y - 172) * 0.5), 173, (int)(y - 172) + 1, 1, 0xFFE9C0, (int)((200 - y) * 7));
                art.Veil(x, 173 - ((200 - y) * 0.25), 1, (int)((200 - y) * 0.25) + 1, 0xFFE9C0, 150);
            }
        }
    }

    protected override void Near(PixelCanvas art, double t)
    {
        Windows(art, Front, t);
        Shade room = new(0x4A2A3E, 0x4A2A3E);               // passing behind the glass
        _grown.Cross(art, t, room, 2, 410, -10, 128, 91, 5, 0, Front.IsPane);
        _grown.Cross(art, t, room, 2, 440, 352, 490, 149, 5, 0, Front.IsPane);
        _grown.Draw(art, Commons.Waiting(t, 7, 407, Act.Beat), 91, room, 0, Front.IsPane);
        Lamps(art, Front, SceneLight.Bulb, (_, k) => k % 2 == 0 || Life.Loop(t, 9) > 0.3);
        foreach (var x in (int[])[151, 331])
        {
            art.Glow(x, 115, 30, 0xFFE7A0, 66);
        }

        _grown.Draw(art, _grown.Pacing(t, 21, 62, 112, 6), 150, Quay);   // on the balconies
        _grown.Draw(art, _grown.Pacing(t, 25, 368, 408, 5), 92, Quay with { From = -1 });
        _grown.Cross(art, t, Quay, 4, 470, -24, 504, 198, 8, 2);         // and on the quay
        var hop = (int)(t * 1.5);                            // pigeons on the ground
        for (var k = 0; k < 5; k++)
        {
            double x = 196 + (k * 21) + (Life.Chance(hop + (k * 9)) * 6), y = 203 + (k % 3 * 5);
            art.Box(x, y, 4, 2, 0x4A4560);
            art.Box(x + 3, y - (Life.Chance(hop + k) > 0.5 ? 2 : 0), 2, 2, 0x6D6A8C);
            art.Box(x + 1, y + 2, 1, 1, 0xC9685A);
        }

        Life.Embers(art, t, 34, 0, 480, 210, 210, 5);
        Life.Blown(art, t, 9, 16, 8, [0xF2D7A8, 0xB08AC8, 0x8FCF9E], 60);
        if (Blast(t) is > 0 and < 0.22)
        {
            art.Flash(0xFFDB89, 70);
        }
    }
}

/// <summary>No Mercy: searchlights, the helicopter over the roof and the infected that hear it, crows on the cables and a floor on fire.</summary>
internal sealed class NoMercyScene : LivingScene
{
    private const double Lap = 28;
    private static readonly Shade Dark = new(0x0C0D1E, 0x5A6A98, 1);
    private SceneSprite _helicopter = null!, _bird = null!;
    private Commons _far = null!, _roof = null!, _close = null!;

    public override string Id => "no_mercy";
    public override string Name => "No Mercy";
    public override int Song => 4;
    public override SideDecor Side { get; } = new HospitalSide();
    protected override double Wind => 2.4;

    protected override void LoadMore()
    {
        _helicopter = SceneArt.Sprite("Escenas/cosas/helicoptero", 4);
        _bird = SceneArt.Sprite("Pixel/vida/cuervo", 4);
        (_far, _roof, _close) = (Commons.Of(11), Commons.Of(17), Commons.Of(27));
    }

    private static (double X, double Y, bool Hovers) Helicopter(double t)
    {
        var s = Life.Loop(t, Lap);
        var x = 520 - (Life.Ease(s, 2, 9) * 198) - (Life.Ease(s, 17, 24) * 410);
        return (x, 40 + (Math.Sin(t * 1.5) * 2) + (Life.Ease(s, 7, 10) * 6) - (Life.Ease(s, 16.5, 19) * 26), s is > 8.6 and < 17);
    }

    protected override void Sky(PixelCanvas art, double t)
    {
        Life.Stars(art, t, 34, 60, 60, 0xCFE8E4);
        var glow = Life.Loop(t, 11);                        // sheet lightning behind the clouds
        if (glow < 0.5 && Math.Sin(glow * 60) > 0)
        {
            art.Glow(120 + (Life.Chance((int)(t / 11)) * 260), 100, 150, 0xBFE6E0, 130, 0.5);
        }
    }

    protected override void Far(PixelCanvas art, double t)
    {
        art.Beam(190, 190, (Math.PI / 2) + (Math.Sin(t * 0.42) * 0.62), 0.05, 230, 0xDDF4E4, 96);
        art.Beam(362, 190, (Math.PI / 2) + (Math.Sin((t * 0.36) + 2) * 0.55), 0.05, 230, 0xDDF4E4, 96);
        Life.Birds(art, _bird, t, 96, 11, 5, 80);
    }

    protected override void Middle(PixelCanvas art, double t)
    {
        Windows(art, Back, t);
        Neon(art, Back, t);
        Lamps(art, Back, SceneLight.Bulb, (lamp, k) => lamp.Y < 40 ? Life.Loop(t, 1.7) < 0.85 : lamp.Y > 90 || (k + (int)(t * 4)) % 5 > 0);
        art.Glow(234, 82, 30, 0xFF5A6A, 40);
        Life.Smoke(art, t, 299, 136, 122, 130, 0x1B1E38, 170, 7, 40);   // the floor on fire
        foreach (var (fx, fy, tall) in ((int, int, int)[])[(286, 154, 10), (296, 154, 9), (296, 141, 12)])
        {
            Life.Fire(art, t, fx, fy, 6, tall, fx + fy);
        }

        Shade room = new(0x4A3440, 0x4A3440);
        _roof.Cross(art, t, room, 3, 520, 386, 494, 94, 5, 0, Back.IsPane);
        _roof.Cross(art, t, room, 3, 560, 386, 494, 154, 5, 0, Back.IsPane);
        var (x, y, hovers) = Helicopter(t);
        for (var k = 0; k < 5; k++)                         // the ones on the helipad reach for it
        {
            var at = 276 + (k * 9);
            _far.Draw(art, hovers && k > 1 ? Commons.Waiting(t + (k * 0.3), 30 + k, at, Act.Beat) : _far.Pacing(t, 30 + k, at - 1, at + 2, 2), 53, Dark);
        }

        _far.Draw(art, _far.Pacing(t, 41, 190, 209, 3), 109, Dark);
        for (var k = 0; k < 3; k++)
        {
            var one = _far.Pacing(t, 45 + (k * 2), 326 + (k * 9), 334 + (k * 9), 2.5);
            _far.Draw(art, hovers ? one with { Act = Act.Beat, Frame = (int)(t * 4.5) + k } : one, 121, Dark);
        }

        for (var k = 0; k < 3; k++)                         // under the water tank
        {
            _roof.Draw(art, _roof.Pacing(t, 50 + (k * 4), 62, 148, 4.5), 124, Dark);
        }

        FireEscape(art, t);
        if (hovers)
        {
            art.Beam(x + 14, y + 20, -Math.PI / 2 + (Math.Sin(t * 0.8) * 0.3), 0.15, 178, 0xFFF6D6, 130);
        }

        art.Draw(_helicopter, (int)(t * 24), x, y);
        if (Life.Loop(t, 1) < 0.5)
        {
            art.Box(x + 58, y + 5, 2, 2, 0xFF4D5E);
        }

        Crows(art, t);
        for (var k = 0; k < 4; k++)                         // somebody tries to climb the parapet, and does not get there
        {
            var s = Life.Loop(t + (Life.Chance(k + 70) * 20), 9 + (k * 1.7));
            var up = (int)((Life.Ease(s, 0, 2.6) - Life.Ease(s, 5.4, 6)) * (12 + (k % 2 * 5)));
            if (up > 0)
            {
                _close.Draw(art, Commons.Waiting(t + k, 80 + k, 196 + (k * 47) + (Life.Chance((int)((t + (Life.Chance(k + 70) * 20)) / (9 + (k * 1.7)))) * 20), Act.Beat), 180 + 27 - up, Dark);
            }
        }
    }

    /// <summary>On the iron landings, with the railing in front.</summary>
    private void FireEscape(PixelCanvas art, double t)
    {
        foreach (var (floor, seed) in ((int, int)[])[(102, 61), (132, 65), (162, 69)])
        {
            _roof.Draw(art, _roof.Pacing(t, seed, 404, 440, 4), floor, Dark with { From = -1 });
            for (var x = 398; x < 447; x += 4)
            {
                art.Box(x, floor - 9, 1, 9, 0x1A1428);
            }

            art.Box(398, floor - 9, 49, 1, 0x3A2C48);
        }
    }

    /// <summary>They sit on the cables of the street until the helicopter comes.</summary>
    private void Crows(PixelCanvas art, double t)
    {
        var s = Life.Loop(t, Lap);
        for (var k = 0; k < 8; k++)
        {
            double cx = k < 5 ? 37 + (k * 8.5) + (Life.Chance(k) * 4) : 90 + (k * 12), at = (cx - 32) / 156, cy = 53 + (53 * at) + (36 * at * (1 - at));
            if (s < 5 + (k * 0.12) || s > 25)
            {
                var back = s > 25 ? 1 - Life.Ease(s, 25, 26.4 + (k * 0.1)) : 0;
                if (back > 0)
                {
                    art.Draw(_bird, (int)((t * 9) + k), cx + (back * 90) - 3, cy - 5 - (back * 70));
                }
                else
                {
                    art.Box(cx, cy - 4, 2, 4, 0x07070F);
                    art.Box(cx - (Life.Chance((int)(t * 0.8) + (k * 5)) > 0.5 ? 1 : 0), cy - 5, 2, 2, 0x07070F);
                }
            }
            else
            {
                var away = s - 5 - (k * 0.12);
                art.Draw(_bird, (int)((t * 11) + k), cx - (away * (34 + (k * 5))), cy - 5 - (away * (26 + (k % 3 * 6))));
            }
        }
    }

    protected override void Near(PixelCanvas art, double t)
    {
        foreach (var (fx, fy) in ((int, int)[])[(28, 183), (446, 181)])   // the fans of the vents
        {
            for (var k = 0; k < 4; k++)
            {
                var a = (t * 5) + (k * Math.PI / 2);
                art.Line(fx + (Math.Cos(a) * 2), fy + (Math.Sin(a) * 2), fx + (Math.Cos(a) * 8), fy + (Math.Sin(a) * 8), 0x4A5078, 2);
            }

            art.Box(fx - 10, fy, 21, 1, 0x646FA0);
            art.Box(fx, fy - 10, 1, 21, 0x646FA0);
            art.Box(fx - 1, fy - 1, 3, 3, 0x8B98C4);
        }

        Life.Smoke(art, t, 31, 164, 70, 26, 0xA9C8CC, 90, 5, 1);
        Life.Smoke(art, t, 449, 160, 80, -30, 0xA9C8CC, 90, 6, 5);
        var (x, _, hovers) = Helicopter(t);
        if (hovers)
        {
            art.Glow(x + 14 + (Math.Sin(t * 0.8) * 50), 208, 60, 0xFFF6D6, 80, 0.22);
        }

        foreach (var (cx, cy, r) in ((int, int, int)[])[(120, 236, 30), (356, 224, 24), (250, 258, 40)])    // drips in the puddles
        {
            for (var k = 0; k < 3; k++)
            {
                var a = Life.Loop((t * 0.6) + (k / 3.0) + (cx * 0.13), 1);
                var px = cx + ((Life.Chance(cx + k + (int)((t * 0.6) + (k / 3.0) + (cx * 0.13))) - 0.5) * r);
                art.Veil(px - (a * 9), cy, (int)(a * 18) + 1, 1, 0xDDF4E4, (int)(200 * (1 - a)));
            }
        }

        Life.Embers(art, t, 14, 284, 50, 140, 100, 33);
        Life.Fog(art, t, 172, 24, 0x7FA8B8, 26, 1.1);
    }
}

/// <summary>El metro: the train arrives full of infected, waits and leaves with some running after it; lamps fail, papers fly and a rat crosses.</summary>
internal sealed class SubwayScene : LivingScene
{
    private const double Lap = 31;

    /// <summary>Cars of the train: enough to fill the platform while it waits, and it leaves whole.</summary>
    private const int Cars = 4;

    private const int Roof = 90;
    private static readonly Shade Platform = new(0x10141F, 0x8FC8C0, -1), Tracks = new(0x0B0E18, 0x5A7C8C, -1), Traveller = new(0x3A2430, 0x7A4A40, 1);
    private SceneSprite _train = null!, _rat = null!;
    private Commons _people = null!;

    public override string Id => "el_metro";
    public override string Name => Lang.T("El metro de No Mercy");
    public override int Song => 2;
    public override SideDecor Side { get; } = new StationSide();

    protected override void LoadMore()
    {
        _train = SceneArt.Sprite("Escenas/cosas/tren", 3);
        _rat = SceneArt.Sprite("Escenas/cosas/rata", 2);
        _people = Commons.Of(44);
    }

    /// <summary>Where the first car is and how fast it goes; null while the tunnel is empty.</summary>
    internal static (double X, double Speed)? Train(double t)
    {
        var s = Life.Loop(t, Lap);
        if (s is < 4 or > 18.2)
        {
            return null;
        }

        if (s < 8)                                           // brakes into the station
        {
            var left = 8 - s;
            return (-60 + (left * left * 46), left * 92);
        }

        var go = Math.Max(0, s - 13);
        return (-60 - (go * go * 40), go * 80);
    }

    protected override void Far(PixelCanvas art, double t)
    {
        for (var k = 0; k < 4; k++)                          // street light through the arches
        {
            art.Beam(60 + (k * 118), 26, -1.25, 0.12, 190, 0xBFF0E4, 40);
        }

        if (Train(t) is not { } train)
        {
            OnTheTracks(art, Life.Loop(t, Lap));
            return;
        }

        for (var car = 0; car < Cars; car++)
        {
            Car(art, t, train, car);
        }

        var tail = train.X + (Cars * _train.Width);
        if (train.X > -40)                                   // headlight
        {
            art.Beam(train.X + 2, Roof + 68, Math.PI + 0.02, 0.16, 260, 0xFFF0B8, 110);
        }
        else if (tail < PixelCanvas.Width + 40)              // and the red ones of the end, that is how it goes away
        {
            art.Glow(tail - 4, Roof + 69, 30, 0xFF4D3A, 120);
        }

        if (train.Speed > 60)
        {
            for (var k = 0; k < 14; k++)
            {
                var x = Life.Loop((k * 71) - (t * 700), 560) - 60;
                if (x > train.X && x + 40 < tail)
                {
                    art.Veil(x, 96 + (Life.Chance(k) * 84), 40, 1, 0xFFFFFF, 70);
                }
            }
        }

        if (train.Speed is > 4 and < 160)                    // sparks when braking
        {
            Life.Embers(art, t * 9, 12, train.X + 40, 160, 190, 16, 3);
        }
    }

    /// <summary>One car with whoever is inside. The first and the last one have a cab.</summary>
    private void Car(PixelCanvas art, double t, (double X, double Speed) train, int car)
    {
        double x = train.X + (car * _train.Width), y = Roof + (train.Speed > 20 && Math.Sin((t * 26) + (car * 2)) > 0.4 ? 1 : 0);
        if (x >= PixelCanvas.Width || x + _train.Width <= 0)
        {
            return;
        }

        var frame = car == 0 ? 1 : car == Cars - 1 ? 2 : 0;
        art.Draw(_train, frame, x, y);
        int left = (int)Math.Floor(x), top = (int)Math.Floor(y);
        for (var k = 0; k < 7; k++)
        {
            var seed = 2000 + (car * 40) + (k * 5);
            var beats = Life.Chance(seed + 3) > 0.55 && train.Speed < 40;
            var sway = train.Speed > 4 ? Math.Sin((t * 5) + k) * 1.2 : 0;
            var one = Commons.Waiting(t, seed, x + 16 + (k * 27) + (Life.Chance(seed) * 12) + sway, beats ? Act.Beat : Act.Stand);
            _people.Draw(art, one, y + 72, Traveller, 0, (px, py) => _train.IsPane(frame, px - left, py - top));
        }
    }

    /// <summary>When the train goes, those who were left behind run after it; its lights come before the next one.</summary>
    private void OnTheTracks(PixelCanvas art, double s)
    {
        var after = s < 4 ? s + Lap : s;                     // seconds since the last train started to arrive
        for (var k = 0; k < 7; k++)
        {
            var pace = 58 + (Life.Chance(k + 2100) * 14);
            var gone = (after - 18.4 - (k * 0.55) - (Life.Chance(k + 2110) * 0.5)) * pace;
            if (gone is > 0 and < 560)
            {
                _people.Draw(art, _people.Running(k + 2120, 520 - gone, gone, true), 190 + (k % 3 * 2), Tracks);
            }
        }

        if (s is > 1.8 and < 4)
        {
            art.Beam(500, Roof + 68, Math.PI, 0.13, 60 + ((s - 1.8) * 190), 0xFFF0B8, (int)((s - 1.8) * 55));
        }
    }

    protected override void Middle(PixelCanvas art, double t)
    {
        Neon(art, Back, t);
        _people.Cross(art, t, Platform, 3, 2200, -36, 516, 198, 10);
        Life.Smoke(art, t, 420, 194, 46, 20, 0x9FB4C0, 80, 6, 4);
    }

    protected override void Near(PixelCanvas art, double t)
    {
        var flicker = Life.Loop(t, 12) < 0.09 || Life.Loop(t, 12) is > 0.22 and < 0.3;
        foreach (var x in (int[])[116, 262, 408])
        {
            art.Beam(x, 58, -Math.PI / 2, 0.36, 146, 0xF0FFD8, flicker && x == 262 ? 0 : 40);
        }

        _people.Cross(art, t, Platform, 3, 2250, -36, 516, 204, 12, 3);
        var speed = 0.0;
        if (Train(t) is { } train)                             // light of the windows running on the platform
        {
            speed = train.Speed;
            for (var x = train.X + 40; x < train.X + (Cars * _train.Width); x += 130)
            {
                if (x is > -60 and < 540)
                {
                    art.Glow(x, 206, 54, 0xFFD98A, 60, 0.18);
                }
            }
        }

        Life.Blown(art, t, 8, 10 + (speed * 0.9), 13, [0xE9EFE6, 0xE6B43C, 0xCFE3DF], 90);
        for (var k = 0; k < 3; k++)                            // drips from the ceiling
        {
            var a = Life.Loop((t * 0.55) + (k * 0.37), 1);
            var x = (k * 157) + 34;
            if (a < 0.5)
            {
                art.Veil(x, 48 + (a * a * 4 * 170), 1, 3, 0xBFF0E4, 190);
            }
            else if (a < 0.7)
            {
                art.Veil(x - ((a - 0.5) * 30), 219, (int)((a - 0.5) * 60) + 1, 1, 0xBFF0E4, (int)(200 * (0.7 - a) * 5));
            }
        }

        var run = Life.Loop(t + 4, 17);                        // the rat runs, stops, looks and goes on
        var at = 500 - (Life.Ease(run, 0, 2.2) * 250) - (Life.Ease(run, 4.4, 6.4) * 320);
        var still = run is > 2.2 and < 4.4;
        art.Draw(_rat, still ? 0 : (int)(t * 14), at, 206 + (still && Math.Sin(t * 9) > 0.7 ? -1 : 0));
        if (flicker)
        {
            art.Flash(0x05070D, 90);
        }
    }
}

/// <summary>Dead Air: the airport on fire, the infected on the roofs and the wreck, the tower light and one more plane that comes in burning.</summary>
internal sealed class DeadAirScene : LivingScene
{
    /// <summary>Seconds of each round, when the plane hits the ground in it and between two puffs of its trail.</summary>
    private const double Lap = 19, Falls = 5.8, Puffs = 0.045;

    private static readonly Shade Dark = new(0x1A0B16, 0xE4783C, 1), Hazy = new(0x3F1724, 0x9A4430, 1);
    private SceneSprite _bird = null!, _jet = null!;
    private Commons _far = null!, _roof = null!, _near = null!;

    public override string Id => "dead_air";
    public override string Name => "Dead Air";
    public override int Song => 5;
    public override SideDecor Side { get; } = new HangarSide();
    protected override double Wind => 2.2;

    protected override void LoadMore()
    {
        _bird = SceneArt.Sprite("Pixel/vida/cuervo", 4);
        _jet = SceneArt.Sprite("Escenas/cosas/caza", 1);
        (_far, _roof, _near) = (Commons.Of(17), Commons.Of(22), Commons.Of(27));
    }

    /// <summary>Where the plane that comes down is, <paramref name="s"/> seconds after it appears.</summary>
    private static (double X, double Y) Plane(double s) => (500 - (s * 74), 14 + (s * s * 4));

    protected override void Far(PixelCanvas art, double t)
    {
        Life.Smoke(art, t * 0.8, 230, 176, 170, 90, 0x2A1322, 190, 13, 6);
        Life.Smoke(art, t * 0.7, 16, 150, 150, 80, 0x2A1322, 170, 12, 1);
        var s = Life.Loop(t, Lap);
        for (var k = 70; k >= 0; k--)                               // the trail stays where the plane left it: fire at first, smoke that comes apart
        {
            var born = (Math.Floor(s / Puffs) - k) * Puffs;
            if (born is < 0 or > Falls)
            {
                continue;
            }

            var (px, py) = Plane(born);
            double age = s - born, r = 1.5 + (age * 2.1);
            if (age < 0.55)
            {
                art.Disc(px + 42, py + 5, r + ((k + (int)(t * 20)) % 2), age < 0.25 ? 0xFFD23Du : 0xE2603Fu);
            }
            else
            {
                Life.Puff(art, px + 42 + (age * 2), py + 5 - (age * 3), r, 0x3A1C2A, (int)(190 * (1 - (age / (70 * Puffs)))));
            }
        }

        if (s < Falls)
        {
            var (x, y) = Plane(s);
            art.Draw(_jet, 0, x, y, true);
        }

        var (atX, atY) = Plane(Falls);
        Life.Explosion(art, s - Falls, atX + 20, atY, 40, 0x2A1322, 40);     // it falls behind the terminal
        Life.Birds(art, _bird, t, 60, 19, 7, 31);
        _far.Cross(art, t, Hazy, 12, 2300, -14, 494, 190, 5, 3);
    }

    protected override void Middle(PixelCanvas art, double t)
    {
        Windows(art, Back, t);
        Neon(art, Back, t);
        Shade room = new(0x5A2A2C, 0x5A2A2C);
        _far.Cross(art, t, room, 4, 2440, -10, 136, 168, 5, 0, Back.IsPane);        // waiting for their flight
        _far.Draw(art, Commons.Waiting(t, 2490, 34, Act.Beat), 170, room, 0, Back.IsPane);
        _roof.Cross(art, t, room, 2, 2500, 390, 490, 196, 4, 0, Back.IsPane);       // in the hangar
        _far.Draw(art, _far.Pacing(t, 2520, 106, 127, 4), 143, Dark);
        _far.Draw(art, _far.Pacing(t, 2525, 104, 124, 3), 143, Dark);
        Lamps(art, Back, SceneLight.Bulb, (_, _) => Life.Loop(t, 1.4) < 0.7);
        var turn = Math.Cos(t * 1.1);                              // tower light seen from the side
        art.Beam(164, 74, turn > 0 ? 0.03 : Math.PI - 0.03, 0.05 + (Math.Abs(turn) * 0.03), 40 + (Math.Abs(turn) * 220), 0xFFF3C8, 120);
        if (Math.Abs(turn) < 0.16)
        {
            art.Glow(164, 74, 44, 0xFFF3C8, 150);
        }

        Life.Fire(art, t, 0, 143, 18, 20, 3);
        Life.Fire(art, t, 136, 156, 10, 10, 40);
        _near.Cross(art, t, Dark, 5, 2600, -20, 500, 197, 6);                // on the runway, behind the wreck
    }

    protected override void Near(PixelCanvas art, double t)
    {
        Life.Smoke(art, t, 302, 164, 140, 70, 0x24101E, 200, 11, 9);
        for (var k = 0; k < 2; k++)                                 // walking on the wreck
        {
            _roof.Draw(art, _roof.Pacing(t, 2660 + (k * 5), 324 + (k * 36), 366 + (k * 46), 4), 159, Dark with { From = -1 });
        }

        Life.Fire(art, t, 291, 200, 20, 34, 77);
        Life.Fire(art, t, 376, 160, 16, 12, 120);
        Life.Fire(art, t, 186, 196, 12, 14, 150);
        Lamps(art, Front, SceneLight.Bulb, (lamp, _) => ((lamp.X / 47) + (int)(t * 5)) % 5 == 0);
        for (var k = 0; k < 10; k++)                                // runway lights that run
        {
            if ((k + (int)(t * 5)) % 5 == 0)
            {
                art.Glow(12 + (k * 47), 207, 16, 0x9FE8FF, 90, 0.4);
            }
        }

        art.Glow(300, 206, 120 + (Math.Sin(t * 8) * 5), 0xFF8A3A, 50, 0.3);
        _near.Cross(art, t, Dark, 5, 2700, -24, 504, 203, 7, 5);
        Life.Embers(art, t, 60, 0, 480, 220, 230, 12);
        Life.Blown(art, t, 8, 40, 14, [0x24131F, 0xC9CED6], 8);
    }
}

/// <summary>Blood Harvest: the infected in the corn, the windmill, crows, the train on the bridge and something in the barn.</summary>
internal sealed class BloodHarvestScene : LivingScene
{
    private static readonly Shade Field = new(0x43143A, 0xB04A4C, 1), Corn = new(0x210C2A, 0xD9704E, -1), Yard = new(0x1D0A26, 0xD9704E, -1);
    private SceneSprite _bird = null!;
    private Commons _far = null!, _porch = null!, _near = null!;

    public override string Id => "blood_harvest";
    public override string Name => "Blood Harvest";
    public override int Song => 5;
    public override SideDecor Side { get; } = new BarnSide();
    protected override double Wind => 1.8;

    protected override void LoadMore()
    {
        _bird = SceneArt.Sprite("Pixel/vida/cuervo", 4);
        (_far, _porch, _near) = (Commons.Of(17), Commons.Of(22), Commons.Of(27));
    }

    protected override void Far(PixelCanvas art, double t)
    {
        Life.Birds(art, _bird, t, 40, 15, 12, 7);
        var s = Life.Loop(t + 5, 24);                              // freight train over the bridge
        if (s < 17)
        {
            for (var k = 0; k < 9; k++)
            {
                var x = 500 - (s * 22) + (k * 21);
                if (x > 296)
                {
                    var y = 139 - ((x - 300) * 0.044);
                    art.Box(x, y, 19, 8, k == 0 ? 0x2B1032u : 0x3D1638u);
                    art.Box(x, y, 19, 1, 0xA04A50);
                    art.Box(x + 4, y + 2, 3, 3, k % 3 == 0 ? 0xFFD070u : 0x5A2448u);
                    art.Box(x + 3, y + 8, 3, 1, 0x1D0A26);
                    art.Box(x + 13, y + 8, 3, 1, 0x1D0A26);
                }
            }

            if (500 - (s * 22) > 296)
            {
                Life.Smoke(art, t, 503 - (s * 22), 128, 30, 60, 0x4A1C3E, 150, 5, 7);
            }
        }

        _far.Cross(art, t, Field, 12, 1500, -14, 494, 187, 4, 3);     // far away in the fields, some against the sun
        Life.Fog(art, t, 162, 22, 0xFFB06A, 34);
    }

    protected override void Middle(PixelCanvas art, double t)
    {
        Windows(art, Back, t);
        Shade room = new(0x6A3040, 0x6A3040);
        _porch.Cross(art, t, room, 2, 1650, 108, 160, 176, 3.5, 0, Back.IsPane);
        _porch.Draw(art, _porch.Pacing(t, 1661, 110, 160, 4), 180, Yard);
        Life.Smoke(art, t, 154, 112, 50, 24, 0x5C3A58, 130, 4, 2);
        Windmill(art, t);
        Barn(art, t);
        for (var k = 0; k < 7; k++)                                    // the heads and arms that stick out of the corn
        {
            var one = k < 4 ? _near.Pacing(t, 1700 + (k * 11), -20, 98, 3.5) : _near.Pacing(t, 1700 + (k * 11), 414, 500, 3.5);
            _near.Draw(art, one, 194, Corn);
        }

        for (var k = 0; k < 96; k++)                                   // the corn moves in waves
        {
            var x = k < 44 ? k * 2.3 : 408 + ((k - 44) * 1.45);
            var h = 17 + (Life.Chance(k) * 14);
            var bend = Math.Sin((t * 1.5) - (x * 0.035)) * 3.2;
            art.Line(x, 197, x + bend, 197 - h, k % 3 == 0 ? 0x7A4A38u : 0x5B2F3Au);
            art.Line(x + (bend * 0.5), 197 - (h * 0.5), x + (bend * 0.5) + (k % 2 == 0 ? 5 : -5), 197 - (h * 0.62) + 3, 0x8F5A3A);
            art.Box(x + bend, 194 - h, 1, 4, 0xD98A4A);
            if (k % 4 == 0)
            {
                art.Box(x + (bend * 0.6) + 1, 197 - (h * 0.6), 2, 4, 0xFFC45C);
            }
        }

        _near.Cross(art, t, Yard, 5, 1800, -24, 504, 197, 6);           // at the fence
    }

    private static void Windmill(PixelCanvas art, double t)
    {
        for (var k = 0; k < 10; k++)
        {
            var a = (t * 0.8) + (Math.Sin(t * 0.3) * 0.8) + (k * Math.PI / 5);
            double c = Math.Cos(a), d = Math.Sin(a);
            art.Line(204 + (c * 5), 90 + (d * 5), 204 + (c * 22), 90 + (d * 22), 0x2B1032, 2);
            art.Line(204 + (c * 11) - (d * 2), 90 + (d * 11) + (c * 2), 204 + (c * 21) - (d * 3), 90 + (d * 21) + (c * 3), 0x7D3850);
        }

        art.Disc(204, 90, 3, 0x2B1032);
        art.Line(204, 90, 224, 92, 0x2B1032);
        art.Box(222, 87, 8, 9, 0x4A1C3E);
    }

    /// <summary>Something looks out of the dark of the barn and blinks; when the light changes there are three.</summary>
    private void Barn(PixelCanvas art, double t)
    {
        for (var k = 0; k < 3; k++)
        {
            var one = _near.Pacing(t, 1690 + (k * 7), 272, 297, 2.5);
            _near.Draw(art, one, 195, new Shade(0x0E0614, 0x3A1C34, one.Left ? -1 : 1));
        }

        var s = Life.Loop(t, 13);
        if (s is > 4 and < 9 && !(s is > 6 and < 6.14 or > 7.6 and < 7.72))
        {
            var look = s is > 5.4 and < 7 ? 3 : 0;
            art.Box(274 + look, 164, 2, 2, 0xFFD27A);
            art.Box(279 + look, 164, 2, 2, 0xFFD27A);
            art.Veil(272 + look, 163, 11, 4, 0xFFB03A, 40);
        }
    }

    protected override void Near(PixelCanvas art, double t)
    {
        Life.Blown(art, t, 40, 24, 15, [0xFF9D4D, 0xE2603F, 0xFFCD53, 0xB4433F], 2);
        for (var k = 0; k < 3; k++)                                    // crows: one on the scarecrow and two on the fence
        {
            var (x, y) = k == 0 ? (86, 169) : k == 1 ? (391, 170) : (417, 170);
            var peck = Life.Chance((int)(t * 1.1) + (k * 17)) > 0.62;
            art.Box(x, y - 4, 6, 3, 0x1A0C20);
            art.Box(x - 2, peck ? y - 3 : y - 6, 3, 3, 0x1A0C20);
            art.Box(x - 3, peck ? y - 1 : y - 5, 1, 1, 0xD98A4A);
            art.Box(x + 6, y - 3, 2, 1, 0x1A0C20);
            art.Box(x + 2, y - 1, 1, 1, 0x1A0C20);
        }

        Life.Fog(art, t, 184, 18, 0xFFB06A, 26, 1.4);
    }
}

/// <summary>The Last Stand: the lighthouse turning over the sea, the infected around the house and between the pines, waves and a boat that answers.</summary>
internal sealed class LastStandScene : LivingScene
{
    /// <summary>How fast the light of the lighthouse turns.</summary>
    private const double Spin = 0.62;

    private static readonly Shade Cliff = new(0x0B1722, 0x8FB8A0, -1), Dark = new(0x07111A, 0x5F8A84, -1);
    private SceneSprite _boat = null!, _bird = null!;
    private Commons _tiny = null!, _far = null!, _near = null!;

    public override string Id => "last_stand";
    public override string Name => "The Last Stand";
    public override int Song => 1;
    public override SideDecor Side { get; } = new LighthouseSide();
    protected override double Wind => 1.7;

    /// <summary>Where the light points when it comes towards us: from 1 (right) to -1 (left), 0 in our eyes. Null when it looks away.</summary>
    internal static double? Towards(double t) => Math.Sin(t * Spin) > 0 ? Math.Cos(t * Spin) : null;

    protected override void LoadMore()
    {
        _boat = SceneArt.Sprite("Escenas/cosas/bote", 1);
        _bird = SceneArt.Sprite("Pixel/vida/cuervo", 4);
        (_tiny, _far, _near) = (Commons.Of(11), Commons.Of(17), Commons.Of(27));
    }

    protected override void Sky(PixelCanvas art, double t)
    {
        Life.Stars(art, t, 60, 74, 17, 0xF4F3D0);
        Life.ShootingStar(art, t, 12, 3);
    }

    protected override void Far(PixelCanvas art, double t)
    {
        Life.Birds(art, _bird, t, 88, 12, 5, 51);
        art.Mirror(159, 38, t, 0x12384C, 84, 1.7, 2.6);
        Life.Glints(art, t, 128, 160, 196, 60, 40, 0xF6F3D0, 8);
        var bob = Math.Sin(t * 1.4) > 0 ? 1 : 0;
        art.Box(196, 168 + bob, 5, 6, 0x8A3A36);                        // a buoy
        art.Box(198, 163 + bob, 1, 5, 0x27343F);
        art.Veil(192, 174, 13, 1, 0xC9E8D8, 120);
        if (Life.Loop(t, 2.6) < 0.5)
        {
            art.Box(198, 162 + bob, 1, 1, 0xFFE08A);
            art.Glow(198, 162 + bob, 12, 0xFFE08A, 120);
        }

        var x = -70 + Life.Loop(t * 6, 640);
        art.Draw(_boat, 0, x, 147 + bob, true);
        art.Veil(x - 6, 175, 60, 1, 0xC9E8D8, 120);
        if (Life.Loop(t, 3.4) is < 0.25 or > 0.5 and < 0.7)            // it signals to the shore
        {
            art.Glow(x + 14, 148 + bob, 26, 0xFF7A6A, 140);
        }

        for (var k = 0; k < 9; k++)                                     // slow waves
        {
            var a = Life.Loop((t * 0.07) + (k / 9.0), 1);
            var w = 60 + (int)(a * 90);
            art.Veil(Life.Loop((k * 137) + (t * 3), 560) - 80, 162 + (a * a * 32), w, 1, 0x9FD0C4, 90);
        }

        for (var k = 0; k < 20; k++)                                    // the shadow of the cliff on the water
        {
            art.Veil(222 + (k * 0.5) + (Math.Sin((k * 0.9) + (t * 2.1)) * 3), 176 + k, 60, 1, 0x0D2434, 130);
        }
    }

    protected override void Middle(PixelCanvas art, double t)
    {
        Windows(art, Back, t);
        Shade room = new(0x4A3A34, 0x4A3A34);
        _far.Cross(art, t, room, 2, 2800, 342, 406, 158, 3, 0, Back.IsPane);
        Life.Smoke(art, t, 383, 111, 50, 30, 0x6D8A90, 110, 4, 21);
        var turn = Math.Cos(t * Spin);
        var facing = Towards(t) is not null;                             // half of the time it comes towards us
        art.Beam(331, 54, turn > 0 ? 0.02 : Math.PI - 0.02, 0.045 + (facing ? 0.05 : 0.01), 60 + (Math.Abs(turn) * 400), 0xFFF6C0, facing ? 150 : 90);
        art.Glow(331, 54, facing ? 26 + ((1 - Math.Abs(turn)) * 60) : 20, 0xFFF6C0, facing ? 150 : 90);
        _tiny.Draw(art, _tiny.Pacing(t, 2831, 319, 343, 3), 62, Cliff);  // on the gallery, against the light
        for (var k = 0; k < 6; k++)                                       // around the house
        {
            var seed = 2840 + (k * 5);
            var from = 264 + (k * 22);
            _far.Draw(art, k == 4 ? Commons.Waiting(t, seed, 374, Act.Beat) : _far.Pacing(t, seed, from, from + 48, 4), 160 + (k % 2), Cliff);
        }

        for (var k = 0; k < 26; k++)                                      // foam on the rocks
        {
            var a = Life.Loop((t * 0.5) + Life.Chance(k), 1);
            art.Veil(236 + (Life.Chance(k + 30) * 180), 194 - (Math.Sin(a * Math.PI) * 9 * Life.Chance(k + 60)), 2 + (k % 3), 1, 0xDDF4E4, (int)(200 * (1 - a)));
        }

        _near.Cross(art, t, Dark, 8, 2900, -20, 500, 197, 6);             // between the pines
    }

    protected override void Near(PixelCanvas art, double t)
    {
        Lamps(art, Front, SceneLight.Bulb, (_, _) => Math.Sin(t * 17) > -0.8);
        _near.Cross(art, t, Dark, 3, 3000, -24, 504, 201, 8, 3);
        Life.Fog(art, t, 182, 20, 0x8FB8A8, 24);
        Life.Fireflies(art, t, 26, 130, 240, 0xE9FF8A, 77);
        if (Towards(t) is { } turn && Math.Abs(turn) < 0.35)              // the light sweeps the clearing
        {
            art.Glow(240 + (turn * 700), 216, 170, 0xFFF6C0, 46, 0.3);
        }
    }
}
