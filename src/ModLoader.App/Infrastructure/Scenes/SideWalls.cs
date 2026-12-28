using System.Windows.Media;

namespace ModLoader.App.Infrastructure.Scenes;

/// <summary>Dead Center: a light runs along the cornice of the mall and the bulbs of the poster chase each other.</summary>
internal sealed class MallSide() : SideDecor("dead_center")
{
    private static readonly Brush Shine = PixelArt.Paint("#FFF8E0");
    private static readonly Brush[] Dust = Shades("#FFE0B0", 2, 0.5);

    internal override int Frame(double t) => (int)(t * 5) % 3;

    internal override void Wall(SideCanvas on, double t)
    {
        var x = Life.Loop(t * 46, on.Width + 120) - 40;
        on.Box(x, 4, 18, 1, Shine);
        on.Box(x + 5, 5, 8, 1, Shine);
        Drift(on, t, 9, 5, 5, Dust, 11);
    }
}

/// <summary>Dark Carnival: the lights of the tent run, and now and then a balloon gets away.</summary>
internal sealed class TentSide() : SideDecor("dark_carnival")
{
    private static readonly Brush[] On = [PixelArt.Paint("#FFE27A"), PixelArt.Paint("#FF9AC2"), PixelArt.Paint("#8FF2FF")];
    private static readonly Brush[] Off = [PixelArt.Paint("#7A5A2A"), PixelArt.Paint("#7A3A5A"), PixelArt.Paint("#2F6A7A")];
    private static readonly Brush[] Glow = [Shades("#FFE27A", 1, 0.22)[0], Shades("#FF9AC2", 1, 0.22)[0], Shades("#8FF2FF", 1, 0.22)[0]];
    private static readonly (Brush Body, Brush Light, Brush Shade)[] Balloons =
    [
        (PixelArt.Paint("#C43348"), PixelArt.Paint("#FFB0B0"), PixelArt.Paint("#8A2038")),
        (PixelArt.Paint("#2396B0"), PixelArt.Paint("#C8F8FF"), PixelArt.Paint("#15667E")),
        (PixelArt.Paint("#D9A52E"), PixelArt.Paint("#FFF6C8"), PixelArt.Paint("#9A6E1C")),
    ];

    private static readonly Brush Thread = PixelArt.Paint("#A894B8");

    internal override int Frame(double t) => (int)(t * 2.5) % 6;

    internal override void Wall(SideCanvas on, double t)
    {
        for (var k = 0; (k * 9) + 4 < on.Width; k++)
        {
            var (x, y, tone) = ((k * 9) + 4, 10 + (k % 2), k % 3);
            if ((k + (int)(t * 4)) % 3 == 0)
            {
                on.Box(x - 1, y - 1, 4, 4, Glow[tone]);
                on.Box(x, y, 2, 2, On[tone]);
            }
            else
            {
                on.Box(x, y, 2, 2, Off[tone]);
            }
        }

        const double Every = 24, Trip = 13;
        var s = Life.Loop(t, Every);
        if (s < Trip)
        {
            var turn = (int)Math.Floor(t / Every);
            // Up the right side, where there are no names.
            Balloon(on, (on.Width * (0.76 + (Life.Chance(turn) * 0.1))) + (Math.Sin(t * 1.2) * 3), on.Height - (s / Trip * (on.Height + 34)), Balloons[PixelArt.Wrap(turn, 3)]);
        }
    }

    private static void Balloon(SideCanvas on, double x, double y, (Brush Body, Brush Light, Brush Shade) tones)
    {
        ReadOnlySpan<int> rows = [3, 5, 7, 9, 9, 9, 9, 7, 7, 5, 3];
        for (var k = 0; k < rows.Length; k++)
        {
            on.Box(x - (rows[k] / 2), y + k, rows[k], 1, tones.Body);
            on.Box(x + (rows[k] / 2) - 1, y + k, 2, 1, tones.Shade);
        }

        on.Box(x - 2, y + 2, 1, 3, tones.Light);
        for (var k = 0; k < 9; k++)
        {
            on.Box(x + (k / 3 % 2), y + rows.Length + k, 1, 1, Thread);
        }
    }
}

