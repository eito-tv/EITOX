namespace ModLoader.App.Infrastructure.Scenes;

/// <summary>Things that live in more than one scene: birds, rain, fog, fire… All of them depend only on the time.</summary>
internal static class Life
{
    private const int W = PixelCanvas.Width;
    private const uint White = 0xFFFFFF;

    /// <summary>Always the same «random» number 0-1 for the same <paramref name="n"/>.</summary>
    public static double Chance(int n)
    {
        unchecked
        {
            var h = (uint)n * 2654435761u;
            h = (h ^ (h >> 15)) * 2246822519u;
            h = (h ^ (h >> 13)) * 3266489917u;
            return (h ^ (h >> 16)) / 4294967296.0;
        }
    }

    /// <summary>Position inside a loop, never negative.</summary>
    public static double Loop(double value, double length) => value - (Math.Floor(value / length) * length);

    /// <summary>Soft step from 0 to 1 while <paramref name="t"/> goes from <paramref name="a"/> to <paramref name="b"/>.</summary>
    public static double Ease(double t, double a, double b)
    {
        var x = Math.Clamp((t - a) / (b - a), 0, 1);
        return x * x * (3 - (2 * x));
    }

    /// <summary>A flock crossing to the left.</summary>
    public static void Birds(PixelCanvas art, SceneSprite bird, double t, double y, double speed, int count, int seed)
    {
        for (var k = 0; k < count; k++)
        {
            var x = Loop(W + 40 + (k * 13) + (Chance(seed + k) * 22) - (t * speed), W + 260) - 60;
            art.Draw(bird, (int)((t * (6 + (k % 3))) + k), x, y + (Chance(seed + 50 + k) * 26) + (Math.Sin((t * 1.3) + k) * 2.5));
        }
    }

    public static void Stars(PixelCanvas art, double t, int count, int height, int seed, uint color = 0xFFF0C4)
    {
        for (var k = 0; k < count; k++)
        {
            var glow = Math.Sin((t * (0.7 + (Chance(seed + k) * 1.6))) + (k * 9));
            if (glow > -0.3)
            {
                art.Veil(Chance(seed + k + 500) * W, Chance(seed + k + 900) * height, glow > 0.95 ? 2 : 1, 1, color, glow > 0.5 ? 230 : 110);
            }
        }
    }

    public static void ShootingStar(PixelCanvas art, double t, double every, int seed)
    {
        var s = Loop(t, every);
        if (s < 0.7)
        {
            var turn = (int)Math.Floor(t / every);
            double x = 120 + (Chance(seed + turn) * 300) - (s * 210), y = 6 + (Chance(seed + turn + 9) * 30) + (s * 62);
            for (var k = 0; k < 16; k++)
            {
                art.Veil(x + (k * 2), y - (k * 0.6), k < 4 ? 2 : 1, 1, White, 240 - (k * 14));
            }
        }
    }

    /// <summary>Flat strips of mist moving at different speeds.</summary>
    public static void Fog(PixelCanvas art, double t, int y, int rows, uint color, int alpha, double speed = 1)
    {
        for (var k = 0; k < 9; k++)
        {
            var width = 90 + (k * 15 % 70);
            var x = Loop((k * 83) + (t * speed * (4 + (k % 4 * 2))), W + 220) - 180;
            var at = y + (k * 7 % rows);
            art.Veil(x + 10, at - 1, width - 34, 1, color, alpha / 2);
            art.Veil(x, at, width, 3, color, alpha);
            art.Veil(x + 16, at + 3, width - 46, 2, color, alpha * 2 / 3);
        }
    }

    /// <summary>Smoke going up from a point and bending with the wind.</summary>
    public static void Smoke(PixelCanvas art, double t, double x, double y, double height, double wind, uint color, int alpha, double size = 5, int seed = 0)
    {
        const int Puffs = 26;
        for (var k = 0; k < Puffs; k++)
        {
            var a = Loop((t * 0.13) + ((double)k / Puffs) + (Chance(seed + k) * 0.05), 1);
            var r = size * (0.35 + (a * 1.05)) * (0.8 + (Chance(seed + k + 60) * 0.4));
            var px = x + (wind * a * a) + (Math.Sin((t * 0.8) + (k * 2.4)) * size * 0.7 * a);
            var py = y - (a * height);
            Puff(art, px, py, r, color, (int)(alpha * 0.8 * Math.Min(1, a * 6) * (1 - a)));
        }
    }

