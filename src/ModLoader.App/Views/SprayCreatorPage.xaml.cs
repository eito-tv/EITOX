using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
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

    /// <summary>Holding Alt moves or scales freely, without the guides' magnet.</summary>
    private static bool Snap => (Keyboard.Modifiers & ModifierKeys.Alt) == 0;

    private void OnMoveStarted(object sender, DragStartedEventArgs e)
    {
        Vm?.BeginGesture();
        _dragStart = Mouse.GetPosition(Board);
    }

    // Thumb.DragDelta is measured from the press point; the absolute pointer is used instead so nothing drifts.
    private void OnMoveDelta(object sender, DragDeltaEventArgs e)
    {
        var p = Mouse.GetPosition(Board);
        Vm?.MoveBy(p.X - _dragStart.X, p.Y - _dragStart.Y, Snap);
    }

    private void OnCornerStarted(object sender, DragStartedEventArgs e) => Vm?.BeginGesture();

    private void OnCornerDelta(object sender, DragDeltaEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string tag } && int.TryParse(tag, out var corner))
        {
            Vm?.ResizeCorner(corner, Mouse.GetPosition(Board), Snap);
        }
    }

    private void OnGestureCompleted(object sender, DragCompletedEventArgs e) => Vm?.EndGesture();

    // A spray just saved or equipped is selected by the view model; bring it into view so its blink is seen.
    private void OnSpraySelected(object sender, SelectionChangedEventArgs e)
    {
        if (SprayList.SelectedItem is { } item)
        {
            SprayList.ScrollIntoView(item);
        }
    }

    /// <summary>
    /// Selects the row under the pointer on the press and stops the ListBox's own press-and-drag selection: that selection
    /// follows the pointer, so when the layout moved while the button was held, the neighbouring row ended up selected.
    /// Buttons inside a row (the trash can) keep working.
    /// </summary>
    private void OnSprayListMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is not DependencyObject source || IsInsideButton(source))
        {
            return;
        }

        if (ItemsControl.ContainerFromElement(SprayList, source) is ListBoxItem { DataContext: SprayEntry entry })
        {
            SprayList.Focus();
            if (!ReferenceEquals(SprayList.SelectedItem, entry))
            {
                SprayList.SelectedItem = entry;
            }

            e.Handled = true;
        }
    }

    private static bool IsInsideButton(DependencyObject? element)
    {
        for (; element is not null and not ListBoxItem; element = element is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(element) : LogicalTreeHelper.GetParent(element))
        {
            if (element is ButtonBase)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>A file dropped on one of the small canvases goes to that canvas.</summary>
    private void OnSlotDrop(object sender, DragEventArgs e)
    {
        if (DroppedImage(e) is { } file && sender is FrameworkElement { DataContext: CanvasSlot slot })
        {
            _ = Vm?.LoadIntoSlot(file, slot);
        }

        e.Handled = true;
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
