namespace ModLoader.App.Infrastructure.Scenes;

// What happens in each place. The positions match the art of scripts/arte/escenarios.py; times are in seconds.

/// <summary>Dead Center: the atrium of the mall, with its stairs moving, the stock car and pigeons under the skylight.</summary>
internal sealed class DeadCenterScene : LivingScene
{
    private SceneSprite _bird = null!;

    public override string Id => "dead_center";
    public override string Name => "Dead Center";
    public override int Song => 1;
    public override SideDecor Side { get; } = new MallSide();

    protected override void LoadMore() => _bird = SceneArt.Sprite("Pixel/vida/cuervo", 4);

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

        foreach (var (x, lean) in ((int, double)[])[(150, -0.16), (240, 0), (330, 0.16)])
        {
            var alpha = 34 + (int)(Math.Sin((t * 0.4) + x) * 10);
            art.Beam(x, 30, (-Math.PI / 2) + lean, 0.16, 190, 0xFFF3C8, alpha);
        }
    }

    protected override void Near(PixelCanvas art, double t)
    {
        Lamps(art, Front, SceneLight.Bulb, (_, k) => (k + (int)(t * 6)) % 3 > 0);
        for (var k = 0; k < 46; k++)                       // dust in the light
        {
            var y = Life.Loop((Life.Chance(k) * 200) + (t * (3 + (Life.Chance(k + 9) * 5))), 190);
            var x = 110 + (Life.Chance(k + 30) * 260) + (Math.Sin((t * 0.6) + k) * 9);
            art.Veil(x, y, 1, 1, 0xFFF8DC, 90 + (int)(Math.Sin((t * 2) + k) * 70));
        }

        var shine = Life.Loop(t, 6);                       // a glint runs along the car
        if (shine < 0.9)
        {
            for (var k = 0; k < 22; k++)
            {
                art.Veil(188 + (shine * 108) - (k * 0.5), 164 + k, 3, 1, 0xFFFFFF, 90);
            }
        }

        if (Life.Loop(t, 9) is > 6 and < 8.4)              // a lamp short-circuits
        {
            for (var k = 0; k < 16; k++)
            {
                var a = Life.Loop((t * 1.9) + Life.Chance(k), 1);
                art.Box(431 + ((Life.Chance(k + 7) - 0.5) * 34 * a), 62 + (a * a * 70), a < 0.3 ? 2 : 1, 1, k % 2 == 0 ? 0xFFF6C8u : 0xFFB43Au);
            }
        }

        Life.Blown(art, t, 7, 14, 9, [0xFFF6E0, 0xC8394A, 0x7DB8E8], 70);
    }
}

/// <summary>Dark Carnival: the Ferris wheel, the roller coaster train, the bulb sign and fireworks.</summary>
internal sealed class DarkCarnivalScene : LivingScene
{
    private static readonly uint[] Cabins = [0xFF5F6D, 0xFFD23D, 0x5FD0E8, 0x8DE07A, 0xC98AF0, 0xFF9A4D];
    private readonly double[] _track = new double[PixelCanvas.Width + 1];
    private SceneSprite _cart = null!;

    public override string Id => "dark_carnival";
    public override string Name => "Dark Carnival";
    public override int Song => 2;
    public override SideDecor Side { get; } = new TentSide();

    protected override void LoadMore()
    {
        _cart = SceneArt.Sprite("Escenas/cosas/vagon", 1);
        for (var x = 0; x < _track.Length; x++)            // the same curve as montana() in the art
        {
            var t = (double)x / PixelCanvas.Width;
            _track[x] = 128 - (42 * Bump(t, 0.16, 0.11)) - (60 * Bump(t, 0.74, 0.1)) + (26 * Bump(t, 0.4, 0.1)) + (12 * Math.Sin(t * 9));
        }

        static double Bump(double t, double at, double wide) => Math.Exp(-((t - at) / wide) * ((t - at) / wide));
    }