/// <summary>Swamp Fever: the moss sways, the fireflies come and go and the frog croaks.</summary>
internal sealed class CabinSide() : SideDecor("swamp_fever")
{
    private static readonly Brush[] Moss = [PixelArt.Paint("#3F6A45"), PixelArt.Paint("#5F8A4A"), PixelArt.Paint("#2F5238")];
    private static readonly Brush Firefly = PixelArt.Paint("#E9FF8A"), Halo = Shades("#E9FF8A", 1, 0.25)[0];

    /// <summary>Two croaks and a long wait.</summary>
    internal override int Frame(double t) => Life.Loop(t, 6.5) is var s && s < 1.6 ? (int)(s * 5) % 4 : 0;

    internal override double Light(double t) => 0.8 + (Math.Sin(t * 0.7) * 0.2);

    internal override void Wall(SideCanvas on, double t)
    {
        for (var x = 1; x < on.Width; x += 3)
        {
            int length = 3 + (int)(Life.Chance(x) * 9), half = length / 2;
            var tone = Moss[x % Moss.Length];
            on.Box(x, 5, 1, half, tone);
            on.Box(x + Math.Round(Math.Sin((t * 1.1) + (x * 0.13)) * 1.2), 5 + half, 1, length - half, tone);
        }

        for (var k = 0; k < 9; k++)
        {
            var life = Life.Loop((t * 0.4) + (Life.Chance(k + 90) * 5), 3);
            if (life < 1.5)
            {
                var x = (Life.Chance(k + 20) * on.Width) + (Math.Sin((t * 0.7) + k) * 7);
                var y = 40 + (Life.Chance(k + 40) * (on.Height - 60)) + (Math.Sin((t * 1.1) + (k * 2)) * 5);
                if (life is > 0.3 and < 1.2)
                {
                    on.Box(x - 1, y - 1, 4, 4, Halo);
                }

                on.Box(x, y, life is > 0.3 and < 1.2 ? 2 : 1, life is > 0.3 and < 1.2 ? 2 : 1, Firefly);
            }
        }
    }
}

/// <summary>Hard Rain: water runs down the metal, the gutter drips and the lightning of the scene also lights this wall.</summary>
internal sealed class MetalSide() : SideDecor("hard_rain")
{
    private static readonly Brush[] Water = Shades("#A9DCE8", 3, 0.6);

    internal override double Light(double t) => HardRainScene.IsLightning(t) ? 1 : 0;

    /// <summary>A neon that fails: whole, without the hours, and off.</summary>
    internal override int Frame(double t) => Life.Loop(t, 9.5) switch
    {
        < 0.08 or (> 0.16 and < 0.3) => 2,
        (> 0.3 and < 0.5) or (> 5 and < 5.12) or (> 5.2 and < 5.3) => 1,
        _ => 0,
    };

    internal override void Wall(SideCanvas on, double t)
    {
        for (var k = 0; k < 18; k++)
        {
            var speed = 45 + (Life.Chance(k + 9) * 80);
            var y = Life.Loop((Life.Chance(k + 30) * 700) + (t * speed), on.Height + 24) - 12;
            var x = ((int)(Life.Chance(k + ((int)(((Life.Chance(k + 30) * 700) + (t * speed)) / (on.Height + 24)) * 7)) * on.Width / 8) * 8) + 3;
            on.Box(x, y, 1, 4, Water[0]);
            on.Box(x, y + 4, 1, 3, Water[1]);
            on.Box(x, y + 7, 1, 1, Water[2]);
        }

        for (var k = 0; k < 6; k++)
        {
            var s = Life.Loop((t * 0.6) + Life.Chance(k + 70), 1);
            var x = Life.Chance(k + 80) * on.Width;
            if (s < 0.6)
            {
                on.Box(x, 7, 1, s < 0.35 ? 1 : 2, Water[2]);
            }
            else
            {
                var fall = (s - 0.6) / 0.4;
                on.Box(x, 9 + (fall * fall * 130), 1, 2, Water[2]);
            }
        }
    }
}

