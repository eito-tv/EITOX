using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ModLoader.App.ViewModels;

namespace ModLoader.App.Views;

/// <summary>
/// «Menú principal». The code-behind only turns pointer gestures and dropped files into calls on the view model: dragging the
/// preview moves the frame, the wheel zooms, and a dropped picture, video or .bik is opened.
/// </summary>
public partial class BackgroundsPage : UserControl
{
    private Point? _dragFrom;

    public BackgroundsPage() => InitializeComponent();

    private BackgroundsViewModel? Vm => DataContext as BackgroundsViewModel;

    private static string? DroppedFile(DragEventArgs e) =>
        e.Data.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } files && BackgroundsViewModel.IsSupported(files[0]) ? files[0] : null;

    private void OnDragOver(object sender, DragEventArgs e)
    {
        e.Effects = DroppedFile(e) is null ? DragDropEffects.None : DragDropEffects.Copy;
        e.Handled = true;
    }

    private void OnDrop(object sender, DragEventArgs e)
    {
        if (DroppedFile(e) is { } file)
        {
            Vm?.LoadPictureCommand.Execute(file);
        }

        e.Handled = true;
    }

    private void OnStageDown(object sender, MouseButtonEventArgs e)
    {
        if (Vm?.Slot.CanEditFrame != true)
        {
            return;
        }

        _dragFrom = e.GetPosition(Stage);
        Stage.CaptureMouse();
        Stage.Cursor = Cursors.SizeAll;
        e.Handled = true;
    }

    private void OnStageMove(object sender, MouseEventArgs e)
    {
        if (_dragFrom is not { } from || Vm is not { } vm)
        {
            return;
        }

        var now = e.GetPosition(Stage);
        vm.Slot.PanBy((now.X - from.X) / Stage.ActualWidth, (now.Y - from.Y) / Stage.ActualHeight);
        _dragFrom = now;
    }

    private void OnStageUp(object sender, MouseButtonEventArgs e)
    {
        if (_dragFrom is null)
        {
            return;
        }

        _dragFrom = null;
        Stage.ReleaseMouseCapture();
        Stage.Cursor = null;
    }

    private void OnStageWheel(object sender, MouseWheelEventArgs e)
    {
        if (Vm?.Slot.CanEditFrame == true)
        {
            Vm.Slot.ZoomBy(e.Delta > 0 ? 1.1 : 1 / 1.1);
            e.Handled = true;
        }
    }
}
