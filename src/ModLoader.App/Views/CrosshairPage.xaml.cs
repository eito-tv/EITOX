using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using ModLoader.App.Infrastructure;
using ModLoader.App.ViewModels;

namespace ModLoader.App.Views;

/// <summary>
/// «Mira». The code-behind only turns the mouse, the keys and the dropped files into calls on the view model; the pointer is
/// read on the 256×256 board, so the scale of the Viewbox around it does not matter.
/// </summary>
public partial class CrosshairPage : UserControl
{
    private Point _dragStart;
    private bool _isDragging;

    public CrosshairPage()
    {
        InitializeComponent();
        // Shortcuts work as soon as the page is shown.
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible)
            {
                Dispatcher.BeginInvoke(() => Focus(), System.Windows.Threading.DispatcherPriority.Input);
            }
        };
    }

    private CrosshairViewModel? Vm => DataContext as CrosshairViewModel;

    private void OnMoveStarted(object sender, DragStartedEventArgs e)
    {
        Focus();
        _dragStart = Mouse.GetPosition(Table);
        _isDragging = Vm?.SelectAt(_dragStart) == true;
        if (_isDragging)
        {
            Vm?.BeginMove();
        }
    }

    // Thumb.DragDelta is measured from the press point; the absolute pointer is used instead so nothing drifts.
    private void OnMoveDelta(object sender, DragDeltaEventArgs e)
    {
        if (_isDragging)
        {
            var p = Mouse.GetPosition(Table);
            // Holding Alt moves freely, without the magnet of the middle.
            Vm?.MoveBy(p.X - _dragStart.X, p.Y - _dragStart.Y, (Keyboard.Modifiers & ModifierKeys.Alt) == 0);
        }
    }

    private void OnMoveCompleted(object sender, DragCompletedEventArgs e)
    {
        if (_isDragging)
        {
            _isDragging = false;
            Vm?.EndMove();
        }
    }

    private void OnWheel(object sender, MouseWheelEventArgs e)
    {
        Vm?.Zoom(e.Delta > 0);
        e.Handled = true;
    }

    /// <summary>Ctrl+Z, Ctrl+Y (or Ctrl+Shift+Z), Ctrl+V, Supr and the arrows; inside a text box they keep their usual meaning.</summary>
    private void OnPageKeyDown(object sender, KeyEventArgs e)
    {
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

        if (!vm.HasSelection)
        {
            return;
        }

        // The arrows only from the board: on a slider or a list they are theirs.
        var step = shift ? 5 : 1;
        var (x, y) = e.Key switch { Key.Left => (-step, 0), Key.Right => (step, 0), Key.Up => (0, -step), Key.Down => (0, step), _ => (0, 0) };
        if (e.Key == Key.Delete)
        {
            vm.DeletePieceCommand.Execute(null);
            e.Handled = true;
        }
        else if ((x, y) != (0, 0) && ReferenceEquals(Keyboard.FocusedElement, this))
        {
            vm.Nudge(x, y);
            e.Handled = true;
        }
    }

    private static string? DroppedImage(DragEventArgs e) =>
        e.Data.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } files && PictureFiles.IsSupported(files[0]) ? files[0] : null;

    private void OnDragOver(object sender, DragEventArgs e)
    {
        e.Effects = DroppedImage(e) is null || Vm?.IsLocked == true ? DragDropEffects.None : DragDropEffects.Copy;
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