/// <summary>The Parish: the gas lamp trembles and there is still confetti from the carnival.</summary>
internal sealed class FrenchSide() : SideDecor("the_parish")
{
    private static readonly Brush[] Confetti = [PixelArt.Paint("#8A52B8"), PixelArt.Paint("#4FA878"), PixelArt.Paint("#D9A03A")];

    internal override int Frame(double t) => (int)(t * 8) % 4;

    internal override double Light(double t) => 0.7 + (Life.Chance((int)(t * 9)) * 0.3);

    internal override void Wall(SideCanvas on, double t) => Drift(on, t, 9, 13, 8, Confetti, 21);
}

/// <summary>No Mercy: the tube of the corridor fails and the monitor still has a pulse.</summary>
internal sealed class HospitalSide() : SideDecor("no_mercy")
{
    private const double Sweep = 16;
    private const int Left = 34, Columns = 28, Line = 22;
    private static readonly Brush Tired = PixelArt.Paint("#7C98A8");
    private static readonly Brush[] Pulse = Shades("#7DFFB0", 4);

    private static bool IsOut(double t) => Life.Loop(t, 13) is < 0.07 or (> 0.15 and < 0.24) or (> 0.32 and < 0.37) or (> 6 and < 6.08);

    internal override double Light(double t) => IsOut(t) ? 0.15 : 1;

    internal override int Frame(double t) => (int)(t * 3) % 4;

    internal override void Wall(SideCanvas on, double t)
    {
        if (IsOut(t))
        {
            on.Box(0, 2, on.Width, 2, Tired);
        }
    }

    internal override void Thing(SideCanvas on, double t)
    {
        var head = Life.Loop(t * Sweep, Columns);
        for (var k = 0; k < Columns; k++)
        {
            var age = Life.Loop(head - k, Columns);
            if (age > Columns - 4)
            {
                continue; // the dark gap in front of the point
            }

            var at = t - (age / Sweep);
            int y = Beat(at), next = Beat(at - (1 / Sweep));
            on.Box(Left + k, Line - Math.Max(y, next), 1, Math.Abs(y - next) + 1, Pulse[Math.Clamp(3 - (int)(age / 7), 0, 3)]);
        }
    }

    private static int Beat(double t) => Life.Loop(t * 1.1, 1) switch
    {
        > 0.10 and < 0.17 => 2,
        > 0.24 and < 0.28 => -2,
        > 0.28 and < 0.35 => 9,
        > 0.35 and < 0.40 => -3,
        > 0.55 and < 0.66 => 3,
        _ => 0,
    };
}

/// <summary>The subway: a pipe drips, the windows of the passing train light the tiles and the clock tells the real time.</summary>
internal sealed class StationSide() : SideDecor("el_metro")
{
    private const int Windows = 58;
    private static readonly Brush[] TrainLight = Shades("#FFE2A0", 2, 0.16);
    private static readonly Brush Drop = PixelArt.Paint("#9CC9CE"), Hand = PixelArt.Paint("#1D1A18"), Second = PixelArt.Paint("#C4392F"), Here = PixelArt.Paint("#FFB020");

    internal override double Light(double t) => Life.Loop(t, 10) is > 4 and < 4.1 ? 0.3 : 1;

    internal override void Wall(SideCanvas on, double t)
    {
        if (SubwayScene.Train(t) is { Speed: > 30 } train)
        {
            for (var x = Life.Loop(train.X, Windows) - Windows; x < on.Width; x += Windows)
            {
                on.Box(x, 50, 36, 34, TrainLight[0]);
                on.Box(x + 3, 53, 30, 28, TrainLight[1]);
            }
        }

        var s = Life.Loop(t, 3.6);
        if (s < 2.6)
        {
            on.Box(31, 11, 1, s < 1.4 ? 1 : 2, Drop);
        }
        else
        {
            on.Box(31, 13 + ((s - 2.6) * (s - 2.6) * 320), 1, 2, Drop);
        }
    }

