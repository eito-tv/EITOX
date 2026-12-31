using System.Windows.Controls;

namespace ModLoader.App.Views;

/// <summary>The editor of a picture of «Menú del juego». The canvas and its shortcuts are in <see cref="PictureBench"/>.</summary>
public partial class MenuArtPane : UserControl
{
    public MenuArtPane()
    {
        InitializeComponent();
        Bench.Serve(this);
    }
}
