using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using ModLoader.App.Infrastructure;
using ModLoader.App.ViewModels;
using ModLoader.Services.Editing;

namespace ModLoader.App.Views;

/// <summary>
/// The canvas of <see cref="LayerTools"/>. The code-behind only turns the mouse, the keys and the dropped files into calls on it;
/// the pointer is read on the board, so the scale of the Viewbox around it does not matter.
/// </summary>
public partial class LayerBoard : UserControl
{
    private Point _dragStart;
    private bool _isDragging;

    public LayerBoard() => InitializeComponent();

    /// <summary>A drag starts: the page takes the keyboard for the arrows.</summary>
    public event EventHandler? Moving;

    private LayerTools? Vm => DataContext as LayerTools;

    /// <summary>Holding Alt moves or scales freely, without the guides' magnet.</summary>
    private static bool Snap => (Keyboard.Modifiers & ModifierKeys.Alt) == 0;

    private void OnMoveStarted(object sender, DragStartedEventArgs e)
    {
        Moving?.Invoke(this, EventArgs.Empty);
        _dragStart = Mouse.GetPosition(Board);
        _isDragging = Vm?.SelectAt(_dragStart) == true;
        if (_isDragging)
        {
            Vm?.BeginGesture();
        }
    }

    // Thumb.DragDelta is measured from the press point; the absolute pointer is used instead so nothing drifts.
    private void OnMoveDelta(object sender, DragDeltaEventArgs e)
    {
        if (_isDragging)
        {
            var p = Mouse.GetPosition(Board);
            Vm?.MoveBy(p.X - _dragStart.X, p.Y - _dragStart.Y, Snap);
        }
    }

    private void OnMoveCompleted(object sender, DragCompletedEventArgs e)
    {
        if (_isDragging)
        {
            _isDragging = false;
            Vm?.EndGesture();
        }
    }

    private void OnHandleStarted(object sender, DragStartedEventArgs e) => Vm?.BeginGesture();

    private void OnHandleDelta(object sender, DragDeltaEventArgs e)
    {
        if (sender is FrameworkElement { Tag: CanvasHandle handle })
        {
            Vm?.Resize(handle, Mouse.GetPosition(Board), Snap);
        }
    }

    private void OnHandleCompleted(object sender, DragCompletedEventArgs e) => Vm?.EndGesture();

    /// <summary>The wheel scales the selection around the pointer.</summary>
    private void OnWheel(object sender, MouseWheelEventArgs e)
    {
        Vm?.ZoomAt(e.GetPosition(Board), e.Delta > 0 ? 1.1 : 1 / 1.1);
        e.Handled = true;
    }

    /// <summary>Ctrl+Z, Ctrl+Y (or Ctrl+Shift+Z), Ctrl+V, Supr and the arrows; inside a text box they keep their usual meaning.</summary>
    /// <param name="page">Who has the keyboard while nothing in particular does.</param>
    public void OnPageKey(object page, KeyEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        if (Vm is not { } vm || Keyboard.FocusedElement is TextBox)
        {
            return;
        }

        var shift = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
        if ((Keyboard.Modifiers & ModifierKeys.Control) != 0)
        {
            ICommand? command = e.Key switch
            {
                Key.Z when shift => vm.RedoCommand,
                Key.Z => vm.UndoCommand,
                Key.Y => vm.RedoCommand,
                Key.V => vm.PasteCommand,
                _ => null,
            };
            if (command is not null)
            {
                if (command.CanExecute(null))
                {
                    command.Execute(null);
                }

                e.Handled = true;
            }

            return;
        }

        if (e.Key == Key.Delete && vm.HasSelection)
        {
            vm.DeleteLayerCommand.Execute(null);
            e.Handled = true;
            return;
        }

        // Only from the canvas: on a slider or a list the arrows are theirs.
        var step = shift ? 10 : 1;
        var (dx, dy) = e.Key switch { Key.Left => (-step, 0), Key.Right => (step, 0), Key.Up => (0, -step), Key.Down => (0, step), _ => (0, 0) };
        if ((dx, dy) != (0, 0) && ReferenceEquals(Keyboard.FocusedElement, page) && vm.HasSelection)
        {
            vm.Nudge(dx, dy);
            e.Handled = true;
        }
    }

    private static string? DroppedImage(DragEventArgs e) =>
        e.Data.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } files && PictureFiles.IsSupported(files[0]) ? files[0] : null;

    /// <summary>For the page, whose area for dropping is bigger than the canvas.</summary>
    public void OnFileOver(DragEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        e.Effects = DroppedImage(e) is null || Vm?.CanEdit != true ? DragDropEffects.None : DragDropEffects.Copy;
        e.Handled = true;
    }

    public void OnFileDropped(DragEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        if (DroppedImage(e) is { } file)
        {
            Vm?.LoadFileCommand.Execute(file);
        }

        e.Handled = true;
    }
}
