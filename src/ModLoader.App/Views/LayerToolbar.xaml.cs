using System.Windows;
using System.Windows.Controls;

namespace ModLoader.App.Views;

/// <summary>What can be done with the selected layer.</summary>
public partial class LayerToolbar : UserControl
{
    public LayerToolbar() => InitializeComponent();

    /// <summary>«Colores» opens its sliders above the button; a click outside closes them.</summary>
    private void OnAdjustClick(object sender, RoutedEventArgs e) => AdjustPopup.IsOpen = !AdjustPopup.IsOpen;

    private void OnCutClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is ViewModels.LayerTools tools)
        {
            tools.IsCutting = !tools.IsCutting;
        }
    }
}
