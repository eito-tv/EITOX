using System.Windows;
using System.Windows.Controls;

namespace ModLoader.App.Views;

/// <summary>What can be put on the canvas, beside it: a picture, a text or a ready-made shape.</summary>
public partial class LayerRail : UserControl
{
    public LayerRail() => InitializeComponent();

    private void OnShapesClick(object sender, RoutedEventArgs e) => ShapesPopup.IsOpen = !ShapesPopup.IsOpen;

    private void OnShapeChosen(object sender, RoutedEventArgs e) => ShapesPopup.IsOpen = false;
}
