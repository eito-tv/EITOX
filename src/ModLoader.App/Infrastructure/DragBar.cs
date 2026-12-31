using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using ModLoader.Services.Editing;

namespace ModLoader.App.Infrastructure;

/// <summary>
/// Every slider of EITOX: pressed anywhere, the knob goes there and stays with the mouse until it is let go, also outside the bar.
/// It goes in even numbers and holds a little at the round ones (<see cref="BarScale.StopsOf"/>); with Shift, one by one.
/// </summary>
public static class DragBar
{
    public static readonly DependencyProperty IsOnProperty = DependencyProperty.RegisterAttached("IsOn", typeof(bool), typeof(DragBar), new PropertyMetadata(false, OnIsOnChanged));

    private static readonly DependencyPropertyKey IsDraggingKey = DependencyProperty.RegisterAttachedReadOnly("IsDragging", typeof(bool), typeof(DragBar), new PropertyMetadata(false));
    public static readonly DependencyProperty IsDraggingProperty = IsDraggingKey.DependencyProperty;

    /// <summary>From the middle of the knob to where it was taken.</summary>
    private static double _hold;

    public static bool GetIsOn(DependencyObject element) => (bool)(element ?? throw new ArgumentNullException(nameof(element))).GetValue(IsOnProperty);
    public static void SetIsOn(DependencyObject element, bool value) => (element ?? throw new ArgumentNullException(nameof(element))).SetValue(IsOnProperty, value);
    public static bool GetIsDragging(DependencyObject element) => (bool)(element ?? throw new ArgumentNullException(nameof(element))).GetValue(IsDraggingProperty);

    private static void OnIsOnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is Slider bar && e.NewValue is true)
        {
            bar.PreviewMouseLeftButtonDown += OnDown;
            bar.PreviewMouseMove += OnMove;
            bar.PreviewMouseLeftButtonUp += OnUp;
            bar.LostMouseCapture += (s, _) => ((Slider)s).SetValue(IsDraggingKey, false);
        }
    }

    private static Track? TrackOf(Slider bar) => bar.Template?.FindName("PART_Track", bar) as Track;

    private static void OnDown(object sender, MouseButtonEventArgs e)
    {
        var bar = (Slider)sender;
        if (TrackOf(bar) is not { Thumb: { } knob } || !bar.CaptureMouse())
        {
            return;
        }

        bar.Focus();
        bar.SetValue(IsDraggingKey, true);
        var at = e.GetPosition(knob).X - (knob.ActualWidth / 2);
        _hold = Math.Abs(at) <= knob.ActualWidth / 2 ? at : 0; // taken by the knob, it does not jump
        if (_hold == 0)
        {
            Follow(bar, e);
        }

        e.Handled = true;
    }

    private static void OnMove(object sender, MouseEventArgs e)
    {
        if (sender is Slider bar && GetIsDragging(bar))
        {
            Follow(bar, e);
            e.Handled = true;
        }
    }

    private static void OnUp(object sender, MouseButtonEventArgs e)
    {
        if (sender is Slider bar && GetIsDragging(bar))
        {
            bar.ReleaseMouseCapture();
            e.Handled = true;
        }
    }

    private static void Follow(Slider bar, MouseEventArgs e)
    {
        if (TrackOf(bar) is not { Thumb: { } knob } track || track.ActualWidth <= knob.ActualWidth)
        {
            return;
        }

        var value = BarScale.At(e.GetPosition(track).X - _hold - (knob.ActualWidth / 2), track.ActualWidth - knob.ActualWidth, bar.Minimum, bar.Maximum, StepOf(bar),
            Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
        if (value != bar.Value)
        {
            bar.SetCurrentValue(RangeBase.ValueProperty, value);
        }
    }

    private static double StepOf(Slider bar) => bar.IsSnapToTickEnabled ? bar.TickFrequency : Math.Min(bar.SmallChange, (bar.Maximum - bar.Minimum) / 50);
}

/// <summary>The marks under a bar: where it holds.</summary>
public sealed class BarMarks : FrameworkElement
{
    public static readonly DependencyProperty FromProperty = DependencyProperty.Register(nameof(From), typeof(double), typeof(BarMarks), new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty ToProperty = DependencyProperty.Register(nameof(To), typeof(double), typeof(BarMarks), new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty BrushProperty = DependencyProperty.Register(nameof(Brush), typeof(Brush), typeof(BarMarks), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty KnobProperty = DependencyProperty.Register(nameof(Knob), typeof(double), typeof(BarMarks), new FrameworkPropertyMetadata(16d, FrameworkPropertyMetadataOptions.AffectsRender));

    public double From
    {
        get => (double)GetValue(FromProperty);
        set => SetValue(FromProperty, value);
    }

    public double To
    {
        get => (double)GetValue(ToProperty);
        set => SetValue(ToProperty, value);
    }

    public Brush? Brush
    {
        get => (Brush?)GetValue(BrushProperty);
        set => SetValue(BrushProperty, value);
    }

    /// <summary>How wide the knob is: its middle never gets to the edges.</summary>
    public double Knob
    {
        get => (double)GetValue(KnobProperty);
        set => SetValue(KnobProperty, value);
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        var width = ActualWidth - Knob;
        if (To <= From || width <= 0)
        {
            return;
        }

        foreach (var stop in BarScale.StopsOf(From, To))
        {
            drawingContext.DrawRectangle(Brush, null, new Rect(Math.Round((Knob / 2) + ((stop - From) / (To - From) * width)) - 1, 0, 2, ActualHeight));
        }
    }
}
