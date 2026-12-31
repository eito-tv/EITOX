using System.Windows;
using System.Windows.Controls;

namespace ModLoader.App.Views;

/// <summary>
/// The canvas of a picture with its heading, its ways to start and its tools: the same in «Tu L4D2 en Steam» and «Menú del juego».
/// Its page gives it what it shows (SteamLookViewModel, MenuArtViewModel).
/// </summary>
public partial class PictureBench : UserControl
{
    public PictureBench() => InitializeComponent();

    /// <summary>The shortcuts of the canvas work anywhere on <paramref name="page"/>, as soon as it is open.</summary>
    public void Serve(UserControl page)
    {
        ArgumentNullException.ThrowIfNull(page);
        page.PreviewKeyDown += (_, e) => Board.OnPageKey(page, e);
        Board.Moving += (_, _) => page.Focus();
        Board.IsVisibleChanged += (_, _) =>
        {
            if (Board.IsVisible)
            {
                Dispatcher.BeginInvoke(() => page.Focus(), System.Windows.Threading.DispatcherPriority.Input);
            }
        };
    }

    private void OnDragOver(object sender, DragEventArgs e) => Board.OnFileOver(e);

    private void OnDrop(object sender, DragEventArgs e) => Board.OnFileDropped(e);
}
