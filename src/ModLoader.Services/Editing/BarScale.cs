using System.Globalization;

namespace ModLoader.Services.Editing;

/// <summary>The numbers of the bars that are dragged: which one there is at each point, and the ones that are written.</summary>
public static class BarScale
{
    /// <summary>How close to a stop, in pixels, it is taken there.</summary>
    private const double Pull = 5;

    /// <summary>The value at that point of the bar.</summary>
    /// <param name="x">From where the knob is at the smallest.</param>
    /// <param name="width">What the knob can travel.</param>
    /// <param name="step">The smallest change that makes sense.</param>
    /// <param name="isFine">Every step, and no stops.</param>
    public static double At(double x, double width, double from, double to, double step, bool isFine)
    {
        var raw = from + (Math.Clamp(x / width, 0, 1) * (to - from));
        if (!isFine)
        {
            var near = StopsOf(from, to).OrderBy(s => Math.Abs(s - raw)).Take(1).Where(s => Math.Abs(s - raw) / (to - from) * width <= Pull).ToList();
            if (near.Count > 0)
            {
                return near[0];
            }

            if (step == 1 && to - from >= 40)
            {
                step = 2;
            }
        }

        // Both ends can be reached even if they are not one of the steps.
        return x <= 0 ? from : x >= width ? to : step > 0 ? Math.Clamp(Math.Round(Math.Round(raw / step, MidpointRounding.AwayFromZero) * step, 4), from, to) : raw;
    }

    /// <summary>The round numbers of a bar: quarters, halves or, for a turn, half right angles. A short one has none: each number is one.</summary>
    public static IReadOnlyList<double> StopsOf(double from, double to)
    {
        var range = to - from;
        var every = range == 360 ? 45 : range > 100 ? 50 : range >= 40 ? 25 : 0;
        return every == 0 ? [] : [.. Enumerable.Range((int)Math.Ceiling(from / every), (int)(Math.Floor(to / every) - Math.Ceiling(from / every)) + 1).Select(n => (double)n * every)];
    }

    /// <summary>A whole number, with or without its unit; null when it is not one.</summary>
    public static int? Read(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var number = text.Trim().TrimEnd('%', '°').Trim().Replace('\u2212', '-').Replace(',', '.');
        return double.TryParse(number, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value) && Math.Abs(value) < 100000
            ? (int)Math.Round(value, MidpointRounding.AwayFromZero) : null;
    }
}
