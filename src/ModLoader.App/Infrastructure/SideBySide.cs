using System.Windows;
using System.Windows.Controls;

namespace ModLoader.App.Infrastructure;

/// <summary>Two pieces next to each other. When the second one would get less than <see cref="MinSecond"/>, it goes below the first.</summary>
public sealed class SideBySide : Panel
{
    /// <summary>Width of the first piece.</summary>
    public double First { get; set; }

    public double Gap { get; set; } = 20;

    public double MinSecond { get; set; }

    private bool _stacked;

    protected override Size MeasureOverride(Size availableSize)
    {
        var (first, second) = (InternalChildren[0], InternalChildren[1]);
        var rest = availableSize.Width - First - Gap;
        _stacked = rest < MinSecond;
        first.Measure(new Size(Math.Min(First, availableSize.Width), double.PositiveInfinity));
        second.Measure(new Size(_stacked ? availableSize.Width : rest, double.PositiveInfinity));
        return _stacked
            ? new Size(Math.Max(first.DesiredSize.Width, second.DesiredSize.Width), first.DesiredSize.Height + Gap + second.DesiredSize.Height)
            : new Size(First + Gap + second.DesiredSize.Width, Math.Max(first.DesiredSize.Height, second.DesiredSize.Height));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var (first, second) = (InternalChildren[0], InternalChildren[1]);
        var height = first.DesiredSize.Height;
        first.Arrange(new Rect(0, 0, Math.Min(First, finalSize.Width), _stacked ? height : finalSize.Height));
        second.Arrange(_stacked
            ? new Rect(0, height + Gap, finalSize.Width, second.DesiredSize.Height)
            : new Rect(First + Gap, 0, Math.Max(0, finalSize.Width - First - Gap), finalSize.Height));
        return finalSize;
    }
}
