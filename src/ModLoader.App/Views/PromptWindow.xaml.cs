using System.Windows;

namespace ModLoader.App.Views;

public partial class PromptWindow : Window
{
    public PromptWindow(string title, string message, string placeholder)
    {
        InitializeComponent();
        Title = title;
        Message.Text = message;
        Placeholder.Text = placeholder;
        Input.TextChanged += (_, _) => Placeholder.Visibility = Input.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        Loaded += (_, _) => Input.Focus();
    }

    public string Value => Input.Text.Trim();

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        Infrastructure.TitleBar.ApplyDark(this, (System.Windows.Media.Color)FindResource("BgColor"));
    }

    private void OnAccept(object sender, RoutedEventArgs e) => DialogResult = Value.Length > 0;

    private void OnCancel(object sender, RoutedEventArgs e) => DialogResult = false;
}
