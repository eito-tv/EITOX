using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ModLoader.Config.Autoexec;
using ModLoader.Core;

namespace ModLoader.App.Infrastructure;

/// <summary>
/// The button of a key: press it and then the key (or the wheel, or an extra button of the mouse) it should be.
/// Escape and Tab leave it as it was.
/// </summary>
public sealed class KeyCapture : Button
{
    /// <summary>Name the game gives to the key («f3», «mouse4»); empty, none yet.</summary>
    public static readonly DependencyProperty SourceKeyProperty = DependencyProperty.Register(nameof(SourceKey), typeof(string), typeof(KeyCapture),
        new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, _) => ((KeyCapture)d).Say()));

    private static readonly DependencyPropertyKey ListeningKey = DependencyProperty.RegisterReadOnly(nameof(IsListening), typeof(bool), typeof(KeyCapture),
        new PropertyMetadata(false, (d, _) => ((KeyCapture)d).Say()));

    public static readonly DependencyProperty IsListeningProperty = ListeningKey.DependencyProperty;

    public KeyCapture() => Say();

    public string SourceKey
    {
        get => (string)GetValue(SourceKeyProperty);
        set => SetValue(SourceKeyProperty, value);
    }

    public bool IsListening
    {
        get => (bool)GetValue(IsListeningProperty);
        private set => SetValue(ListeningKey, value);
    }

    private void Say() => Content = IsListening ? Lang.T("Pulsa una tecla…") : string.IsNullOrEmpty(SourceKey) ? Lang.T("Elige una tecla") : Lang.T(SourceKeys.Display(SourceKey));

    private void Take(string? name)
    {
        if (name is not null)
        {
            SetCurrentValue(SourceKeyProperty, name);
        }

        IsListening = false;
    }

    protected override void OnClick()
    {
        base.OnClick();
        IsListening = !IsListening;
        Focus();
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnPreviewKeyDown(e);
        if (!IsListening)
        {
            return;
        }

        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key is Key.Escape or Key.Tab)
        {
            Take(null);
            e.Handled = key is Key.Escape;
        }
        else if (GameName(key) is { } name)
        {
            Take(name);
            e.Handled = true;
        }
    }

    protected override void OnPreviewMouseDown(MouseButtonEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnPreviewMouseDown(e);
        var name = e.ChangedButton switch { MouseButton.Middle => "mouse3", MouseButton.XButton1 => "mouse4", MouseButton.XButton2 => "mouse5", _ => null };
        if (IsListening && name is not null)
        {
            Take(name);
            e.Handled = true;
        }
    }

    protected override void OnPreviewMouseWheel(MouseWheelEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnPreviewMouseWheel(e);
        if (IsListening)
        {
            Take(e.Delta > 0 ? "mwheelup" : "mwheeldown");
            e.Handled = true;
        }
    }

    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnLostKeyboardFocus(e);
        IsListening = false;
    }

    /// <summary>WPF key → the name the game gives it (null for keys it cannot use).</summary>
    private static string? GameName(Key key) => key switch
    {
        >= Key.A and <= Key.Z => ((char)('a' + (key - Key.A))).ToString(),
        >= Key.D0 and <= Key.D9 => ((char)('0' + (key - Key.D0))).ToString(),
        >= Key.F1 and <= Key.F12 => "f" + (key - Key.F1 + 1),
        Key.NumPad0 => "kp_ins",
        Key.NumPad1 => "kp_end",
        Key.NumPad2 => "kp_downarrow",
        Key.NumPad3 => "kp_pgdn",
        Key.NumPad4 => "kp_leftarrow",
        Key.NumPad5 => "kp_5",
        Key.NumPad6 => "kp_rightarrow",
        Key.NumPad7 => "kp_home",
        Key.NumPad8 => "kp_uparrow",
        Key.NumPad9 => "kp_pgup",
        Key.Divide => "kp_slash",
        Key.Multiply => "kp_multiply",
        Key.Subtract => "kp_minus",
        Key.Add => "kp_plus",
        Key.Decimal => "kp_del",
        Key.Space => "space",
        Key.Enter => "enter",
        Key.Back => "backspace",
        Key.CapsLock => "capslock",
        Key.Insert => "ins",
        Key.Delete => "del",
        Key.Home => "home",
        Key.End => "end",
        Key.PageUp => "pgup",
        Key.PageDown => "pgdn",
        Key.Up => "uparrow",
        Key.Down => "downarrow",
        Key.Left => "leftarrow",
        Key.Right => "rightarrow",
        Key.LeftShift => "shift",
        Key.RightShift => "rshift",
        Key.LeftCtrl => "ctrl",
        Key.RightCtrl => "rctrl",
        Key.LeftAlt => "alt",
        Key.RightAlt => "ralt",
        Key.OemComma => ",",
        Key.OemPeriod => ".",
        Key.OemMinus => "-",
        Key.OemPlus => "=",
        Key.OemQuestion => "/",
        Key.Oem1 => "semicolon",
        Key.OemQuotes => "'",
        Key.OemOpenBrackets => "[",
        Key.Oem6 => "]",
        Key.Oem5 => "\\",
        Key.Oem3 => "`",
        _ => null,
    };
}
