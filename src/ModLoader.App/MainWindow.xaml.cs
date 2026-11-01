using System.Windows;
using System.Windows.Controls;
using ModLoader.App.ViewModels;

namespace ModLoader.App;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
    }

    /// <summary>Keeps the nav rail's checked item in sync with the current page.</summary>
    private void NavItem_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is RadioButton { DataContext: PageViewModel page } button && DataContext is MainViewModel vm)
        {
            button.IsChecked = ReferenceEquals(vm.Current, page);
            vm.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName == nameof(MainViewModel.Current))
                {
                    button.IsChecked = ReferenceEquals(vm.Current, page);
                }
            };
        }
    }
}
