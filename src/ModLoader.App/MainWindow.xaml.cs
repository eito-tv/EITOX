using System.Windows;
using System.Windows.Controls;
using ModLoader.App.ViewModels;
using ModLoader.Logging;
using ModLoader.Services;

namespace ModLoader.App;

public partial class MainWindow : Window
{
    /// <summary>Below this width the navigation rail shows icons only and the library folds its filters.</summary>
    private const double CompactWidth = 1300;

    public MainWindow()
    {
        InitializeComponent();
        SizeChanged += (_, _) => UpdateCompact();
        Infrastructure.UiPrefs.Current.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(Infrastructure.UiPrefs.Scale))
            {
                UpdateCompact();
            }
        };
    }

    /// <summary>Compact is measured in the interface's own pixels: at 150 % the same window holds less.</summary>
    private void UpdateCompact()
    {
        if (DataContext is MainViewModel vm)
        {
            vm.State.IsCompact = ActualWidth / Infrastructure.UiPrefs.Current.Scale < CompactWidth;
        }
    }

    /// <summary>The new page fades and slides in, unless Configuración › Accesibilidad asks for fewer animations.</summary>
    private void PageHost_TargetUpdated(object? sender, System.Windows.Data.DataTransferEventArgs e)
    {
        if (Infrastructure.UiPrefs.Current.Animate)
        {
            ((System.Windows.Media.Animation.Storyboard)PageHost.Resources["PageIn"]).Begin(PageHost);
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
        }
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        base.OnClosing(e);
        if (RememberPlacement && DataContext is MainViewModel vm)
        {
            SavePlacement(vm.State.Context);
        }
    }

    /// <summary>
    /// Fits the window to the work area the first time (a 1080p screen at 150 % is only 1280×~672 logical pixels), and brings
    /// back the saved size and position when that place is still on some screen.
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
            if (saved.Maximized)
            {
                WindowState = WindowState.Maximized;
            }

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

        context.Settings.Window = new WindowPlacement(bounds.Left, bounds.Top, bounds.Width, bounds.Height, WindowState == WindowState.Maximized);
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
