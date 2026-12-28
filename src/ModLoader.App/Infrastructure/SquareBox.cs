using System.Windows;
using System.Windows.Controls;

namespace ModLoader.App.Infrastructure;

/// <summary>
/// As tall as the width it is given (up to MaxWidth). It is worked out while measuring: tying the height to the width with
/// a binding never settles next to a scroll bar, which comes and goes with the height.
/// </summary>
public sealed class SquareBox : Decorator
{
    protected override Size MeasureOverride(Size constraint)
    {
        var side = Math.Min(constraint.Width, constraint.Height);
        if (double.IsInfinity(side))
        {
            return base.MeasureOverride(constraint);
        }

        Child?.Measure(new Size(side, side));
        return new Size(side, side);
    }
}
