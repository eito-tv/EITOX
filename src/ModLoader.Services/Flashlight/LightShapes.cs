using System.Collections.Concurrent;
using ModLoader.Sprays;

namespace ModLoader.Services.Flashlight;

/// <summary>Drawings ready to put over the light. Their names are in the saved designs.</summary>
public enum LightShape
{
    Heart,
    Star,
    Bolt,
    Moon,
}

/// <summary>Draws them, so they are sharp in any colour and no file comes with EITOX.</summary>
public static class LightShapes
{
    /// <summary>Points of the outline, −1 to 1, downwards.</summary>
    private static readonly (double X, double Y)[] Star =
        [.. Enumerable.Range(0, 10).Select(i => (Angle: (i * Math.PI / 5) - (Math.PI / 2), R: i % 2 == 0 ? 1.0 : 0.44)).Select(p => (p.R * Math.Cos(p.Angle), (p.R * Math.Sin(p.Angle)) + 0.05))];

    private static readonly (double X, double Y)[] Bolt = [(0.22, -1), (-0.62, 0.14), (-0.06, 0.14), (-0.26, 1), (0.62, -0.26), (0.06, -0.26), (0.5, -1)];

    /// <summary>What each one covers, drawn once: choosing a colour only paints it.</summary>
    private static readonly ConcurrentDictionary<(LightShape Shape, int Side), byte[]> Masks = new();

    /// <param name="color">0xRRGGBB.</param>
    public static RgbaImage Draw(LightShape shape, int color, int side = 512)
    {
        var mask = Masks.GetOrAdd((shape, side), k => Mask(k.Shape, k.Side));
        var image = RgbaImage.Solid(side, side, (byte)(color >> 16), (byte)(color >> 8), (byte)color, 0);
        for (var i = 0; i < mask.Length; i++)
        {
            image.Pixels[(i * 4) + 3] = mask[i];
        }

        return image;
    }

    private static byte[] Mask(LightShape shape, int side)
    {
        const int fine = 4; // samples a side in each pixel, for a smooth edge
        var mask = new byte[side * side];
        for (var y = 0; y < side; y++)
        {
            for (var x = 0; x < side; x++)
            {
                var inside = 0;
                for (var i = 0; i < fine * fine; i++)
                {
                    double px = x + (((i % fine) + 0.5) / fine), py = y + (((i / fine) + 0.5) / fine);
                    inside += Contains(shape, ((px / side * 2) - 1) * 1.04, ((py / side * 2) - 1) * 1.04) ? 1 : 0;
                }

                mask[(y * side) + x] = (byte)(inside * 255 / (fine * fine));
            }
        }

        return mask;
    }

    /// <summary>Is there something of it here? −1 to 1, downwards.</summary>
    internal static bool Contains(LightShape shape, double x, double y) => shape switch
    {
        LightShape.Heart => InHeart(x * 1.16, (-y * 1.16) + 0.1),
        LightShape.Star => InPolygon(Star, x, y),
        LightShape.Bolt => InPolygon(Bolt, x, y),
        LightShape.Moon => (x * x) + (y * y) <= 1 && ((x - 0.46) * (x - 0.46)) + ((y + 0.16) * (y + 0.16)) > 0.62,
        _ => false,
    };

    private static bool InHeart(double x, double y)
    {
        var a = (x * x) + (y * y) - 1;
        return (a * a * a) - (x * x * y * y * y) <= 0;
    }

    private static bool InPolygon((double X, double Y)[] points, double x, double y)
    {
        var inside = false;
        for (int i = 0, j = points.Length - 1; i < points.Length; j = i++)
        {
            if ((points[i].Y > y) != (points[j].Y > y) && x < ((points[j].X - points[i].X) * (y - points[i].Y) / (points[j].Y - points[i].Y)) + points[i].X)
            {
                inside = !inside;
            }
        }

        return inside;
    }
}
