using System.Windows;
using ModLoader.App.ViewModels;

namespace ModLoader.App.Views;

public partial class ConflictsWindow : Window
{
    public ConflictsWindow(ConflictResolutionViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }

    private void OnAccept(object sender, RoutedEventArgs e) => DialogResult = true;

    private void OnCancel(object sender, RoutedEventArgs e) => DialogResult = false;
}
