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
    private const double HandleWidth = 14;

    private Point _dragStart;

    /// <summary>The press landed outside the image: it only deselected it, nothing moves.</summary>
    private bool _deselectOnly;
    private SprayCreatorViewModel? _watched;

    public SprayCreatorPage()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => WatchViewModel();
        // Shortcuts work as soon as the page is shown.
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible)
            {
                Dispatcher.BeginInvoke(() => Focus(), System.Windows.Threading.DispatcherPriority.Input);
            }
        };
    }

    private SprayCreatorViewModel? Vm => DataContext as SprayCreatorViewModel;

    // ---------- GIF selection bar (view geometry only: the range itself lives in the view model) ----------

    private void WatchViewModel()
    {
        if (_watched is not null)
        {
            _watched.PropertyChanged -= OnViewModelChanged;
            _watched.ScrollToEntry -= OnScrollToEntry;
        }

        _watched = Vm;
        if (_watched is not null)
        {
            _watched.PropertyChanged += OnViewModelChanged;
            _watched.ScrollToEntry += OnScrollToEntry;
        }

        LayoutRange();
    }

    private void OnViewModelChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(SprayCreatorViewModel.TimelineStart) or nameof(SprayCreatorViewModel.TimelineEnd) or nameof(SprayCreatorViewModel.TimelineCount))
        {
            LayoutRange();
        }
    }

    /// <summary>«Ver spray equipado»: brings that row of «Mis Sprays» into sight.</summary>
    private void OnScrollToEntry(SprayEntry entry) => SprayList.ScrollIntoView(entry);

    private void OnRangeSizeChanged(object sender, SizeChangedEventArgs e) => LayoutRange();

    /// <summary>Pixels between two frames on the bar.</summary>
    private double RangeStep(int count) => count > 1 ? Math.Max(0, RangeCanvas.ActualWidth - HandleWidth) / (count - 1) : 0;

    private void LayoutRange()
    {
        if (Vm is not { TimelineCount: > 0 } vm)
        {
            return;
        }

        var step = RangeStep(vm.TimelineCount);
        var x0 = vm.TimelineStart * step;
        var x1 = vm.TimelineEnd * step;
        Canvas.SetLeft(LowerHandle, x0);
        Canvas.SetLeft(UpperHandle, x1);
        Canvas.SetLeft(RangeFill, x0 + (HandleWidth / 2));
        RangeFill.Width = Math.Max(0, x1 - x0);
    }

    /// <summary>The frame under the pointer on the bar.</summary>
    private int FrameAtPointer(int count)
    {
        var step = RangeStep(count);
        return step <= 0 ? 0 : (int)Math.Round((Mouse.GetPosition(RangeCanvas).X - (HandleWidth / 2)) / step);
    }

    private void OnLowerHandleDrag(object sender, DragDeltaEventArgs e)
    {
        if (Vm is { TimelineCount: > 0 } vm)
        {
            vm.SetRange(Math.Min(FrameAtPointer(vm.TimelineCount), vm.TimelineEnd), vm.TimelineEnd);
        }
    }

    private void OnUpperHandleDrag(object sender, DragDeltaEventArgs e)
    {
        if (Vm is { TimelineCount: > 0 } vm)
        {
            vm.SetRange(vm.TimelineStart, Math.Max(FrameAtPointer(vm.TimelineCount), vm.TimelineStart));
        }
    }

    /// <summary>Holding Alt moves or scales freely, without the guides' magnet.</summary>
    private static bool Snap => (Keyboard.Modifiers & ModifierKeys.Alt) == 0;

    private void OnMoveStarted(object sender, DragStartedEventArgs e)
    {
        Focus();
        _dragStart = Mouse.GetPosition(Board);
        // The press selects the layer under it (text, frame band, picture); on empty canvas it only hides the handles.
        _deselectOnly = Vm is { } vm && !vm.SelectAt(_dragStart);
        if (Vm is { } model)
        {
            model.IsImageSelected = !_deselectOnly;
        }

        if (!_deselectOnly)
        {
            Vm?.BeginGesture();
        }
    }

    // Thumb.DragDelta is measured from the press point; the absolute pointer is used instead so nothing drifts.
    private void OnMoveDelta(object sender, DragDeltaEventArgs e)
    {
        if (_deselectOnly)
        {
            return;
        }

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

    /// <summary>Ctrl+Z / Ctrl+Y (or Ctrl+Shift+Z) / Ctrl+V and Supr (removes the selected frame or text) on the page; inside a text box they keep their usual meaning.</summary>
    private void OnPageKeyDown(object sender, KeyEventArgs e)
    {
        if (Vm is not { } vm || Keyboard.FocusedElement is TextBox)
        {
            return;
        }

        if (e.Key == Key.Delete && Keyboard.Modifiers == ModifierKeys.None && vm.ActiveLayer != LayerKind.Image)
        {
            vm.DeleteLayerCommand.Execute(null);
            e.Handled = true;
            return;
        }

        if ((Keyboard.Modifiers & ModifierKeys.Control) == 0)
        {
            return;
        }

        var shift = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
        System.Windows.Input.ICommand? command = e.Key switch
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
    }

    // ---------- View zoom (only the view: the spray does not change) ----------

    private static readonly double[] ZoomSteps = [1, 1.5, 2, 3, 4];
    private int _zoom;

    /// <summary>At 100 % the board fits the area (as large as it can be, up to 820 px); each step makes it larger, with scroll bars.</summary>
    private void ApplyZoom()
    {
        // The area itself (not its viewport, which lags a layout pass behind and shrinks while scroll bars show).
        var fit = Math.Min(820, Math.Max(100, Math.Min(StageScroll.ActualWidth, StageScroll.ActualHeight) - 4));
        var side = Math.Floor(fit * ZoomSteps[_zoom]);
        StageBox.Width = side;
        StageBox.Height = side;
        ZoomText.Text = $"{ZoomSteps[_zoom] * 100:0} %";
    }

    private void SetZoom(int step)
    {
        _zoom = Math.Clamp(step, 0, ZoomSteps.Length - 1);
        ApplyZoom();
    }

    private void OnStageScrollSizeChanged(object sender, SizeChangedEventArgs e) => ApplyZoom();

    private void OnZoomIn(object sender, RoutedEventArgs e) => SetZoom(_zoom + 1);

    private void OnZoomOut(object sender, RoutedEventArgs e) => SetZoom(_zoom - 1);

    private void OnZoomFit(object sender, RoutedEventArgs e) => SetZoom(0);

    /// <summary>«Ajustes» opens its sliders above the button; a click outside closes them.</summary>
    private void OnAdjustClick(object sender, RoutedEventArgs e) => AdjustPopup.IsOpen = !AdjustPopup.IsOpen;

    /// <summary>«Elegir color» puts the last custom colour behind the picture at once and opens the colour panel to change it.</summary>
    private void OnBackgroundColorClick(object sender, RoutedEventArgs e)
    {
        if (Vm is { } vm && !BackgroundColorPopup.IsOpen)
        {
            vm.SetBackgroundCommand.Execute(vm.LastCustomBackground);
        }

        BackgroundColorPopup.IsOpen = !BackgroundColorPopup.IsOpen;
    }

    // The colour strip: hue across, light (top) to dark (bottom); dragging updates the background live.
    private void OnSpectrumDown(object sender, MouseButtonEventArgs e)
    {
        BackgroundSpectrum.CaptureMouse();
        PickSpectrum(e);
    }

    private void OnSpectrumMove(object sender, MouseEventArgs e)
    {
        if (BackgroundSpectrum.IsMouseCaptured)
        {
            PickSpectrum(e);
        }
    }

    private void OnSpectrumUp(object sender, MouseButtonEventArgs e) => BackgroundSpectrum.ReleaseMouseCapture();

    private void PickSpectrum(MouseEventArgs e)
    {
        var p = e.GetPosition(BackgroundSpectrum);
        Vm?.PickBackgroundFromSpectrum(p.X / Math.Max(1, BackgroundSpectrum.ActualWidth), p.Y / Math.Max(1, BackgroundSpectrum.ActualHeight));
    }

    /// <summary>«Agregar marco» opens the frame panel above the button.</summary>
    private void OnFrameClick(object sender, RoutedEventArgs e) => FramePopup.IsOpen = !FramePopup.IsOpen;

    /// <summary>Leaving the text box applies its words (as Enter does).</summary>
    private void OnTextContentLostFocus(object sender, KeyboardFocusChangedEventArgs e) => Vm?.ApplyTextContentCommand.Execute(null);

    /// <summary>A frame was chosen: the panel closes (the command puts the frame).</summary>
    private void OnFrameChosen(object sender, RoutedEventArgs e) => FramePopup.IsOpen = false;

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

    /// <summary>The wheel scales the image around the pointer; with Ctrl it zooms the view instead.</summary>
    private void OnStageWheel(object sender, MouseWheelEventArgs e)
    {
        if ((Keyboard.Modifiers & ModifierKeys.Control) != 0)
        {
            SetZoom(_zoom + (e.Delta > 0 ? 1 : -1));
        }
        else
        {
            Vm?.ZoomAt(e.GetPosition(Board), e.Delta > 0 ? 1.1 : 1 / 1.1);
        }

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
