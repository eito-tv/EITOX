using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace ModLoader.App.Views;

/// <summary>«Tu L4D2 en Steam». The canvas is <see cref="LayerBoard"/>; its shortcuts work anywhere while something is being made.</summary>
public partial class SteamLookPage : UserControl
{
    public SteamLookPage()
    {
        InitializeComponent();
        Board.Moving += (_, _) => Focus();
        // Shortcuts work as soon as the editor is open.
        Board.IsVisibleChanged += (_, _) =>
        {
            if (Board.IsVisible)
            {
                Dispatcher.BeginInvoke(() => Focus(), System.Windows.Threading.DispatcherPriority.Input);
            }
        };
    }

    private void OnPageKeyDown(object sender, KeyEventArgs e) => Board.OnPageKey(this, e);

    private void OnDragOver(object sender, DragEventArgs e) => Board.OnFileOver(e);

    private void OnDrop(object sender, DragEventArgs e) => Board.OnFileDropped(e);
}
