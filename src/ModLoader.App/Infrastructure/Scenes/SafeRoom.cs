using ModLoader.Core;

namespace ModLoader.App.Infrastructure.Scenes;

/// <summary>
/// The safe room from the inside, looking at its door, the one of the game drawn by us (art: refugio() in scripts/arte/escenarios.py). Through the bars it
/// rains; when the door swings, its gap is left see-through, so what is behind this picture shows.
/// </summary>
public sealed class SafeRoom
{
    /// <summary>The gap of the door, the same as PUERTA in the art.</summary>
    public const int DoorLeft = 194, DoorTop = 52, DoorWidth = 93, DoorHeight = 162;

    /// <summary>Where the ground of the street starts, seen through the bars: from the top of the door.</summary>
    private const int Horizon = 72;

    private const uint Red = 0xFF4438, Green = 0x5CFF9A;
    private readonly bool[] _gap = new bool[DoorWidth * DoorHeight];
    private SceneLayer? _room;
    private SceneSprite? _door, _rat;

    public bool IsReady => _room is not null;

    public void Load()
    {
        _door = SceneArt.Sprite("Escenas/refugio/puerta", 1);
        _rat = SceneArt.Sprite("Escenas/cosas/rata", 2);
        _room = SceneArt.Layer("refugio", Lang.IsEnglish ? "cuarto-en" : "cuarto"); // the same room, with its sign and its wall in English
    }

    /// <param name="t">Seconds, for what never stops moving.</param>
    /// <param name="unlocked">The mods are read: green light.</param>
    /// <param name="open">0 closed, 1 wide open.</param>
    /// <param name="daylight">How much the light of outside blinds, 0-1.</param>
    /// <param name="music">The radio is on.</param>
    public void Render(PixelCanvas art, double t, bool unlocked, double open, double daylight, bool music)
    {
        ArgumentNullException.ThrowIfNull(art);
        if (_room is null || _door is null || _rat is null)
        {
            return;
        }

        Outside(art, t);
        art.Draw(_room);
        Lights(art, t, unlocked, music);
        Swing(art, open);
        if (open > 0)
        {
            for (var k = 0; k < 56; k++)                          // the light of outside on the floor
            {
                art.Veil(DoorLeft - (k * 0.8), DoorTop + DoorHeight + k, DoorWidth + (int)(k * 1.6), 1, 0xFFE9C0, (int)(open * (120 - (k * 2))));
            }
        }

        var light = (uint)Math.Clamp(daylight * 255, 0, 255);
        var glare = (light << 24) | ((light * 0xFF / 255) << 16) | ((light * 0xF0 / 255) << 8) | (light * 0xD0 / 255);
        for (var y = 0; y < DoorHeight && open > 0; y++)
        {
            for (var x = 0; x < DoorWidth; x++)
            {
                if (_gap[(y * DoorWidth) + x])
                {
                    art.Pixels[((y + DoorTop) * PixelCanvas.Width) + DoorLeft + x] = glare;
                }
            }
        }
    }

    private static void Outside(PixelCanvas art, double t)
    {
        for (var y = 0; y < Horizon; y++)
        {
            art.Box(DoorLeft, DoorTop + y, DoorWidth, 1, PixelCanvas.Mix(0x0C1530, 0x2C4A6E, y * 212 / Horizon));
        }

        art.Box(DoorLeft, DoorTop + Horizon, DoorWidth, DoorHeight - Horizon, 0x0C1530);
        for (var k = 0; k < 9; k++)                               // a street far away
        {
            var h = 8 + (int)(Life.Chance(k) * 16);
            art.Box(DoorLeft + 14 + (k * 8), DoorTop + Horizon - h, 8, h, 0x101A30);
            if (k % 2 == 0)
            {
                art.Box(DoorLeft + 17 + (k * 8), DoorTop + Horizon + 4 - h, 1, 2, 0xFFD27A);
            }
        }

        var storm = Life.Loop(t + 5, 8);
        if (storm < 0.12 || storm is > 0.2 and < 0.32)
        {
            art.Veil(DoorLeft, DoorTop, DoorWidth, Horizon, 0xD9F0FF, 130);
        }

        for (var k = 0; k < 26; k++)
        {
            var fall = Life.Loop((t * 1.6) + Life.Chance(k), 1);
            art.Veil(DoorLeft + 14 + (Life.Chance(k + 40) * 70) - (fall * 10), DoorTop + 30 + (fall * 50), 1, 4, 0xA9CBE8, 150);
        }
    }

