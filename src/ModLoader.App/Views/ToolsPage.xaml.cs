using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ModLoader.App.ViewModels;

namespace ModLoader.App.Views;

/// <summary>
/// «Herramientas». The code-behind only scrolls things into view, turns key presses into Source key names for the
/// bind builder and passes dropped files to the import analysis; everything else lives in the view model.
/// </summary>
public partial class ToolsPage : UserControl
{
    private ToolsViewModel? _watched;

    public ToolsPage()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Watch();
    }

    private ToolsViewModel? Vm => DataContext as ToolsViewModel;

    private void Watch()
    {
        if (_watched is not null)
        {
            _watched.FocusRequested -= OnFocusRequested;
        }

        _watched = Vm;
        if (_watched is not null)
        {
            _watched.FocusRequested += OnFocusRequested;
        }
    }

    private void OnFocusRequested(ToolModuleViewModel module, int? line) => Dispatcher.BeginInvoke(() =>
    {
        if (ModuleCards.ItemContainerGenerator.ContainerFromItem(module) is FrameworkElement card && card.IsVisible)
        {
            // Put the card's top at the top of the centre column, so the expanded controls are visible.
            var top = card.TransformToAncestor(ModuleCards).Transform(new Point(0, 0)).Y;
            CenterScroll.ScrollToVerticalOffset(Math.Max(0, top));
        }

        if (line is { } n && Vm?.Lines.FirstOrDefault(l => l.Number == n) is { } item)
        {
            LinesList.ScrollIntoView(Vm.Lines[^1]);
            LinesList.ScrollIntoView(item);
        }
    }, System.Windows.Threading.DispatcherPriority.Loaded);

    // ---------- drag and drop of a cfg to import ----------

    private static string? DroppedCfg(DragEventArgs e) =>
        e.Data.GetDataPresent(DataFormats.FileDrop) && e.Data.GetData(DataFormats.FileDrop) is string[] files
            ? files.FirstOrDefault(f => Path.GetExtension(f).Equals(".cfg", StringComparison.OrdinalIgnoreCase) || Path.GetExtension(f).Equals(".txt", StringComparison.OrdinalIgnoreCase))
            : null;

    private void OnDragOver(object sender, DragEventArgs e)
    {
        e.Effects = DroppedCfg(e) is null ? DragDropEffects.None : DragDropEffects.Copy;
        e.Handled = true;
    }

    private async void OnDrop(object sender, DragEventArgs e)
    {
        if (DroppedCfg(e) is { } file && Vm is { } vm)
        {
            e.Handled = true;
            await vm.AnalyzeImportAsync(file);
        }
    }

    // ---------- key capture for the bind builder ----------

    private void OnKeyCapture(object sender, KeyEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: BindsToolModule binds })
        {
            return;
        }

        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key is Key.Tab && Keyboard.Modifiers == ModifierKeys.None)
        {
            return; // keep Tab for keyboard navigation
        }

        if (SourceKeyName(key) is { } name)
        {
            binds.CaptureKey(name);
            e.Handled = true;
        }
    }

    private void OnKeyBoxMouse(object sender, MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: BindsToolModule binds } box)
        {
            return;
        }

        if (!box.IsKeyboardFocused)
        {
            box.Focus();
            e.Handled = true;
            return;
        }

        var name = e.ChangedButton switch
        {
            MouseButton.Middle => "mouse3",
            MouseButton.XButton1 => "mouse4",
            MouseButton.XButton2 => "mouse5",
            _ => null,
        };
        if (name is not null)
        {
            binds.CaptureKey(name);
            e.Handled = true;
        }
    }

    private void OnKeyBoxWheel(object sender, MouseWheelEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: BindsToolModule binds, IsKeyboardFocused: true })
        {
            binds.CaptureKey(e.Delta > 0 ? "mwheelup" : "mwheeldown");
            e.Handled = true;
        }
    }

    /// <summary>WPF key → Source engine key name (null for keys the engine cannot bind).</summary>
    internal static string? SourceKeyName(Key key)
    {
        if (key is >= Key.A and <= Key.Z)
        {
            return ((char)('a' + (key - Key.A))).ToString();
        }

        if (key is >= Key.D0 and <= Key.D9)
        {
            return ((char)('0' + (key - Key.D0))).ToString();
        }

        if (key is >= Key.F1 and <= Key.F12)
        {
            return "f" + (key - Key.F1 + 1);
        }

        return key switch
        {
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
}
