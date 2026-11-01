using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ModLoader.App.Infrastructure;
using ModLoader.App.ViewModels;
using ModLoader.Core;
using ModLoader.Logging;
using ModLoader.Modpacks;
using ModLoader.Services;

namespace ModLoader.App;

[System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1001", Justification = "WPF owns the Application lifetime; resources are released in OnExit.")]
public partial class App : Application
{
    private Mutex? _single;
    private ModLoaderContext? _context;

    protected override async void OnStartup(StartupEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnStartup(e);
        var args = e.Args;

        if (Arg(args, "--render-icon") is { } icoPath)
        {
            IconRenderer.WriteIco((ImageSource)Resources["LogoImage"], icoPath);
            Shutdown(0);
            return;
        }

        _context = ModLoaderContext.Create();
        DispatcherUnhandledException += OnUnhandled;

        if (Arg(args, "--activate-profile") is { } profileName)
        {
            Shutdown(await ActivateHeadlessAsync(profileName, args.Contains("--launch")));
            return;
        }

        _single = new Mutex(true, @"Local\ModLoader.SingleInstance", out var isNew);
        if (!isNew && Arg(args, "--screenshots") is null)
        {
            MessageBox.Show("EITOX ya está abierto.", "EITOX", MessageBoxButton.OK, MessageBoxImage.None);
            Shutdown(0);
            return;
        }

        var dialogs = new DialogService();
        var main = new MainViewModel(new AppState(_context, dialogs));
        var window = new MainWindow { DataContext = main };
        MainWindow = window;

        if (Arg(args, "--screenshots") is { } shotDir)
        {
            await ScreenshotMode.RunAsync(window, main, shotDir);
            Shutdown(0);
            return;
        }

        window.Show();
        OfferInterruptedRecovery(dialogs);
        await main.InitializeAsync();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _context?.Dispose();
        _single?.Dispose();
        base.OnExit(e);
    }

    private void OfferInterruptedRecovery(DialogService dialogs)
    {
        foreach (var tx in _context!.Journal.FindInterrupted())
        {
            if (dialogs.Confirm("Operación interrumpida",
                    $"La operación «{tx.Name}» ({tx.StartedAt:g}) no terminó, probablemente por un cierre inesperado.\n\n¿Revertirla para dejar los archivos como estaban antes?", danger: true))
            {
                _context.Journal.Rollback(tx);
            }
        }
    }

    /// <summary>Desktop shortcut entry point: activate a profile without opening the main window, then optionally start the game.</summary>
    private async Task<int> ActivateHeadlessAsync(string profileName, bool launch)
    {
        try
        {
            var gs = _context!.RequireGame();
            var profile = _context.Profiles.Find(profileName)
                ?? throw new ModLoaderException(ErrorCode.NotFound, $"No existe el perfil «{profileName}».");
            var mods = await _context.LoadLibraryAsync();
            var plan = ProfileActivator.Plan(profile, mods);
            if (!plan.CanApply)
            {
                throw new ModLoaderException(ErrorCode.NotFound, $"El perfil «{profileName}» está incompleto: faltan {plan.Resolved.Missing.Count} mod(s). Ábrelo en ModLoader para revisarlo.");
            }

            await Task.Run(() => gs.Activator.Activate(plan));
            if (launch)
            {
                Process.Start(new ProcessStartInfo("steam://rungameid/550") { UseShellExecute = true })?.Dispose();
            }

            return 0;
        }
        catch (ModLoaderException ex)
        {
            _context!.Log.Error("headless", ex.Message, ex);
            MessageBox.Show(ex.Message, "ModLoader", MessageBoxButton.OK, MessageBoxImage.Warning);
            return 2;
        }
    }

    private void OnUnhandled(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        _context?.Log.Error("crash", "Excepción no controlada en la interfaz", e.Exception);
        MessageBox.Show($"Se produjo un error inesperado y se ha registrado en la carpeta de registros.\n\n{e.Exception.Message}", "ModLoader", MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;
    }

    private static string? Arg(string[] args, string name)
    {
        var i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }
}

/// <summary>Renders the vector logo into a multi-size .ico (PNG-compressed entries) for the executable and installer.</summary>
public static class IconRenderer
{
    public static void WriteIco(ImageSource logo, string path)
    {
        ArgumentNullException.ThrowIfNull(logo);
        int[] sizes = [16, 24, 32, 48, 64, 128, 256];
        var pngs = sizes.Select(s => RenderPng(logo, s)).ToList();
        using var fs = File.Create(path);
        using var w = new BinaryWriter(fs);
        w.Write((ushort)0);
        w.Write((ushort)1);
        w.Write((ushort)sizes.Length);
        var offset = 6 + (16 * sizes.Length);
        for (var i = 0; i < sizes.Length; i++)
        {
            w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
            w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
            w.Write((byte)0);
            w.Write((byte)0);
            w.Write((ushort)1);
            w.Write((ushort)32);
            w.Write(pngs[i].Length);
            w.Write(offset);
            offset += pngs[i].Length;
        }

        foreach (var png in pngs)
        {
            w.Write(png);
        }
    }

    public static byte[] RenderPng(ImageSource image, int size)
    {
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawImage(image, new Rect(0, 0, size, size));
        }

        var bmp = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(visual);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using var ms = new MemoryStream();
        enc.Save(ms);
        return ms.ToArray();
    }
}

/// <summary>Visual verification: renders every page of the real window to PNG files, then exits.</summary>
public static class ScreenshotMode
{
    public static async Task RunAsync(Window window, MainViewModel main, string dir)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(main);
        Directory.CreateDirectory(dir);
        window.WindowStartupLocation = WindowStartupLocation.Manual;
        window.Left = -20000;
        window.ShowActivated = false;
        window.Show();
        await main.InitializeAsync();
        foreach (var page in main.Pages)
        {
            main.Current = page; // OnCurrentChanged already calls OnShownAsync
            await CaptureAsync(window, Path.Combine(dir, $"{main.Pages.IndexOf(page) + 1}-{page.GetType().Name.Replace("ViewModel", string.Empty, StringComparison.Ordinal)}.png"));
        }

        // The library under each compatibility filter, so every status and its explanation can be reviewed.
        main.Current = main.Library;
        foreach (var filter in new[] { CompatFilter.Incompatible, CompatFilter.CampaignOnly, CompatFilter.Warnings, CompatFilter.Conflicts })
        {
            main.Library.ShowCompatCommand.Execute(filter);
            await CaptureAsync(window, Path.Combine(dir, $"library-{filter}.png"));
        }

        main.Library.ShowCompatCommand.Execute(CompatFilter.All);

        // The conflicts window for the current package (planning only: nothing is written).
        if (main.State.Context.GameServices is { } gs && main.State.Mods.Any(m => m.Mounted))
        {
            var plan = await Task.Run(() => gs.Engine.PlanVersus([], [], main.State.Mods));
            var conflicts = new Views.ConflictsWindow(new ConflictResolutionViewModel(plan))
            {
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -20000,
                ShowActivated = false,
            };
            conflicts.Show();
            await CaptureAsync(conflicts, Path.Combine(dir, "conflicts-window.png"));
            conflicts.Close();
        }

        main.State.Context.Log.Info("screenshots", $"Capturas guardadas en {dir}");
        window.Close();
    }

    private static async Task CaptureAsync(Window window, string file)
    {
        await Task.Delay(700);
        await window.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
        var root = (FrameworkElement)window.Content;
        var bounds = new Rect(0, 0, root.ActualWidth, root.ActualHeight);
        var composed = new DrawingVisual();
        using (var dc = composed.RenderOpen())
        {
            // The window background is not part of its content tree; paint it so the capture matches the screen.
            dc.DrawRectangle(window.Background, null, bounds);
            dc.DrawRectangle(new VisualBrush(root), null, bounds);
        }

        var bmp = new RenderTargetBitmap((int)bounds.Width, (int)bounds.Height, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(composed);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        await using var fs = File.Create(file);
        enc.Save(fs);
    }
}