    private void Lights(PixelCanvas art, double t, bool unlocked, bool music)
    {
        // The lamp over the door: tired and red until everything is ready
        var tired = Life.Loop(t, 2.2);
        var on = unlocked || !(tired is > 0.7 and < 0.78 or > 0.92 and < 1.06);
        var color = unlocked ? Green : Red;
        art.Box(233, 33, 14, 7, on ? color : 0x4A1A20);
        if (on)
        {
            art.Box(235, 34, 10, 3, unlocked ? 0xE6FFF0u : 0xFFD8CCu);
            art.Glow(240, 40, 96, color, unlocked ? 84 : 78, 0.9);
            art.Glow(240, 226, 110, color, unlocked ? 70 : 54, 0.24);
        }

        for (var k = 0; k < 4; k++)
        {
            art.Box(232 + (k * 5), 32, 1, 9, 0x120F18);
        }

        // The lamp of the right wall falls on what is written there
        var fails = Life.Loop(t + 2, 9) is > 0 and < 0.07 or > 0.16 and < 0.22;
        art.Box(343, 13, 26, 4, 0x2B2630);
        art.Box(348, 17, 16, 2, fails ? 0x6B5A3Au : 0xFFF3C4u);
        if (!fails)
        {
            art.Beam(356, 12, -Math.PI / 2, 0.42, 190, 0xFFE2A0, 66);
        }

        // The gas lamp breathes, and a moth goes round it
        var breath = Math.Sin(t * 2.3) * 0.5 + (Math.Sin(t * 7.1) * 0.25);
        art.Glow(90, 153, 74 + (breath * 4), 0xFFB347, 92, 0.86);
        art.Box(88, 150 + (breath > 0.3 ? -1 : 0), 4, 8, 0xFFF6DA);
        var moth = (X: 90 + (Math.Cos(t * 3.1) * 13) + (Math.Sin(t * 7.7) * 4), Y: 148 + (Math.Sin(t * 4.3) * 11));
        art.Box(moth.X, moth.Y, (int)(t * 16) % 2 == 0 ? 3 : 1, 1, 0xE9DFC8);

        // The radio
        for (var k = 0; k < 8; k++)
        {
            var level = music ? 1 + (int)((Math.Sin((t * (5 + (k * 1.3))) + k) + 1) * 2) : 0;
            art.Box(121 + (k * 2), 162 - level, 1, level, k < 5 ? 0x5CFF9Au : k < 7 ? 0xFFD23Du : 0xFF5A4Du);
        }

        if (music)
        {
            for (var k = 0; k < 3; k++)                           // notes that come out of it
            {
                var a = Life.Loop((t * 0.45) + (k / 3.0), 1);
                double x = 128 + (Math.Sin((a * 7) + k) * 5) + (k * 6), y = 146 - (a * 34);
                var alpha = (int)(230 * Math.Min(1, (1 - a) * 2));
                art.Veil(x, y, 2, 2, 0xFFF0C0, alpha);
                art.Veil(x + 2, y - 5, 1, 6, 0xFFF0C0, alpha);
                art.Veil(x + 3, y - 5, 2, 1, 0xFFF0C0, alpha);
            }
        }

        LivingScene.Lamps(art, _room!, SceneLight.Bulb, (lamp, k) => lamp.X < 200 || Life.Loop(t + (k * 0.7), 1.6) < 1.1);
        LivingScene.Lamps(art, _room!, SceneLight.Neon, (_, _) => Life.Loop(t, 6) > 0.1);
        art.Glow(322, 52, 30, 0x7DFFB0, 40);

        // A pipe that drips, dust in the light and somebody who also lives here
        var drip = Life.Loop(t, 2.6);
        if (drip < 0.8)
        {
            art.Veil(299, 27 + (drip * drip * 300), 1, 3, 0xBFE4F4, 210);
        }
        else if (drip < 1.4)
        {
            art.Veil(299 - ((drip - 0.8) * 14), 222, (int)((drip - 0.8) * 28) + 1, 1, 0xBFE4F4, (int)(200 * (1.4 - drip) / 0.6));
        }

        for (var k = 0; k < 26; k++)
        {
            var y = 30 + Life.Loop((Life.Chance(k) * 170) + (t * (3 + (Life.Chance(k + 5) * 4))), 170);
            art.Veil(300 + (Life.Chance(k + 60) * 116) + (Math.Sin((t * 0.7) + k) * 6), y, 1, 1, 0xFFF0C8, 60 + (int)(Math.Sin((t * 1.7) + k) * 50));
        }

        var run = Life.Loop(t + 9.4, 12);
        if (run < 3)
        {
            art.Draw(_rat!, (int)(t * 14), 480 - (run * 190), 225);
        }
    }

