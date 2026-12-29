using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace ModLoader.App.Infrastructure;

/// <summary>
/// The wheel slides the pages instead of jumping, everywhere in EITOX, and when a list inside a page reaches its end the page
/// goes on. With fewer animations it stays as in any other program.
/// </summary>
public static class SmoothWheel
{
    /// <summary>One notch of the wheel, in DIP.</summary>
    private const double Notch = 96;

    private static readonly Duration Slide = TimeSpan.FromSeconds(0.2);
    private static readonly CubicEase Ease = new() { EasingMode = EasingMode.EaseOut };

    private static readonly DependencyProperty OffsetProperty = DependencyProperty.RegisterAttached("Offset", typeof(double), typeof(SmoothWheel),
        new PropertyMetadata(0d, (d, e) => ((ScrollViewer)d).ScrollToVerticalOffset((double)e.NewValue)));

    /// <summary>Where it is going; NaN when it is still.</summary>
    private static readonly DependencyProperty GoalProperty = DependencyProperty.RegisterAttached("Goal", typeof(double), typeof(SmoothWheel), new PropertyMetadata(double.NaN));

    /// <summary>Once, when the app starts.</summary>
    public static void Register() => EventManager.RegisterClassHandler(typeof(ScrollViewer), UIElement.MouseWheelEvent, new MouseWheelEventHandler(OnWheel));

    private static void OnWheel(object sender, MouseWheelEventArgs e)
    {
        var view = (ScrollViewer)sender;
        if (!UiPrefs.Current.Animate || e.Handled || view.ScrollableHeight <= 0 || CountsItems(view))
        {
            return;
        }

        var goal = (double)view.GetValue(GoalProperty);
        var from = double.IsNaN(goal) ? view.VerticalOffset : goal;
        var to = Math.Clamp(from - (e.Delta / (double)Mouse.MouseWheelDeltaForOneLine * Notch), 0, view.ScrollableHeight);
        e.Handled = true;
        if (Math.Abs(to - view.VerticalOffset) < 0.5)
        {
            Outside(view)?.RaiseEvent(new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta) { RoutedEvent = UIElement.MouseWheelEvent });
            return;
        }

        view.SetValue(GoalProperty, to);
        var slide = new DoubleAnimation(view.VerticalOffset, to, Slide) { EasingFunction = Ease, FillBehavior = FillBehavior.Stop };
        slide.Completed += (_, _) =>
        {
            if ((double)view.GetValue(GoalProperty) == to)
            {
                view.ClearValue(GoalProperty);
                view.ScrollToVerticalOffset(to);
            }
        };
        view.BeginAnimation(OffsetProperty, slide);
    }

    /// <summary>A list that scrolls row by row: its offset is not a distance.</summary>
    private static bool CountsItems(ScrollViewer view) =>
        view.CanContentScroll && view.TemplatedParent is ItemsControl list && VirtualizingPanel.GetIsVirtualizing(list) && VirtualizingPanel.GetScrollUnit(list) == ScrollUnit.Item;

    private static ScrollViewer? Outside(DependencyObject view)
    {
        for (var up = VisualTreeHelper.GetParent(view); up is not null; up = VisualTreeHelper.GetParent(up))
        {
            if (up is ScrollViewer { ScrollableHeight: > 0 } found)
            {
                return found;
            }
        }

        return null;
    }
}
