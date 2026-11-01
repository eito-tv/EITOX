using System.Windows;
using ModLoader.App.ViewModels;

namespace ModLoader.App.Views;

public partial class PackageEditorWindow : Window
{
    public PackageEditorWindow(PackageEditorViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        Infrastructure.ListReorder.Enable(EntryList, (item, index) => viewModel.MoveTo((PackageEntryViewModel)item, index));
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        Infrastructure.TitleBar.ApplyDark(this, (System.Windows.Media.Color)FindResource("BgColor"));
    }

    private void OnAccept(object sender, RoutedEventArgs e) => DialogResult = true;

    private void OnCancel(object sender, RoutedEventArgs e) => DialogResult = false;
}