    /// <summary>A round bit of smoke, with less of it on the side of the light.</summary>
    public static void Puff(PixelCanvas art, double cx, double cy, double r, uint color, int alpha)
    {
        for (var row = -(int)r; row <= r; row++)
        {
            var half = (int)Math.Sqrt((r * r) - (row * row));
            art.Veil(cx - half, cy + row, (half * 2) + 1, 1, color, alpha);
            if (row > -r / 3 && half > 2)
            {
                art.Veil(cx - half + 2, cy + row, (half * 2) - 1, 1, color, alpha / 3);
            }
        }
    }

    /// <summary>An explosion <paramref name="e"/> seconds old: balls of fire that swell, darken and go up as smoke for five seconds.</summary>
    public static void Explosion(PixelCanvas art, double e, double x, double y, double size, uint smoke, int seed)
    {
        if (e is <= 0 or > 5)
        {
            return;
        }

        if (e < 0.9)
        {
            art.Glow(x, y, size * 2.3, 0xFFC45C, (int)(210 * (1 - (e / 0.9))));
        }

        for (var k = 0; k < 24; k++)
        {
            var age = e - (Chance(seed + k) * 0.3);
            if (age <= 0)
            {
                continue;
            }

            double a = Chance(seed + k + 30) * Math.PI * 2, swell = 1 - Math.Exp(-age * 5);
            var far = size * (0.15 + (0.75 * Chance(seed + k + 60))) * swell;
            var r = size * (0.16 + (0.2 * Chance(seed + k + 90))) * swell * (1 + (age * 0.22));
            double px = x + (Math.Cos(a) * far) + (age * age * 1.6), py = y - (Math.Abs(Math.Sin(a)) * far) - (age * size * 0.2);
            var heat = age + (Chance(seed + k + 120) * 0.35);
            if (heat > 1.25)
            {
                Puff(art, px, py, r, smoke, (int)(150 * Math.Min(1, (5 - e) / 3)));
                continue;
            }

            var (rim, core) = heat < 0.2 ? (0xFFF0B0u, White) : heat < 0.5 ? (0xFFB43Au, 0xFFF0B0u) : heat < 0.85 ? (0xE2603Fu, 0xFFB43Au) : (0x7A343Cu, 0xD9553Du);
            art.Disc(px, py, r, rim);
            art.Disc(px - (r * 0.15), py + (r * 0.2), r * 0.6, core);
        }

        for (var k = 0; k < 22 && e < 2.2; k++)                 // burning bits
        {
            var a = Math.PI * (0.1 + (0.8 * Chance(seed + k + 150)));
            var v = size * (0.9 + (Chance(seed + k + 180) * 1.5));
            art.Box(x + (Math.Cos(a) * v * e), y - (Math.Sin(a) * v * e) + (e * e * size * 0.9), e < 0.7 ? 2 : 1, e < 0.7 ? 2 : 1, k % 3 == 0 ? 0xFFF0B0u : 0xFF8A3Du);
        }
    }

    /// <summary>Fire: tongues of square flames, bright below and dark on top.</summary>
    public static void Fire(PixelCanvas art, double t, double x, double y, int width, int height, int seed)
    {
        art.Glow(x + (width / 2.0), y - (height / 3.0), width + (height * 0.8) + (Math.Sin(t * 9) * 3), 0xFF8A2A, 70);
        for (var k = 0; k < width; k++)
        {
            var edge = Math.Sin(Math.PI * (k + 0.5) / width);
            var h = height * edge * (0.45 + (0.55 * Chance(seed + k + ((int)(t * 11) * 57)))) * (0.8 + (0.2 * Math.Sin((t * 7) + k)));
            art.Box(x + k, y - h, 1, (int)h + 1, 0xD9412A);
            art.Box(x + k, y - (h * 0.72), 1, (int)(h * 0.72) + 1, 0xFF8A2A);
            art.Box(x + k, y - (h * 0.4), 1, (int)(h * 0.4) + 1, 0xFFD23D);
            art.Box(x + k, y - (h * 0.14), 1, (int)(h * 0.14) + 1, 0xFFF6C8);
        }
    }

