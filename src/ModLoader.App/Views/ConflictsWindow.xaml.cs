using System.Windows;
using ModLoader.App.ViewModels;

namespace ModLoader.App.Views;

public partial class ConflictsWindow : Window
{
    public ConflictsWindow(ConflictResolutionViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        Infrastructure.ListReorder.Enable(OrderList, (item, index) => viewModel.MoveTo((PriorityItemViewModel)item, index));
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        Infrastructure.TitleBar.ApplyDark(this, (System.Windows.Media.Color)FindResource("BgColor"));
    }

    private void OnAccept(object sender, RoutedEventArgs e) => DialogResult = true;

    private void OnCancel(object sender, RoutedEventArgs e) => DialogResult = false;
}
