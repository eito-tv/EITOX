using System.Windows.Controls;

namespace ModLoader.App.Views;

/// <summary>«Tu L4D2 en Steam». The canvas and its shortcuts are in <see cref="PictureBench"/>.</summary>
public partial class SteamLookPage : UserControl
{
    public SteamLookPage()
    {
        InitializeComponent();
        Bench.Serve(this);
    }
}
