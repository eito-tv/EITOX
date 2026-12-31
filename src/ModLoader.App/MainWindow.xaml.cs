using System.Windows;
using System.Windows.Controls;
using ModLoader.App.ViewModels;
using ModLoader.Core;
using ModLoader.Logging;
using ModLoader.Services;
using ModLoader.Services.Sounds;

namespace ModLoader.App;

public partial class MainWindow : Window
{
    /// <summary>Below this width the navigation rail shows icons only and the library folds its filters.</summary>
    private const double CompactWidth = 1300;

    /// <summary>The menu with its names (244) and the page as wide as the smallest window leaves it (1024 minus the folded menu).</summary>
    private const double RailWidth = 244 + 1024 - 72;

    /// <summary>Lower than this the sections of the menu go closer together, so that all of them are seen.</summary>
    private const double RailHeight = 800;
    private const double RailShortHeight = 745;

    public MainWindow()
    {
        InitializeComponent();
        SizeChanged += (_, _) => UpdateCompact();
        DataContextChanged += (_, _) => WatchDoor();
        StateChanged += (_, _) => UpdateClock();
        Activated += (_, _) => _ = (DataContext as MainViewModel)?.State.LookForModsAsync();
        Infrastructure.UiPrefs.Current.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(Infrastructure.UiPrefs.Scale))
            {
                UpdateCompact();
            }
        };
    }

    /// <summary>The door opens when the first scan ends, and is thrown away once inside: it only happens at startup.</summary>
    private void WatchDoor()
    {
        if (DataContext is not MainViewModel vm)
        {
            return;
        }

        vm.State.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(AppState.GameRunning))
            {
                UpdateClock();
            }
        };
        vm.State.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(AppState.Reading) && vm.State.Reading is { Total: > 0 } reading)
            {
                ShowReading(reading);
            }
        };
        var inside = new TaskCompletionSource();
        // Behind the closed door the page waits hidden: nothing moves there, and it is laid out before anybody sees it.
        PageHost.Visibility = Visibility.Hidden;
        Door.Unlocked += (_, _) => PageHost.Visibility = Visibility.Visible;
        Door.Opening += (_, _) => HideDoorText(true);
        Door.Entered += (_, _) =>
        {
            PageHost.Visibility = Visibility.Visible;
            ((System.Windows.Controls.Panel)Entrance.Parent)?.Children.Remove(Entrance);
            Infrastructure.MusicPlayer.Current.Enter();
            inside.TrySetResult();
        };
        vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MainViewModel.IsLoading) && !vm.IsLoading)
            {
                DoorStatus.Text = vm.State.GameFound ? Lang.T("¡Todo listo!") : Lang.T("Bienvenido");
                DoorBar.IsIndeterminate = false;
                DoorBar.Value = DoorBar.Maximum;
                vm.Entrance = FrozenDoor is null ? inside.Task : Task.CompletedTask;
                if (FrozenDoor is null && vm.State.Context.Settings.ShouldAskMotion(SystemParameters.ClientAreaAnimation))
                {
                    AskMotion(true);
                }
                else
                {
                    Door.Open(wait: FrozenDoor is not null);
                }
            }
        };
        PreviewKeyDown += (_, e) => e.Handled = Entrance.Parent is not null && Door.Skip();
        vm.State.Sound += sound =>
        {
            if (sound == UiSound.PackageReady)
            {
                Casings.Fire();
            }
        };
    }

    internal void ShowReading(Library.ScanProgress reading)
    {
        DoorStatus.Text = Lang.F($"Revisando tus mods… {reading.Done} de {reading.Total}");
        DoorBar.IsIndeterminate = false;
        DoorBar.Maximum = reading.Total;
        DoorBar.Value = reading.Done;
    }

    internal void HideDoorText(bool hide)
    {
        DoorText.Visibility = hide ? Visibility.Collapsed : Visibility.Visible;
        PageHost.Visibility = hide ? Visibility.Visible : PageHost.Visibility;
    }

    /// <summary>The question written on the closed door, in place of the progress. The door does not open until it has an answer.</summary>
    internal void AskMotion(bool ask)
    {
        MotionQuestion.Visibility = ask ? Visibility.Visible : Visibility.Collapsed;
        DoorStatus.Visibility = DoorBar.Visibility = ask ? Visibility.Collapsed : Visibility.Visible;
        DoorText.IsHitTestVisible = ask;
        if (ask)
        {
            MotionYes.Focus();
        }
    }

    private void MotionYes_Click(object sender, RoutedEventArgs e) => AnswerMotion(true);

    private void MotionNo_Click(object sender, RoutedEventArgs e) => AnswerMotion(false);

    private void AnswerMotion(bool animate)
    {
        AskMotion(false);
        ((MainViewModel)DataContext).Settings.AnswerMotion(animate);
        Door.Open();
    }

    /// <summary>The door, for the screenshot mode: it waits, still, until someone calls <see cref="Views.DoorScreen.Skip"/>.</summary>
    internal Views.DoorScreen? FrozenDoor => RememberPlacement ? null : Door;

    private void UpdateClock()
    {
        Infrastructure.PixelClock.Paused = WindowState == WindowState.Minimized || DataContext is MainViewModel { State.GameRunning: true };
        if (Infrastructure.PixelClock.Paused && Entrance.Parent is not null)
        {
            // A door halfway open would stay like that: nobody is looking, so straight inside.
            Door.Skip();
        }
    }

    /// <summary>Compact is measured in the interface's own pixels: at 150 % the same window holds less.</summary>
    private void UpdateCompact()
    {
        if (DataContext is MainViewModel vm)
        {
            var width = ActualWidth / Infrastructure.UiPrefs.Current.Scale;
            vm.State.IsCompact = width < CompactWidth;
            vm.State.IsRailTight = width < RailWidth;
            vm.State.IsRailLow = ActualHeight / Infrastructure.UiPrefs.Current.Scale < RailHeight;
            vm.State.IsRailShort = ActualHeight / Infrastructure.UiPrefs.Current.Scale < RailShortHeight;
        }
    }

    /// <summary>The new page comes in softly, unless Ajustes › Pantalla asks for fewer animations.</summary>
    private void PageHost_TargetUpdated(object? sender, System.Windows.Data.DataTransferEventArgs e)
    {
        if (PageHost.ActualWidth > 0)
        {
            Infrastructure.Motion.Enter(PageHost);
        }
    }

    /// <summary>Off for the screenshot mode, whose window sits off screen on purpose.</summary>
    public bool RememberPlacement { get; set; } = true;

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        Infrastructure.TitleBar.ApplyDark(this, (System.Windows.Media.Color)FindResource("BgColor"));
        if (RememberPlacement && DataContext is MainViewModel vm)
        {
            ApplyPlacement(vm.State.Context.Settings.Window);
            WindowState = vm.State.Context.Settings.OpenInWindow ? WindowState.Normal : WindowState.Maximized;
        }
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        base.OnClosing(e);
        Infrastructure.MusicPlayer.Current.Stop();
        if (RememberPlacement && DataContext is MainViewModel vm)
        {
            SavePlacement(vm.State.Context);
        }
    }

    /// <summary>
    /// The size out of the full screen. Fits the window to the work area the first time (a 1080p screen at 150 % is only
    /// 1280×~672 logical pixels), and brings back the saved size and position when that place is still on some screen.
    /// </summary>
    private void ApplyPlacement(WindowPlacement? saved)
    {
        var work = SystemParameters.WorkArea;
        var width = Math.Max(MinWidth, Math.Min(Width, work.Width - 24));
        var height = Math.Max(MinHeight, Math.Min(Height, work.Height - 24));
        if (saved is not null && saved.Width >= MinWidth && saved.Height >= MinHeight && IsOnScreen(saved))
        {
            Left = saved.Left;
            Top = saved.Top;
            Width = Math.Min(saved.Width, SystemParameters.VirtualScreenWidth);
            Height = Math.Min(saved.Height, SystemParameters.VirtualScreenHeight);
            return;
        }

        Width = width;
        Height = height;
        Left = work.Left + ((work.Width - width) / 2);
        Top = work.Top + ((work.Height - height) / 2);
    }

    private static bool IsOnScreen(WindowPlacement p)
    {
        // At least a 200×100 piece of the window inside the virtual screen, so it can always be grabbed.
        var screen = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
        var window = new Rect(p.Left, p.Top, p.Width, p.Height);
        window.Intersect(screen);
        return !window.IsEmpty && window.Width >= 200 && window.Height >= 100;
    }

    private void SavePlacement(ModLoaderContext context)
    {
        var bounds = WindowState == WindowState.Normal ? new Rect(Left, Top, Width, Height) : RestoreBounds;
        if (bounds.IsEmpty || bounds.Width < MinWidth || bounds.Height < MinHeight)
        {
            return;
        }

        context.Settings.Window = new WindowPlacement(bounds.Left, bounds.Top, bounds.Width, bounds.Height);
        try
        {
            context.SettingsStore.Save(context.Settings);
        }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException or ModLoader.Core.ModLoaderException)
        {
            context.Log.Warn("ajustes", $"No se pudo guardar la posición de la ventana: {ex.Message}");
        }
    }

    /// <summary>Keeps the nav rail's checked item in sync with the current page.</summary>
    private void NavItem_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is RadioButton { DataContext: PageViewModel page } button && DataContext is MainViewModel vm)
        {
            button.IsChecked = ReferenceEquals(vm.Current, page);

            // Selecting the item without a click (keyboard, screen reader, UI Automation) must also navigate.
            button.Checked += (_, _) =>
            {
                if (!ReferenceEquals(vm.Current, page))
                {
                    vm.Current = page;
                }
            };
            vm.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName == nameof(MainViewModel.Current))
                {
                    button.IsChecked = ReferenceEquals(vm.Current, page);
                }
            };
        }
    }
}