    /// <summary>The door turning on its left side, towards us. It also marks what it leaves uncovered.</summary>
    private void Swing(PixelCanvas art, double open)
    {
        Array.Fill(_gap, true);
        var angle = open * 1.46;
        double near = 0.34 * Math.Sin(angle), wide = Math.Max(5, DoorWidth * Math.Cos(angle) * (1 + (near * 0.3)));
        const double Eye = 118;                                   // the height that does not move, from the top of the door
        var shade = (int)(150 * Math.Sin(angle));
        for (var dx = 0; dx < (int)wide; dx++)
        {
            var u = dx / wide;
            var grow = 1 + (near * u);
            var column = Math.Min(DoorWidth - 1, (int)(u * (1 + near) / grow * DoorWidth));
            int from = (int)Math.Round(Eye - (Eye * grow)), to = (int)Math.Round(Eye + ((DoorHeight - Eye) * grow));
            for (var y = from; y < to; y++)
            {
                var row = Math.Clamp((int)((((y + 0.5) - Eye) / grow) + Eye), 0, DoorHeight - 1);
                var color = _door!.Pixels[(row * _door.Stride) + column];
                if (color >> 24 > 127)
                {
                    Put(DoorLeft + dx, DoorTop + y, PixelCanvas.Mix(color, 0x0E0A14, shade));
                }
            }
        }

        if (open > 0.02)                                          // the thickness of the steel
        {
            var edge = Math.Max(1, (int)(Math.Sin(angle) * 6));
            int from = (int)Math.Round(Eye - (Eye * (1 + near))), to = (int)Math.Round(Eye + ((DoorHeight - Eye) * (1 + near)));
            for (var x = 0; x < edge; x++)
            {
                for (var y = from; y < to; y++)
                {
                    Put(DoorLeft + (int)wide + x, DoorTop + y, x == 0 ? 0xFFCDC2ABu : 0xFF5A4F44u);
                }
            }
        }

        void Put(int x, int y, uint color)
        {
            if ((uint)x < PixelCanvas.Width && (uint)y < PixelCanvas.Height)
            {
                art.Pixels[(y * PixelCanvas.Width) + x] = color | 0xFF000000;
                if (x < DoorLeft + DoorWidth && y >= DoorTop && y < DoorTop + DoorHeight)
                {
                    _gap[((y - DoorTop) * DoorWidth) + x - DoorLeft] = false;
                }
            }
        }
    }
}
