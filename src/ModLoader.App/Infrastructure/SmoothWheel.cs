using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace ModLoader.App.Infrastructure;

/// <summary>
/// The wheel slides the pages instead of jumping, everywhere in EITOX, and when a list inside a page reaches its end the page
/// goes on. With fewer animations it stays as in any other program. Each page has one slide at most: turning the wheel again
/// only takes it further. It used to start an animation for each notch, and the ones that overlapped left the page at the top.
/// </summary>
public static class SmoothWheel
{
    /// <summary>One notch of the wheel, in DIP.</summary>
    private const double Notch = 96;

    /// <summary>In this many seconds two thirds of what is left are gone.</summary>
    private const double Pace = 0.07;

    private static readonly DependencyProperty SlideProperty = DependencyProperty.RegisterAttached("Slide", typeof(Slide), typeof(SmoothWheel));

    /// <summary>Once, when the app starts.</summary>
    public static void Register()
    {
        EventManager.RegisterClassHandler(typeof(ScrollViewer), UIElement.MouseWheelEvent, new MouseWheelEventHandler(OnWheel));
        // The bar and the keyboard say where the page goes: what was left of the wheel ends there.
        EventManager.RegisterClassHandler(typeof(ScrollViewer), ScrollBar.ScrollEvent, new ScrollEventHandler((s, _) => Stop(s)), handledEventsToo: true);
        EventManager.RegisterClassHandler(typeof(ScrollViewer), UIElement.PreviewKeyDownEvent, new KeyEventHandler((s, _) => Stop(s)), handledEventsToo: true);
        EventManager.RegisterClassHandler(typeof(Thumb), Thumb.DragDeltaEvent, new DragDeltaEventHandler(OnDrag));
    }

    private static void OnWheel(object sender, MouseWheelEventArgs e)
    {
        var view = (ScrollViewer)sender;
        if (!UiPrefs.Current.Animate || e.Handled || view.ScrollableHeight <= 0 || CountsItems(view))
        {
            return;
        }

        var slide = (Slide?)view.GetValue(SlideProperty);
        var to = Math.Clamp((slide?.Goal ?? view.VerticalOffset) - (e.Delta / (double)Mouse.MouseWheelDeltaForOneLine * Notch), 0, view.ScrollableHeight);
        e.Handled = true;
        if (slide is not null)
        {
            slide.Goal = to;
        }
        else if (Math.Abs(to - view.VerticalOffset) < 0.5)
        {
            Outside(view)?.RaiseEvent(new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta) { RoutedEvent = UIElement.MouseWheelEvent });
        }
        else
        {
            view.SetValue(SlideProperty, new Slide(view, to));
        }
    }

    private static void Stop(object view) => ((Slide?)((DependencyObject)view).GetValue(SlideProperty))?.Stop();

    /// <summary>
    /// Windows takes a bar back to where it was when the mouse goes far to one side while dragging it, which happens by itself
    /// when it is pulled down quickly. Here only what the mouse moves along the bar counts.
    /// </summary>
    private static void OnDrag(object sender, DragDeltaEventArgs e)
    {
        if (sender is Thumb { TemplatedParent: ScrollBar bar } thumb && (bar.Orientation == Orientation.Vertical ? e.HorizontalChange : e.VerticalChange) != 0)
        {
            e.Handled = true;
            thumb.RaiseEvent(bar.Orientation == Orientation.Vertical ? new DragDeltaEventArgs(0, e.VerticalChange) : new DragDeltaEventArgs(e.HorizontalChange, 0));
        }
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

    /// <summary>A page on its way: every frame it gets closer to its goal, slower at the end.</summary>
    private sealed class Slide
    {
        private readonly ScrollViewer _view;
        private double _at;
        private TimeSpan _last;

        public Slide(ScrollViewer view, double goal)
        {
            (_view, _at, Goal) = (view, view.VerticalOffset, goal);
            CompositionTarget.Rendering += OnFrame;
        }

        public double Goal { get; set; }

        public void Stop()
        {
            CompositionTarget.Rendering -= OnFrame;
            _view.ClearValue(SlideProperty);
        }

        private void OnFrame(object? sender, EventArgs e)
        {
            // It can come more than once for the same frame.
            var now = ((RenderingEventArgs)e).RenderingTime;
            if (now == _last)
            {
                return;
            }

            var passed = _last == default ? 1 / 60d : Math.Min((now - _last).TotalSeconds, 0.05);
            _last = now;
            Goal = Math.Min(Goal, _view.ScrollableHeight);
            _at += (Goal - _at) * (1 - Math.Exp(-passed / Pace));
            var arrived = Math.Abs(Goal - _at) < 0.5;
            _view.ScrollToVerticalOffset(arrived ? Goal : _at);
            if (arrived || !_view.IsVisible)
            {
                Stop();
            }
        }
    }
}
