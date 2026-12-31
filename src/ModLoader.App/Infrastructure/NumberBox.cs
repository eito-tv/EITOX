using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using ModLoader.Services.Editing;

namespace ModLoader.App.Infrastructure;

/// <summary>
/// The number beside a bar, to read it or to write it: a click takes it all, what is written is seen at once and the arrows go
/// one by one. Out of the limits, it stays at the nearest one when it is left.
/// </summary>
public sealed class NumberBox : TextBox
{
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(nameof(Value), typeof(double), typeof(NumberBox),
        new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, _) => ((NumberBox)d).OnValueChanged()) { DefaultUpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged });

    public static readonly DependencyProperty FromProperty = DependencyProperty.Register(nameof(From), typeof(double), typeof(NumberBox), new PropertyMetadata(0d));
    public static readonly DependencyProperty ToProperty = DependencyProperty.Register(nameof(To), typeof(double), typeof(NumberBox), new PropertyMetadata(100d));
    public static readonly DependencyProperty UnitProperty = DependencyProperty.Register(nameof(Unit), typeof(string), typeof(NumberBox), new PropertyMetadata(string.Empty, (d, _) => ((NumberBox)d).Write()));
    public static readonly DependencyProperty TimesProperty = DependencyProperty.Register(nameof(Times), typeof(double), typeof(NumberBox), new PropertyMetadata(1d, (d, _) => ((NumberBox)d).Write()));

    private bool _isWriting, _isTyping;

    public NumberBox()
    {
        MaxLength = 6;
        Write();
    }

    public double Value
    {
        get => (double)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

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

    /// <summary>« %», «°»: only while it is not being written.</summary>
    public string Unit
    {
        get => (string)GetValue(UnitProperty);
        set => SetValue(UnitProperty, value);
    }

    /// <summary>100 to show 1.5 as 150.</summary>
    public double Times
    {
        get => (double)GetValue(TimesProperty);
        set => SetValue(TimesProperty, value);
    }

    private void OnValueChanged()
    {
        if (!_isTyping)
        {
            Write();
        }
    }

    private void Write()
    {
        _isWriting = true;
        Text = Math.Round(Value * Times).ToString("0", CultureInfo.InvariantCulture) + (IsKeyboardFocused ? string.Empty : Unit);
        _isWriting = false;
    }

    protected override void OnTextChanged(TextChangedEventArgs e)
    {
        base.OnTextChanged(e);
        // While it is being written only what is already good: on the way to 150 there is a 15.
        if (!_isWriting && IsKeyboardFocused && BarScale.Read(Text) is { } typed && typed / Times is var value && value >= From && value <= To)
        {
            Put(value);
        }
    }

    private void Put(double value)
    {
        _isTyping = true;
        SetCurrentValue(ValueProperty, value);
        _isTyping = false;
    }

    private void Finish()
    {
        if (BarScale.Read(Text) is { } typed)
        {
            Put(Math.Clamp(typed / Times, From, To));
        }

        Write();
    }

    protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnGotKeyboardFocus(e);
        Write();
        SelectAll();
    }

    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnLostKeyboardFocus(e);
        Finish();
    }

    protected override void OnPreviewMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        if (!IsKeyboardFocusWithin)
        {
            Focus();
            e.Handled = true;
        }

        base.OnPreviewMouseLeftButtonDown(e);
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        if (e.Key is Key.Enter or Key.Up or Key.Down)
        {
            Finish();
            if (e.Key is not Key.Enter)
            {
                SetCurrentValue(ValueProperty, Math.Clamp(((Value * Times) + (e.Key is Key.Up ? 1 : -1)) / Times, From, To));
            }

            SelectAll();
            e.Handled = true;
        }

        base.OnPreviewKeyDown(e);
    }
}