    protected override void Far(PixelCanvas art, double t)
    {
        Life.Stars(art, t, 46, 60, 3);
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
        var turn = t * 0.21;
        for (var k = 0; k < 180; k++)
        {
            var a = k * Math.PI / 90;
            art.Box(cx + (Math.Cos(a) * r), cy + (Math.Sin(a) * r), 2, 2, Iron);
            art.Box(cx + (Math.Cos(a) * (r - 7)), cy + (Math.Sin(a) * (r - 7)), 1, 1, 0xC76A86);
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

            art.Box(x - 1, y, 3, 3, (k + (int)(t * 3)) % 2 == 0 ? 0xFFF0B0u : 0xFF8AA0u);
            art.Box(x - 4, y + 3, 9, 2, 0x351445);
            art.Box(x - 4, y + 5, 9, 5, Cabins[k % Cabins.Length]);
            art.Box(x - 3, y + 6, 7, 2, 0xFFF3CF);
            art.Box(x - 4, y + 10, 9, 1, 0x351445);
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
        for (var k = 0; k < 6; k++)                        // balloons that got away
        {
            var a = Life.Loop((t * 0.035) + (k * 0.173), 1);
            double x = 40 + (k * 78) + (Math.Sin((t * 0.9) + (k * 2)) * 8), y = 196 - (a * 220);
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

/// <summary>Swamp Fever: still water with everything upside down, an alligator, fish, fireflies and mist.</summary>
internal sealed class SwampFeverScene : LivingScene
{
    private SceneSprite _bird = null!, _alligator = null!;

    public override string Id => "swamp_fever";
    public override string Name => "Swamp Fever";
    public override int Song => 3;
    public override SideDecor Side { get; } = new CabinSide();

    protected override void LoadMore()
    {
        _bird = SceneArt.Sprite("Pixel/vida/cuervo", 4);
        _alligator = SceneArt.Sprite("Escenas/cosas/caiman", 1);
    }

    protected override void Far(PixelCanvas art, double t)
    {
        Life.Birds(art, _bird, t, 34, 13, 6, 4);
        Life.Fog(art, t, 128, 26, 0xCFE3A6, 34, 0.8);
    }

    protected override void Middle(PixelCanvas art, double t)
    {
        Windows(art, Back, t);
        var lamp = Math.Sin(t * 13) > 0.94 || Life.Loop(t, 7) < 0.12;
        Lamps(art, Back, SceneLight.Bulb, (_, _) => !lamp);
        if (!lamp)
        {
            art.Glow(248, 128, 26, 0xFFD878, 60);
        }

        Life.Smoke(art, t, 280, 76, 60, -26, 0xBFD9B8, 120, 4);
        art.Mirror(170, 27, t, 0x1F5B58, 96, 1.5, 2.2);
        Life.Glints(art, t, 300, 171, 194, 90, 26, 0xF4F0B4, 12);
        Life.Glints(art, t, 230, 171, 194, 440, 30, 0x8FCBA8, 90);

        var x = 500 - Life.Loop(t * 9, 640);               // the alligator goes under now and then
        var under = Life.Loop(t, 16) > 13.4;
        if (!under)
        {
            art.Draw(_alligator, 0, x, 178);
        }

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
        Life.Fireflies(art, t, 34, 60, 236, 0xE9FF8A, 21);
    }
}

/// <summary>Hard Rain: a real downpour, lightning, the flooded street and the neon that fails.</summary>
internal sealed class HardRainScene : LivingScene
{
    /// <summary>Seconds between bolts.</summary>
    private const double Storm = 7.5;

    private SceneSprite _car = null!;

    public override string Id => "hard_rain";
    public override string Name => "Hard Rain";
    public override int Song => 4;
    public override SideDecor Side { get; } = new MetalSide();

    /// <summary>The bolt lights everything now, also the side menu.</summary>
    internal static bool IsLightning(double t) => Life.IsBolt(t, Storm);

    protected override void LoadMore() => _car = SceneArt.Sprite("Escenas/cosas/coche", 1);

    protected override void Far(PixelCanvas art, double t)
    {
        Life.Bolt(art, t, Storm, 5, 176);
        Life.Rain(art, t * 0.8, 120, 0.5, 0x5B8C88, 0x5B8C88);
    }

    protected override void Middle(PixelCanvas art, double t)
    {
        Windows(art, Back, t);
        Lamps(art, Back, SceneLight.Bulb, (_, _) => Life.Loop(t, 1.8) < 0.9);
        Life.Smoke(art, t, 112, 16, 34, -90, 0x7D9490, 130, 6, 3);
    }

    protected override void Near(PixelCanvas art, double t)
    {
        Neon(art, Front, t);
        Lamps(art, Front, SceneLight.Bulb, (lamp, k) => lamp.Y > 80 || (k + (int)(t * 6)) % 3 > 0);
        art.Glow(249, 54, 74, 0xFF7A4A, 40);
        foreach (var x in (int[])[186, 444])               // street lamps through the rain
        {
            art.Beam(x, 92, -Math.PI / 2, 0.42, 108, 0xFFF0B8, 52);
        }

        art.Beam(152, 188, -0.05, 0.13, 120, 0xFFF2B8, 90);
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

        art.Wet(PixelCanvas.Ground + 4, 62, t, 96);
        Life.Splashes(art, t, 54, PixelCanvas.Ground + 4, 266, 0xCFE8DC);
        Life.Blown(art, t * 2.4, 6, 90, 40, [0x4F6B4A, 0x7A8A52], 40);
        Life.Rain(art, t, 270, 0.42, 0x7FA8A4, 0xCFE8E0);
        if (IsLightning(t))
        {
            art.Flash(0xD9F4EC, 44);
        }
    }
}

/// <summary>The Parish: the river at sunset, jets over the bridge, the boat, pigeons and an explosion now and then.</summary>
internal sealed class ParishScene : LivingScene
{
    private SceneSprite _bird = null!, _jet = null!, _boat = null!;

    public override string Id => "the_parish";
    public override string Name => "The Parish";
    public override int Song => 5;
    public override SideDecor Side { get; } = new FrenchSide();

    protected override void LoadMore()
    {
        _bird = SceneArt.Sprite("Pixel/vida/cuervo", 4);
        _jet = SceneArt.Sprite("Escenas/cosas/caza", 1);
        _boat = SceneArt.Sprite("Escenas/cosas/bote", 1);
    }

    private static double Blast(double t) => Life.Loop(t, 22) - 8.6;

    protected override void Far(PixelCanvas art, double t)
    {
        Life.Smoke(art, t, 188, 158, 110, 60, 0x5B3A55, 120, 7, 2);
        Life.Smoke(art, t * 0.9, 330, 158, 90, 54, 0x6E4560, 100, 5, 8);
        Life.Birds(art, _bird, t, 58, 17, 9, 14);
        var pass = Life.Loop(t, 22);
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
        art.Draw(_boat, 0, 480 - Life.Loop(t * 7, 600), 150 + (Math.Sin(t * 1.2) > 0 ? 1 : 0));
        Life.Glints(art, t, 262, 161, 195, 100, 44, 0xFFF0B8, 33);
    }

    protected override void Middle(PixelCanvas art, double t)
    {
        Lamps(art, Back, SceneLight.Bulb, (_, _) => Life.Loop(t, 1.6) < 0.8);
        var e = Blast(t);
        if (e is > 0 and < 5)                               // the bombing run reaches the bridge
        {
            if (e < 0.9)
            {
                art.Glow(174, 140, 70, 0xFFC45C, (int)(200 * (1 - e)));
            }

            for (var k = 0; k < 60; k++)
            {
                double a = Life.Chance(k) * Math.PI * 2, r = (8 + (Life.Chance(k + 70) * 34)) * (1 - Math.Exp(-e * 3.4));
                var size = e < 0.4 ? 7 : e < 1.4 ? 5 : 3;
                var color = e < 0.18 ? 0xFFFFFFu : e < 0.8 ? k % 2 == 0 ? 0xFFD23Du : 0xFF8A3Du : e < 1.7 ? k % 2 == 0 ? 0xD9553Du : 0x6B3F50u : 0x5B3A55u;
                art.Veil(174 + (Math.Cos(a) * r), 142 - Math.Abs(Math.Sin(a) * r * 1.4) - (e * 8), size, size, color, e < 1.7 ? 255 : (int)(180 * (5 - e) / 3.3));
            }

            for (var k = 0; k < 18; k++)                    // pieces falling in the water
            {
                var x = 174 + ((Life.Chance(k + 9) - 0.5) * 120 * Math.Min(e, 1.6));
                var y = 142 - (e * 60 * Life.Chance(k + 21)) + (e * e * 44);
                if (y < 194)
                {
                    art.Box(x, y, 2, 2, 0x4A2F55);
                }
            }
        }
    }

    protected override void Near(PixelCanvas art, double t)
    {
        Windows(art, Front, t);
        Lamps(art, Front, SceneLight.Bulb, (_, k) => k % 2 == 0 || Life.Loop(t, 9) > 0.3);
        foreach (var x in (int[])[151, 331])
        {
            art.Glow(x, 115, 30, 0xFFE7A0, 66);
        }

        var hop = (int)(t * 1.5);                            // pigeons on the ground
        for (var k = 0; k < 5; k++)
        {
            double x = 196 + (k * 21) + (Life.Chance(hop + (k * 9)) * 6), y = 201 + (k % 3 * 5);
            art.Box(x, y, 4, 2, 0x4A4560);
            art.Box(x + 3, y - (Life.Chance(hop + k) > 0.5 ? 2 : 0), 2, 2, 0x6D6A8C);
            art.Box(x + 1, y + 2, 1, 1, 0xC9685A);
        }

        Life.Embers(art, t, 34, 0, 480, 210, 210, 5);
        var e = Blast(t);
        if (e is > 0 and < 0.22)
        {
            art.Flash(0xFFDB89, 70);
        }
    }
}

/// <summary>No Mercy: searchlights, the news helicopter over the roof, crows on the cables and steam from the vents.</summary>
internal sealed class NoMercyScene : LivingScene
{
    private const double Lap = 28;
    private SceneSprite _helicopter = null!, _bird = null!;

    public override string Id => "no_mercy";
    public override string Name => "No Mercy";
    public override int Song => 4;
    public override SideDecor Side { get; } = new HospitalSide();

    protected override void LoadMore()
    {
        _helicopter = SceneArt.Sprite("Escenas/cosas/helicoptero", 4);
        _bird = SceneArt.Sprite("Pixel/vida/cuervo", 4);
    }

    private static (double X, double Y, bool Hovers) Helicopter(double t)
    {
        var s = Life.Loop(t, Lap);
        var x = 520 - (Life.Ease(s, 2, 9) * 252) - (Life.Ease(s, 17, 24) * 360);
        return (x, 20 + (Math.Sin(t * 1.5) * 2) + (Life.Ease(s, 7, 10) * 6) - (Life.Ease(s, 16.5, 19) * 12), s is > 8.6 and < 17);
    }

    protected override void Far(PixelCanvas art, double t)
    {
        Life.Stars(art, t, 30, 44, 60, 0xCFE8E4);
        var glow = Life.Loop(t, 11);                        // sheet lightning far away
        if (glow < 0.5 && Math.Sin(glow * 60) > 0)
        {
            art.Glow(120 + (Life.Chance((int)(t / 11)) * 260), 118, 130, 0xBFE6E0, 100, 0.45);
        }

        art.Beam(190, 190, (Math.PI / 2) + (Math.Sin(t * 0.42) * 0.62), 0.05, 230, 0xDDF4E4, 96);
        art.Beam(362, 190, (Math.PI / 2) + (Math.Sin((t * 0.36) + 2) * 0.55), 0.05, 230, 0xDDF4E4, 96);
        Life.Birds(art, _bird, t, 96, 11, 5, 80);
    }

    protected override void Middle(PixelCanvas art, double t)
    {
        Windows(art, Back, t);
        Neon(art, Back, t);
        Lamps(art, Back, SceneLight.Bulb, (lamp, k) => lamp.Y < 40 ? Life.Loop(t, 1.7) < 0.85 : (k + (int)(t * 4)) % 5 > 0);
        art.Glow(234, 82, 30, 0xFF5A6A, 40);
        var (x, y, hovers) = Helicopter(t);
        if (hovers)
        {
            art.Beam(x + 14, y + 20, -Math.PI / 2 + (Math.Sin(t * 0.8) * 0.3), 0.15, 178, 0xFFF6D6, 130);
        }

        art.Draw(_helicopter, (int)(t * 24), x, y);
        if (Life.Loop(t, 1) < 0.5)
        {
            art.Box(x + 58, y + 5, 2, 2, 0xFF4D5E);
        }

        // Crows sit on the cable until the helicopter comes
        var s = Life.Loop(t, Lap);
        for (var k = 0; k < 7; k++)
        {
            double at = (36 + (k * 17) + (Life.Chance(k) * 6)) / 392, cx = at * 392, cy = 64 - (at * 2) + (200 * at * (1 - at));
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

        Life.Fog(art, t, 172, 24, 0x7FA8B8, 26, 1.1);
    }
}

/// <summary>El metro: the train arrives, waits and leaves; lamps fail, papers fly and a rat crosses.</summary>
internal sealed class SubwayScene : LivingScene
{
    private const double Lap = 22;
    private SceneSprite _train = null!, _rat = null!;

    public override string Id => "el_metro";
    public override string Name => "El metro de No Mercy";
    public override int Song => 2;
    public override SideDecor Side { get; } = new StationSide();

    protected override void LoadMore()
    {
        _train = SceneArt.Sprite("Escenas/cosas/tren", 1);
        _rat = SceneArt.Sprite("Escenas/cosas/rata", 2);
    }

    /// <summary>Where the first car is and how fast it goes; null while the tunnel is empty.</summary>
    internal static (double X, double Speed)? Train(double t)
    {
        var s = Life.Loop(t, Lap);
        if (s is < 3 or > 19)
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
            var s = Life.Loop(t, Lap);
            if (s is > 1.2 and < 3)                           // its headlights arrive first
            {
                art.Veil(300, 140, 180, 56, 0xFFF0B8, (int)((s - 1.2) * 60));
            }

            return;
        }

        for (var x = train.X; x < PixelCanvas.Width; x += _train.Width)
        {
            art.Draw(_train, 0, x, 90 + (train.Speed > 20 && Math.Sin((t * 26) + x) > 0.4 ? 1 : 0));
        }

        if (train.Speed > 60)
        {
            for (var k = 0; k < 14; k++)
            {
                art.Veil(Life.Loop((k * 71) - (t * 700), 560) - 60, 96 + (Life.Chance(k) * 84), 40, 1, 0xFFFFFF, 70);
            }
        }

        if (train.Speed is > 4 and < 160)                    // sparks when braking
        {
            Life.Embers(art, t * 9, 12, train.X + 40, 160, 190, 16, 3);
        }
    }

    protected override void Middle(PixelCanvas art, double t)
    {
        Neon(art, Back, t);
        Life.Smoke(art, t, 420, 194, 46, 20, 0x9FB4C0, 80, 6, 4);
    }

    protected override void Near(PixelCanvas art, double t)
    {
        var flicker = Life.Loop(t, 12) < 0.09 || Life.Loop(t, 12) is > 0.22 and < 0.3;
        foreach (var x in (int[])[116, 262, 408])
        {
            art.Beam(x, 58, -Math.PI / 2, 0.36, 146, 0xF0FFD8, flicker && x == 262 ? 0 : 40);
        }

        var speed = Train(t)?.Speed ?? 0;
        if (Train(t) is not null)                             // light of the windows running on the platform
        {
            for (var k = 0; k < 4; k++)
            {
                art.Glow(Life.Loop((k * 130) + Train(t)!.Value.X, 560) - 40, 206, 54, 0xFFD98A, 60, 0.18);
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

/// <summary>Dead Air: the airport on fire, the tower light going round and one more plane that comes in burning.</summary>
internal sealed class DeadAirScene : LivingScene
{
    private SceneSprite _bird = null!, _jet = null!;

    public override string Id => "dead_air";
    public override string Name => "Dead Air";
    public override int Song => 5;
    public override SideDecor Side { get; } = new HangarSide();

    protected override void LoadMore()
    {
        _bird = SceneArt.Sprite("Pixel/vida/cuervo", 4);
        _jet = SceneArt.Sprite("Escenas/cosas/caza", 1);
    }

    protected override void Far(PixelCanvas art, double t)
    {
        Life.Smoke(art, t * 0.8, 230, 176, 170, 90, 0x2A1322, 190, 10, 6);
        Life.Smoke(art, t * 0.7, 16, 150, 150, 80, 0x2A1322, 170, 9, 1);
        var s = Life.Loop(t, 19);
        double x = 500 - (s * 74), y = 14 + (s * s * 3.1);
        if (y < 172)
        {
            for (var k = 0; k < 44; k++)
            {
                var size = 3 + (k / 7);
                art.Veil(x + 44 + (k * 4), y + 5 - (k * (0.4 + (s * 0.05))) - (size / 2.0), size, size, k < 9 ? 0xFFB43Au : k < 16 ? 0xD9553Du : 0x3A1C2Au, 230 - (k * 4));
            }

            art.Draw(_jet, 0, x, y, true);
        }

        var hit = s - 7.15;                                      // and falls behind the terminal
        if (hit is > 0 and < 2.4)
        {
            art.Glow(500 - (7.15 * 74), 170, 110, 0xFFC45C, (int)(210 * (1 - (hit / 2.4))), 0.8);
        }

        Life.Birds(art, _bird, t, 60, 19, 7, 31);
    }

    protected override void Middle(PixelCanvas art, double t)
    {
        Windows(art, Back, t);
        Neon(art, Back, t);
        Lamps(art, Back, SceneLight.Bulb, (_, _) => Life.Loop(t, 1.4) < 0.7);
        var turn = Math.Cos(t * 1.1);                              // tower light seen from the side
        art.Beam(164, 74, turn > 0 ? 0.03 : Math.PI - 0.03, 0.05 + (Math.Abs(turn) * 0.03), 40 + (Math.Abs(turn) * 220), 0xFFF3C8, 120);
        if (Math.Abs(turn) < 0.16)
        {
            art.Glow(164, 74, 44, 0xFFF3C8, 150);
        }

        Life.Fire(art, t, 2, 146, 26, 22, 3);
        Life.Fire(art, t, 104, 146, 16, 14, 40);
    }

    protected override void Near(PixelCanvas art, double t)
    {
        Life.Smoke(art, t, 298, 150, 130, 70, 0x24101E, 200, 8, 9);
        Life.Fire(art, t, 290, 150, 16, 26, 77);
        Life.Fire(art, t, 372, 148, 20, 15, 120);
        Life.Fire(art, t, 204, 201, 14, 10, 150);
        Lamps(art, Front, SceneLight.Bulb, (lamp, _) => ((lamp.X / 47) + (int)(t * 5)) % 5 == 0);
        for (var k = 0; k < 10; k++)                                // runway lights that run
        {
            if ((k + (int)(t * 5)) % 5 == 0)
            {
                art.Glow(12 + (k * 47), 207, 16, 0x9FE8FF, 90, 0.4);
            }
        }

        art.Glow(300, 206, 120 + (Math.Sin(t * 8) * 5), 0xFF8A3A, 50, 0.3);
        Life.Embers(art, t, 60, 0, 480, 220, 230, 12);
        Life.Blown(art, t, 8, 40, 14, [0x24131F, 0xC9CED6], 8);
    }
}

/// <summary>Blood Harvest: the windmill, the corn in the wind, crows, the train on the bridge and something in the barn.</summary>
internal sealed class BloodHarvestScene : LivingScene
{
    private SceneSprite _bird = null!;

    public override string Id => "blood_harvest";
    public override string Name => "Blood Harvest";
    public override int Song => 3;
    public override SideDecor Side { get; } = new BarnSide();

    protected override void LoadMore() => _bird = SceneArt.Sprite("Pixel/vida/cuervo", 4);

    protected override void Far(PixelCanvas art, double t)
    {
        Life.Birds(art, _bird, t, 40, 15, 12, 7);
        var s = Life.Loop(t + 5, 24);                              // freight train over the bridge
        if (s < 15)
        {
            for (var k = 0; k < 9; k++)
            {
                var x = 500 - (s * 22) + (k * 21);
                if (x > 296)
                {
                    var y = 139 - ((x - 300) * 0.044);
                    art.Box(x, y, 19, 8, k == 0 ? 0x2B1032u : 0x3D1638u);
                    art.Box(x + 4, y + 2, 3, 3, k % 3 == 0 ? 0xFFD070u : 0x5A2448u);
                }
            }

            if (500 - (s * 22) > 296)
            {
                Life.Smoke(art, t, 503 - (s * 22), 128, 30, 60, 0x4A1C3E, 150, 4, 7);
            }
        }

        Life.Fog(art, t, 162, 22, 0xFFB06A, 34);
    }

    protected override void Middle(PixelCanvas art, double t)
    {
        Windows(art, Back, t);
        Life.Smoke(art, t, 150, 128, 50, 24, 0x5C3A58, 130, 3, 2);
        for (var k = 0; k < 10; k++)                                // windmill
        {
            var a = (t * (0.8 + (Math.Sin(t * 0.3) * 0.25))) + (k * Math.PI / 5);
            double c = Math.Cos(a), d = Math.Sin(a);
            art.Line(204 + (c * 5), 90 + (d * 5), 204 + (c * 22), 90 + (d * 22), 0x2B1032, 2);
            art.Line(204 + (c * 11) - (d * 2), 90 + (d * 11) + (c * 2), 204 + (c * 21) - (d * 3), 90 + (d * 21) + (c * 3), 0x7D3850);
        }

        art.Disc(204, 90, 3, 0x2B1032);
        art.Line(204, 90, 224, 92, 0x2B1032);
        art.Box(222, 87, 8, 9, 0x4A1C3E);

        var s = Life.Loop(t, 13);                                    // two eyes look out of the barn and blink
        if (s is > 4 and < 9 && !(s is > 6 and < 6.14 or > 7.6 and < 7.72))
        {
            var look = s is > 5.4 and < 7 ? 3 : 0;
            art.Box(274 + look, 168, 3, 2, 0xFFD27A);
            art.Box(284 + look, 168, 3, 2, 0xFFD27A);
            art.Veil(273 + look, 167, 15, 4, 0xFFB03A, 40);
        }

        for (var k = 0; k < 96; k++)                                   // the corn moves in waves
        {
            var x = k < 50 ? k * 4.4 : 352 + ((k - 50) * 2.9);
            if (x is > 98 and < 176)
            {
                continue;
            }

            var h = 19 + (Life.Chance(k) * 14);
            var bend = Math.Sin((t * 1.5) - (x * 0.035)) * 3.2;
            art.Line(x, 197, x + bend, 197 - h, k % 3 == 0 ? 0x7A4A38u : 0x5B2F3Au);
            art.Line(x + (bend * 0.5), 197 - (h * 0.5), x + (bend * 0.5) + (k % 2 == 0 ? 5 : -5), 197 - (h * 0.62) + 3, 0x8F5A3A);
            art.Box(x + bend, 194 - h, 1, 4, 0xD98A4A);
            if (k % 4 == 0)
            {
                art.Box(x + (bend * 0.6) + 1, 197 - (h * 0.6), 2, 4, 0xFFC45C);
            }
        }
    }

    protected override void Near(PixelCanvas art, double t)
    {
        Life.Blown(art, t, 40, 24, 15, [0xFF9D4D, 0xE2603F, 0xFFCD53, 0xB4433F], 2);
        for (var k = 0; k < 3; k++)                                    // crows on the fence
        {
            var x = 338 + (k * 37);
            var peck = Life.Chance((int)(t * 1.1) + (k * 17)) > 0.62;
            art.Box(x, 166, 6, 3, 0x1A0C20);
            art.Box(x - 2, peck ? 167 : 164, 3, 3, 0x1A0C20);
            art.Box(x - 3, peck ? 169 : 165, 1, 1, 0xD98A4A);
            art.Box(x + 6, 167, 2, 1, 0x1A0C20);
        }

        Life.Fog(art, t, 184, 18, 0xFFB06A, 26, 1.4);
    }
}

/// <summary>The Last Stand: the lighthouse turning over the sea, waves, a boat that answers and fireflies between the pines.</summary>
internal sealed class LastStandScene : LivingScene
{
    /// <summary>How fast the light of the lighthouse turns.</summary>
    private const double Spin = 0.62;

    private SceneSprite _boat = null!, _bird = null!;

    public override string Id => "last_stand";
    public override string Name => "The Last Stand";
    public override int Song => 1;
    public override SideDecor Side { get; } = new LighthouseSide();

    /// <summary>Where the light points when it comes towards us: from 1 (right) to -1 (left), 0 in our eyes. Null when it looks away.</summary>
    internal static double? Towards(double t) => Math.Sin(t * Spin) > 0 ? Math.Cos(t * Spin) : null;

    protected override void LoadMore()
    {
        _boat = SceneArt.Sprite("Escenas/cosas/bote", 1);
        _bird = SceneArt.Sprite("Pixel/vida/cuervo", 4);
    }

    protected override void Far(PixelCanvas art, double t)
    {
        Life.Stars(art, t, 60, 74, 17, 0xF4F3D0);
        Life.ShootingStar(art, t, 12, 3);
        Life.Birds(art, _bird, t, 88, 12, 5, 51);
        art.Mirror(159, 38, t, 0x12384C, 84, 1.7, 2.6);
        Life.Glints(art, t, 128, 160, 196, 60, 40, 0xF6F3D0, 8);
        var x = -70 + Life.Loop(t * 6, 640);
        var bob = Math.Sin(t * 1.4) > 0 ? 1 : 0;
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
    }

    protected override void Middle(PixelCanvas art, double t)
    {
        Windows(art, Back, t);
        var turn = Math.Cos(t * Spin);
        var facing = Towards(t) is not null;                             // half of the time it comes towards us
        art.Beam(331, 54, turn > 0 ? 0.02 : Math.PI - 0.02, 0.045 + (facing ? 0.05 : 0.01), 60 + (Math.Abs(turn) * 400), 0xFFF6C0, facing ? 150 : 90);
        art.Glow(331, 54, facing ? 26 + ((1 - Math.Abs(turn)) * 60) : 20, 0xFFF6C0, facing ? 150 : 90);
        for (var k = 0; k < 16; k++)                                      // foam on the rocks
        {
            var a = Life.Loop((t * 0.5) + Life.Chance(k), 1);
            art.Veil(258 + (Life.Chance(k + 30) * 150), 192 - (Math.Sin(a * Math.PI) * 9 * Life.Chance(k + 60)), 3, 1, 0xDDF4E4, (int)(200 * (1 - a)));
        }
    }

    protected override void Near(PixelCanvas art, double t)
    {
        Life.Fog(art, t, 182, 20, 0x8FB8A8, 24);
        Life.Fireflies(art, t, 26, 130, 240, 0xE9FF8A, 77);
        if (Towards(t) is { } turn && Math.Abs(turn) < 0.35)              // the light sweeps the clearing
        {
            art.Glow(240 + (turn * 700), 216, 170, 0xFFF6C0, 46, 0.3);
        }
    }
}
