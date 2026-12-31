using System.Windows;
using System.Windows.Controls;

namespace ModLoader.App.Infrastructure;

/// <summary>
/// A heading, the work and its tools, from top to bottom. The work takes what the other two leave, but in a small window it
/// keeps <see cref="MinWork"/> and the tools get the rest (they scroll): what the player is making is never out of sight.
/// </summary>
public sealed class WorkColumn : Panel
{
    public double MinWork { get; set; } = 180;

    /// <summary>In a big window it keeps at least this share of what the heading leaves.</summary>
    public double WorkShare { get; set; }

    protected override Size MeasureOverride(Size availableSize)
    {
        var (heading, work, tools) = (InternalChildren[0], InternalChildren[1], InternalChildren[2]);
        heading.Measure(new Size(availableSize.Width, double.PositiveInfinity));
        var left = Math.Max(0, availableSize.Height - heading.DesiredSize.Height);
        tools.Measure(new Size(availableSize.Width, Math.Max(0, left - Math.Max(MinWork, left * WorkShare))));
        work.Measure(new Size(availableSize.Width, Math.Max(0, left - tools.DesiredSize.Height)));
        return new Size(
            Math.Max(heading.DesiredSize.Width, Math.Max(work.DesiredSize.Width, tools.DesiredSize.Width)),
            heading.DesiredSize.Height + work.DesiredSize.Height + tools.DesiredSize.Height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var (heading, work, tools) = (InternalChildren[0], InternalChildren[1], InternalChildren[2]);
        var (top, bottom) = (heading.DesiredSize.Height, tools.DesiredSize.Height);
        heading.Arrange(new Rect(0, 0, finalSize.Width, top));
        work.Arrange(new Rect(0, top, finalSize.Width, Math.Max(0, finalSize.Height - top - bottom)));
        tools.Arrange(new Rect(0, Math.Max(top, finalSize.Height - bottom), finalSize.Width, bottom));
        return finalSize;
    }
}