    /// <summary>Sparks floating up.</summary>
    public static void Embers(PixelCanvas art, double t, int count, double x, double width, double y, double height, int seed)
    {
        for (var k = 0; k < count; k++)
        {
            var a = Loop((t * (0.1 + (Chance(seed + k) * 0.13))) + Chance(seed + k + 40), 1);
            var px = x + (Chance(seed + k + 80) * width) + (Math.Sin((t * 1.4) + k) * 8 * a);
            art.Veil(px, y - (a * height), a < 0.3 && k % 4 == 0 ? 2 : 1, 1, k % 3 == 0 ? 0xFF6A3Du : 0xFFC45Cu, (int)(255 * (1 - a)));
        }
    }

    /// <summary>Rain in three depths, falling to the left.</summary>
    public static void Rain(PixelCanvas art, double t, int count, double slant, uint far, uint near)
    {
        for (var k = 0; k < count; k++)
        {
            var depth = k % 3;
            double speed = 260 + (depth * 110), fall = Loop((Chance(k) * 640) + (t * speed), PixelCanvas.Height + 30) - 20;
            var x = Loop((Chance(k + 700) * (W + 120)) - (fall * slant), W + 20) - 10;
            var color = depth == 0 ? far : near;
            for (var j = 0; j < 3 + (depth * 2); j++)
            {
                art.Veil(x - (j * slant), fall + j, 1, 1, color, 70 + (depth * 48));
            }
        }
    }

    /// <summary>Drops breaking on the ground.</summary>
    public static void Splashes(PixelCanvas art, double t, int count, int y0, int y1, uint color)
    {
        for (var k = 0; k < count; k++)
        {
            var turn = (t * 2.6) + Chance(k);
            var a = turn - Math.Floor(turn);
            if (a > 0.6)
            {
                continue;
            }

            var n = (k * 71) + ((int)Math.Floor(turn) * 13);
            double x = Chance(n) * W, y = y0 + (Chance(n + 5) * (y1 - y0)), r = 1 + (a * 7);
            art.Veil(x - r, y, (int)(r * 2), 1, color, (int)(190 * (0.6 - a) / 0.6));
            if (a < 0.24)
            {
                art.Veil(x - 2, y - 2 - (a * 9), 1, 1, color, 210);
                art.Veil(x + 2, y - 3 - (a * 7), 1, 1, color, 210);
            }
        }
    }

    /// <summary>Sun or moon on the water.</summary>
    public static void Glints(PixelCanvas art, double t, double cx, int y0, int y1, double spread, int count, uint color, int seed)
    {
        for (var k = 0; k < count; k++)
        {
            var depth = Chance(seed + k);
            if (Math.Sin((t * (1.4 + (depth * 1.7))) + (k * 3.1)) > 0.05)
            {
                var w = 2 + (int)(Chance(seed + k + 30) * (5 + (depth * 12)));
                art.Veil(cx + ((Chance(seed + k + 60) - 0.5) * spread * (0.5 + depth)) - (w / 2.0), y0 + (depth * (y1 - y0)), w, 1, color, 120 + (k % 3 * 45));
            }
        }
    }

    public static void Fireflies(PixelCanvas art, double t, int count, int y0, int y1, uint color, int seed)
    {
        for (var k = 0; k < count; k++)
        {
            var life = Loop((t * 0.45) + (Chance(seed + k) * 5), 3);
            if (life > 1.6)
            {
                continue;
            }

            var x = (Chance(seed + k + 20) * W) + (Math.Sin((t * 0.7) + k) * 12);
            var y = y0 + (Chance(seed + k + 40) * (y1 - y0)) + (Math.Sin((t * 1.1) + (k * 2)) * 6);
            if (life is > 0.3 and < 1.3)
            {
                art.Veil(x - 2, y, 6, 2, color, 60);
                art.Veil(x, y - 2, 2, 6, color, 60);
                art.Box(x, y, 2, 2, color);
            }
            else
            {
                art.Veil(x, y, 1, 1, color, 150);
            }
        }
    }

