using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using ModLoader.App.ViewModels;

namespace ModLoader.App.Views;

/// <summary>
/// «Creador de Sprays». The code-behind only turns mouse gestures and dropped files into calls on the view model;
/// pointer positions are read on the 256×256 board, so the scale of the surrounding Viewbox does not matter.
/// </summary>
public partial class SprayCreatorPage : UserControl
{
    private Point _dragStart;

    public SprayCreatorPage() => InitializeComponent();

    private SprayCreatorViewModel? Vm => DataContext as SprayCreatorViewModel;

    private void OnMoveStarted(object sender, DragStartedEventArgs e)
    {
        Vm?.BeginGesture();
        _dragStart = Mouse.GetPosition(Board);
    }

    // Thumb.DragDelta is measured from the press point; the absolute pointer is used instead so nothing drifts.
    private void OnMoveDelta(object sender, DragDeltaEventArgs e)
    {
        var p = Mouse.GetPosition(Board);
        Vm?.MoveBy(p.X - _dragStart.X, p.Y - _dragStart.Y);
    }

    private void OnCornerStarted(object sender, DragStartedEventArgs e) => Vm?.BeginGesture();

    private void OnCornerDelta(object sender, DragDeltaEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string tag } && int.TryParse(tag, out var corner))
        {
            Vm?.ResizeCorner(corner, Mouse.GetPosition(Board));
        }
    }

    private void OnStageWheel(object sender, MouseWheelEventArgs e)
    {
        Vm?.ZoomAt(e.GetPosition(Board), e.Delta > 0 ? 1.1 : 1 / 1.1);
        e.Handled = true;
    }

    private static string? DroppedImage(DragEventArgs e) =>
        e.Data.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } files && SprayCreatorViewModel.IsSupportedImage(files[0]) ? files[0] : null;

    private void OnDragOver(object sender, DragEventArgs e)
    {
        e.Effects = DroppedImage(e) is null ? DragDropEffects.None : DragDropEffects.Copy;
        e.Handled = true;
    }

    private void OnDrop(object sender, DragEventArgs e)
    {
        if (DroppedImage(e) is { } file)
        {
            Vm?.LoadFileCommand.Execute(file);
        }

        e.Handled = true;
    }
}
