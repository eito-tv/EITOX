using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace ModLoader.App.Views;

/// <summary>«Linterna». The canvas is <see cref="LayerBoard"/>; its shortcuts work anywhere on the page.</summary>
public partial class FlashlightPage : UserControl
{
    public FlashlightPage()
    {
        InitializeComponent();
        Board.Moving += (_, _) => Focus();
        // Shortcuts work as soon as the page is shown.
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible)
            {
                Dispatcher.BeginInvoke(() => Focus(), System.Windows.Threading.DispatcherPriority.Input);
            }
        };
    }

    private void OnPageKeyDown(object sender, KeyEventArgs e) => Board.OnPageKey(this, e);

    private void OnDragOver(object sender, DragEventArgs e) => Board.OnFileOver(e);

    private void OnDrop(object sender, DragEventArgs e) => Board.OnFileDropped(e);
}