    /// <summary>Leaves or papers carried by the wind.</summary>
    public static void Blown(PixelCanvas art, double t, int count, double wind, double fall, uint[] colors, int seed)
    {
        for (var k = 0; k < count; k++)
        {
            var v = fall * (0.7 + (Chance(seed + k) * 0.8));
            var y = Loop((t * v) + (Chance(seed + k + 30) * 270), 278) - 4;
            var x = Loop((Chance(seed + k + 60) * 500) - (t * wind * (0.7 + (Chance(seed + k + 90) * 0.7))) + (Math.Sin((t * 2) + k) * 9), W + 20) - 10;
            var turned = Math.Sin((t * 5) + k) > 0;
            art.Box(x, y, turned ? 3 : 2, turned ? 1 : 2, colors[k % colors.Length]);
        }
    }

    public static void Fireworks(PixelCanvas art, double t, double[] at, double floor)
    {
        uint[] colors = [0xFFD23D, 0x7DF0FF, 0xFF8AD8, 0x8DFF9A, 0xFF7A5C];
        for (var k = 0; k < at.Length; k++)
        {
            const double Every = 4.2;
            double s = Loop(t + (k * 1.27), Every);
            var turn = (int)Math.Floor((t + (k * 1.27)) / Every);
            double x = at[k] + ((Chance((turn * 7) + k) - 0.5) * 60), y = 22 + (Chance((turn * 11) + k) * 40);
            var color = colors[(turn + k) % colors.Length];
            if (s < 0.8)
            {
                var up = floor - ((floor - y) * (1 - ((1 - (s / 0.8)) * (1 - (s / 0.8)))));
                art.Box(x, up, 1, 3, 0xFFF0C4);
                art.Veil(x, up + 3, 1, 6, 0xFFB45C, 130);
                continue;
            }

            var e = s - 0.8;
            if (e > 2.2)
            {
                continue;
            }

            if (e < 0.3)
            {
                art.Glow(x, y, 46, color, 90);
            }

            for (var j = 0; j < 44; j++)
            {
                var a = j * Math.PI / 22;
                var r = (j % 2 == 0 ? 32 : 20) * (1 - Math.Exp(-e * 3.2)) * (0.9 + (Chance(j) * 0.2));
                if (e < 1.1 || (j + (int)(t * 12)) % 3 != 0)
                {
                    art.Box(x + (Math.Cos(a) * r), y + (Math.Sin(a) * r) + (e * e * 8), e < 0.6 ? 2 : 1, e < 0.6 ? 2 : 1, e < 0.16 ? White : color);
                }
            }
        }
    }

    /// <summary>Two flashes at the start of every <paramref name="every"/> seconds.</summary>
    public static bool IsBolt(double t, double every) => Loop(t, every) is < 0.1 or (> 0.18 and < 0.34);

    /// <summary>A lightning bolt from the top; true while it lights everything.</summary>
    public static bool Bolt(PixelCanvas art, double t, double every, int seed, int floor)
    {
        if (!IsBolt(t, every))
        {
            return false;
        }

        var turn = (int)Math.Floor(t / every);
        var x = 90 + (Chance(seed + turn) * 300);
        art.Veil(0, 0, W, floor, 0xBFE6E0, 120);
        for (var y = 0; y < floor; y += 9)
        {
            var next = x + ((Chance(seed + (turn * 31) + y) - 0.5) * 26);
            art.Line(x, y, next, y + 9, White, 2);
            if (y > 30 && Chance(seed + turn + (y * 3)) > 0.72)
            {
                art.Line(next, y + 9, next + ((Chance(y + turn) - 0.5) * 70), y + 36, 0xE4FBF4);
            }

            x = next;
        }

        return true;
    }
}
