using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using ModLoader.Core;
using ModLoader.Services.Sounds;

namespace ModLoader.App.Views;

public enum DialogKind
{
    Info,
    Success,
    Question,
    Warning,
    Danger,
    Error,
}

public enum DialogChoice
{
    Cancel,
    Primary,
    Secondary,
}

/// <summary>EITOX's own notice window (no Windows MessageBox, no alert sounds): tone colour, icon, short text and up to three buttons.</summary>
public partial class EitoxDialog : Window
{
    public EitoxDialog(DialogKind kind, string title, string message, string primary, string? secondary = null, string? cancel = "Cancelar")
    {
        InitializeComponent();
        Title = title;
        Heading.Text = title;
        Body.Text = message;
        PrimaryButton.Content = primary;
        if (secondary is not null)
        {
            SecondaryButton.Content = secondary;
            SecondaryButton.Visibility = Visibility.Visible;
        }

        if (cancel is null)
        {
            CancelButton.Visibility = Visibility.Collapsed;
            PrimaryButton.IsCancel = true;
        }
        else
        {
            CancelButton.Content = Lang.T(cancel);
        }

        var (brushKey, glyph) = kind switch
        {
            DialogKind.Success => ("Ok", ""),
            DialogKind.Question => ("Accent", ""),
            DialogKind.Warning => ("Warn", ""),
            DialogKind.Danger => ("Danger", ""),
            DialogKind.Error => ("Danger", ""),
            _ => ("Accent", ""),
        };
        var tone = (SolidColorBrush)FindResource(brushKey);
        Edge.Background = tone;
        Glyph.Text = glyph;
        Glyph.Foreground = tone;
        Badge.Background = Soft(tone.Color, 0x26);
        Badge.BorderBrush = Soft(tone.Color, 0x66);
        Root.BorderBrush = Soft(tone.Color, 0x55);
        if (kind is DialogKind.Danger)
        {
            // Destructive confirmations: the safe answer is the default one.
            PrimaryButton.Style = (Style)FindResource("DangerButton");
            PrimaryButton.IsDefault = false;
            CancelButton.IsDefault = true;
        }

        Loaded += (_, _) =>
        {
            (CancelButton.IsDefault ? CancelButton : PrimaryButton).Focus();
            Infrastructure.Sfx.Play(kind switch
            {
                DialogKind.Success => UiSound.Success,
                DialogKind.Warning or DialogKind.Danger or DialogKind.Error => UiSound.Warning,
                _ => UiSound.Notice,
            });
        };
    }

    public DialogChoice Choice { get; private set; } = DialogChoice.Cancel;

    /// <summary>Shows the notice over <paramref name="owner"/> (or centred on screen when there is no window yet).</summary>
    public static DialogChoice Show(Window? owner, DialogKind kind, string title, string message, string primary, string? secondary = null, string? cancel = "Cancelar")
    {
        var dialog = new EitoxDialog(kind, title, message, primary, secondary, cancel);
        if (owner is { IsVisible: true })
        {
            dialog.Owner = owner;
        }
        else
        {
            dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            dialog.ShowInTaskbar = true;
        }

        dialog.ShowDialog();
        return dialog.Choice;
    }

    private static SolidColorBrush Soft(Color c, byte alpha)
    {
        var b = new SolidColorBrush(Color.FromArgb(alpha, c.R, c.G, c.B));
        b.Freeze();
        return b;
    }

    private void OnDrag(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed)
        {
            DragMove();
        }
    }

    private void OnPrimary(object sender, RoutedEventArgs e) => Finish(DialogChoice.Primary);

    private void OnSecondary(object sender, RoutedEventArgs e) => Finish(DialogChoice.Secondary);

    private void OnCancel(object sender, RoutedEventArgs e) => Finish(DialogChoice.Cancel);

    private void Finish(DialogChoice choice)
    {
        Choice = choice;
        DialogResult = choice != DialogChoice.Cancel;
    }
}