    internal override void Thing(SideCanvas on, double t)
    {
        var now = double.IsNaN(SceneView.FrozenAt) ? DateTime.Now : new DateTime(2009, 11, 17, 10, 9, 36);
        const double X = 47.5, Y = 22.5, Up = -Math.PI / 2;
        on.Ray(X, Y, Up + ((now.Hour + (now.Minute / 60.0)) * Math.PI / 6), 0, 6, Hand);
        on.Ray(X, Y, Up + (now.Minute * Math.PI / 30), 0, 9, Hand);
        on.Ray(X, Y, Up + (now.Second * Math.PI / 30), 0, 10, Second);
        if (Life.Loop(t, 0.9) < 0.6)
        {
            on.Box(8, 18 + ((int)(t / 1.8) % 6 * 8), 4, 4, Here); // where the train of the map is
        }
    }
}

/// <summary>Dead Air: the beacon of the hangar turns, ash falls and the radar still finds something.</summary>
internal sealed class HangarSide() : SideDecor("dead_air")
{
    private const double Turn = 1.8;
    private static readonly Brush[] Ash = Shades("#C8A8A0", 2, 0.5), Beam = Shades("#8CFFB4", 8, 0.9), Blip = Shades("#D8FFE4", 4);
    private static readonly Brush Base = PixelArt.Paint("#5A4854"), Off = PixelArt.Paint("#A8641C"), On = PixelArt.Paint("#FFD98A");
    private static readonly (double Angle, int Far)[] Found = [(0.6, 9), (2.7, 6), (4.4, 11)];

    internal override double Light(double t) => Math.Pow(Math.Max(0, Math.Sin(t * 2.4)), 1.4);

    internal override int Frame(double t) => (int)(t * 2) % 2;

    internal override void Wall(SideCanvas on, double t)
    {
        var x = Math.Min(80, on.Width / 2);
        on.Box(x - 5, 8, 10, 2, Base);
        on.Box(x - 3, 10, 6, 5, Off);
        on.Box(x - 3 + Life.Loop(t * 6, 4), 10, 2, 5, On);
        Drift(on, t, 12, 9, 5, Ash, 31);
    }

    internal override void Thing(SideCanvas on, double t)
    {
        const double X = 47.5, Y = 26.5;
        var angle = t * Turn;
        for (var k = 0; k < Beam.Length; k++)
        {
            on.Ray(X, Y, angle - ((Beam.Length - 1 - k) * 0.07), 1, 12, Beam[k]);
        }

        foreach (var (at, far) in Found)
        {
            var since = Life.Loop(angle - at, Math.Tau) / Math.Tau;
            if (since < 0.6)
            {
                on.Box(X + (Math.Cos(at) * far), Y + (Math.Sin(at) * far), 2, 2, Blip[3 - (int)(since / 0.15)]);
            }
        }
    }
}

/// <summary>Blood Harvest: the lantern of the barn swings and straw floats.</summary>
internal sealed class BarnSide() : SideDecor("blood_harvest")
{
    private static readonly Brush[] Straw = [PixelArt.Paint("#B8923A"), PixelArt.Paint("#8F6A26"), PixelArt.Paint("#A8442C")];

    internal override int Frame(double t) => (int)(t * 3) % 8;

    internal override double Light(double t) => 0.75 + (Life.Chance((int)(t * 8)) * 0.25);

    internal override void Wall(SideCanvas on, double t) => Drift(on, t, 10, 11, 9, Straw, 41);
}

/// <summary>The Last Stand: the light of the lighthouse goes over the boards when it turns this way.</summary>
internal sealed class LighthouseSide() : SideDecor("last_stand")
{
    private static readonly Brush[] Beam = Shades("#FFF6C0", 2, 0.16);

    internal override int Frame(double t) => (int)(t * 3) % 8;

    internal override double Light(double t) => LastStandScene.Towards(t) is { } turn ? 1 - Math.Abs(turn) : 0;

    internal override void Wall(SideCanvas on, double t)
    {
        if (LastStandScene.Towards(t) is { } turn && Math.Abs(turn) < 0.8)
        {
            var x = (on.Width / 2.0) + (turn * on.Width * 1.3);
            on.Box(x - 22, 0, 44, on.Height, Beam[0]);
            on.Box(x - 12, 0, 24, on.Height, Beam[1]);
        }
    }
}
