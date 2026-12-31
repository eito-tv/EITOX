using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using ModLoader.App.ViewModels;
using ModLoader.Core;

namespace ModLoader.App.Views;

/// <summary>
/// «Menú del juego». The code-behind only turns pointer gestures and dropped files into calls on the view model: a click on a
/// picture opens its editor, dragging a video moves its frame, the wheel zooms, the two handles of the time line choose the part of a video, «Reproducir el
/// tramo» plays that part in a loop, and a dropped picture, video or .bik is opened.
/// </summary>
public partial class BackgroundsPage : UserControl
{
    private readonly DispatcherTimer _loop = new() { Interval = TimeSpan.FromMilliseconds(100) };
    private Point? _dragFrom;
    private BackgroundsViewModel? _watchedPage;
    private BackgroundSlotViewModel? _watchedSlot;

    public BackgroundsPage()
    {
        InitializeComponent();
        _loop.Tick += OnLoopTick;
        DataContextChanged += (_, _) => Watch(DataContext as BackgroundsViewModel);
        Unloaded += (_, _) => StopPlayback();
    }

    private BackgroundsViewModel? Vm => DataContext as BackgroundsViewModel;

    private void Watch(BackgroundsViewModel? page)
    {
        if (_watchedPage is not null)
        {
            _watchedPage.PropertyChanged -= OnPageChanged;
        }

        _watchedPage = page;
        if (page is not null)
        {
            page.PropertyChanged += OnPageChanged;
        }

        WatchSlot(page?.Slot);
    }

    private void OnPageChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(BackgroundsViewModel.Slot))
        {
            StopPlayback();
            WatchSlot(Vm?.Slot);
        }
    }

    private void WatchSlot(BackgroundSlotViewModel? slot)
    {
        if (_watchedSlot is not null)
        {
            _watchedSlot.PropertyChanged -= OnSlotChanged;
        }

        _watchedSlot = slot;
        if (slot is not null)
        {
            slot.PropertyChanged += OnSlotChanged;
        }

        PlaceTrim();
    }

    private void OnSlotChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(BackgroundSlotViewModel.TrimStart) or nameof(BackgroundSlotViewModel.TrimEnd) or nameof(BackgroundSlotViewModel.IsVideo))
        {
            PlaceTrim();
        }

        if (e.PropertyName == nameof(BackgroundSlotViewModel.SourcePath))
        {
            StopPlayback();
        }
    }

    // ---- Time line ----

    private void OnTimelineSizeChanged(object sender, SizeChangedEventArgs e) => PlaceTrim();

    /// <summary>Puts the handles, the outline and the dimmed parts where the chosen part is.</summary>
    private void PlaceTrim()
    {
        if (_watchedSlot is not { IsVideo: true, VideoSeconds: > 0 } slot || Timeline.ActualWidth <= 0)
        {
            return;
        }

        var width = Timeline.ActualWidth;
        var x0 = slot.TrimStart / slot.VideoSeconds * width;
        var x1 = slot.TrimEnd / slot.VideoSeconds * width;
        Canvas.SetLeft(DimBefore, 0);
        DimBefore.Width = Math.Max(0, x0);
        Canvas.SetLeft(DimAfter, x1);
        DimAfter.Width = Math.Max(0, width - x1);
        Canvas.SetLeft(Range, x0);
        Range.Width = Math.Max(0, x1 - x0);
        Canvas.SetLeft(StartHandle, Math.Max(0, x0 - StartHandle.Width));
        Canvas.SetLeft(EndHandle, Math.Min(width - EndHandle.Width, x1));
    }

    private double SecondsPerPixel => _watchedSlot is { VideoSeconds: > 0 } s && Timeline.ActualWidth > 0 ? s.VideoSeconds / Timeline.ActualWidth : 0;

    private void OnStartHandleDrag(object sender, DragDeltaEventArgs e)
    {
        if (_watchedSlot is { } slot)
        {
            slot.SetTrim(slot.TrimStart + (e.HorizontalChange * SecondsPerPixel), slot.TrimEnd, movingStart: true);
            SeekToStart();
        }
    }

    private void OnEndHandleDrag(object sender, DragDeltaEventArgs e)
    {
        if (_watchedSlot is { } slot)
        {
            slot.SetTrim(slot.TrimStart, slot.TrimEnd + (e.HorizontalChange * SecondsPerPixel), movingStart: false);
        }
    }

    // ---- Playing the chosen part in a loop ----

    private void OnPlayClick(object sender, RoutedEventArgs e)
    {
        if (_loop.IsEnabled)
        {
            StopPlayback();
            return;
        }

        if (_watchedSlot is not { IsVideo: true, SourcePath: { } path })
        {
            return;
        }

        Player.Source = new Uri(path);
        Player.Visibility = Visibility.Visible;
        Player.Play();
        _loop.Start();
        SeekToStart();
        PlayText.Text = Lang.T("Detener");
        PlayGlyph.Text = "";
    }

    private void SeekToStart()
    {
        if (_loop.IsEnabled && _watchedSlot is { } slot)
        {
            Player.Position = TimeSpan.FromSeconds(slot.TrimStart);
        }
    }

    private void OnLoopTick(object? sender, EventArgs e)
    {
        if (_watchedSlot is { } slot && Player.Position.TotalSeconds >= slot.TrimEnd)
        {
            Player.Position = TimeSpan.FromSeconds(slot.TrimStart);
        }
    }

    private void StopPlayback()
    {
        _loop.Stop();
        Player.Stop();
        Player.Source = null;
        Player.Visibility = Visibility.Collapsed;
        PlayText.Text = Lang.T("Reproducir el tramo");
        PlayGlyph.Text = "";
    }

    // ---- Files and the preview ----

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

    private void OnIconDragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } files && BackgroundSlotViewModel.IsSupportedImage(files[0]) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    /// <summary>A picture dropped on an icon's card opens its editor.</summary>
    private void OnIconDrop(object sender, DragEventArgs e)
    {
        if (sender is FrameworkElement { Tag: MenuIconItemViewModel item } && Vm is { } vm
            && e.Data.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } files && BackgroundSlotViewModel.IsSupportedImage(files[0]))
        {
            _ = vm.EditIconAsync(item, files[0]);
        }

        e.Handled = true;
    }

    private static bool CanDrop(object sender, DragEventArgs e, out MenuPartViewModel part, out string file)
    {
        (part, file) = (null!, string.Empty);
        if (sender is not FrameworkElement { Tag: MenuPartViewModel target } || e.Data.GetData(DataFormats.FileDrop) is not string[] { Length: > 0 } files
            || !BackgroundsViewModel.Takes(target, files[0]))
        {
            return false;
        }

        (part, file) = (target, files[0]);
        return true;
    }

    private void OnPartDragOver(object sender, DragEventArgs e)
    {
        e.Effects = CanDrop(sender, e, out _, out _) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    /// <summary>A picture, a song or a sound dropped on its place.</summary>
    private void OnPartDrop(object sender, DragEventArgs e)
    {
        if (CanDrop(sender, e, out var part, out var file))
        {
            _ = Vm?.PutAsync(part, file);
        }

        e.Handled = true;
    }

    private void OnStageDown(object sender, MouseButtonEventArgs e)
    {
        if (Vm?.Slot is { IsPicture: true })
        {
            Vm.EditSlotCommand.Execute(null);
            e.Handled = true;
            return;
        }

        if (Vm?.Slot.IsVideo != true)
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
        if (Vm?.Slot.IsVideo == true)
        {
            Vm.Slot.ZoomBy(e.Delta > 0 ? 1.1 : 1 / 1.1);
            e.Handled = true;
        }
    }
}
