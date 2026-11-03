using System.Windows;
using ModLoader.App.ViewModels;

namespace ModLoader.App.Views;

/// <summary>Confirmation as a visual list of mods (thumbnail, title, state pill) instead of a wall of text.</summary>
public partial class ModListWindow : Window
{
    public ModListWindow(string title, string intro, IReadOnlyList<ModPill> mods, string confirmText, string cancelText)
    {
        InitializeComponent();
        Heading.Text = title;
        Intro.Text = intro;
        Mods.ItemsSource = mods;
        ConfirmLabel.Text = confirmText;
        CancelButton.Content = cancelText;
        System.Windows.Automation.AutomationProperties.SetName(ConfirmButton, confirmText);
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        Infrastructure.TitleBar.ApplyDark(this, (System.Windows.Media.Color)FindResource("BgColor"));
    }

    private void OnAccept(object sender, RoutedEventArgs e) => DialogResult = true;

    private void OnCancel(object sender, RoutedEventArgs e) => DialogResult = false;
}
