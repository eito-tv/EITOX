using System.Windows;
using ModLoader.App.ViewModels;
using ModLoader.Services;

namespace ModLoader.App.Views;

public partial class PackageSummaryWindow : Window
{
    public PackageSummaryWindow(PackageSummary summary)
    {
        ArgumentNullException.ThrowIfNull(summary);
        InitializeComponent();
        DataContext = summary;
        SizeRun.Text = ModItemViewModel.FormatSize(summary.TotalBytes);
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        Infrastructure.TitleBar.ApplyDark(this, (System.Windows.Media.Color)FindResource("BgColor"));
    }

    private void OnAccept(object sender, RoutedEventArgs e) => DialogResult = true;

    private void OnCancel(object sender, RoutedEventArgs e) => DialogResult = false;
}
