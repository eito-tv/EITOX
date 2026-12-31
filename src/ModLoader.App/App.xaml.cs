using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ModLoader.App.Infrastructure;
using ModLoader.App.ViewModels;
using ModLoader.Core;
using ModLoader.Library;
using ModLoader.Logging;
using ModLoader.Modpacks;
using ModLoader.Services;

namespace ModLoader.App;

[System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1001", Justification = "WPF owns the Application lifetime; resources are released in OnExit.")]
public partial class App : Application
{
    private Mutex? _single;
    private ModLoaderContext? _context;
    private bool _opensAgain;

    /// <summary>Closes EITOX and opens it again, once this one has let go of everything (<see cref="OnExit"/>).</summary>
    public void Restart()
    {
        _opensAgain = true;
        MainWindow?.Close();
    }

    protected override async void OnStartup(StartupEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnStartup(e);
        var args = e.Args;

        // Error handlers first: from here on anything that fails is logged and explained, never a silent close (A2, A3).
        DispatcherUnhandledException += OnUnhandled;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandled;
        TaskScheduler.UnobservedTaskException += OnUnobservedTask;

        // Before any text: what comes until there are settings speaks the language of the installer.
        LanguageChoice.Use(LanguageChoice.FromSetup(AppContext.BaseDirectory));

        // What is outside a section: menu, dialogs and other windows. Before any of them: «ya está abierto» comes without a main window.
        Resources.MergedDictionaries.Add(SectionLook.Plain.Brushes);

        // Only alone: a crafted package name must not be able to smuggle it into a shortcut's arguments (H-3).
        if (args is ["--render-icon", var icoPath])
        {
            IconRenderer.WriteIco((ImageSource)Resources["LogoImage"], icoPath);
            Shutdown(0);
            return;
        }

        try
        {
            _context = ModLoaderContext.Create();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ModLoaderException or System.Text.Json.JsonException)
        {
            // The data folder could not be prepared (permissions, a locked file, a disk problem): say so and stop.
            WriteFallbackLog("No se pudo preparar la carpeta de datos de EITOX.", ex);
            Views.EitoxDialog.Show(null, Views.DialogKind.Error, Lang.T("EITOX no puede empezar"),
                Lang.F($"No se pudo preparar la carpeta de datos de EITOX.\n\n{Lang.Show(ex.Message)}\n\n") +
                Lang.T("Comprueba que la carpeta %LOCALAPPDATA%\\EITOX (o la indicada en EITOX_DATA) exista y se pueda escribir, y vuelve a abrir EITOX."),
                Lang.T("Cerrar"), cancel: null);
            Shutdown(3);
            return;
        }

        UseLanguage(_context);

        // Data folder: where it is and, the first time, the move from %LOCALAPPDATA%\ModLoader (versions up to 0.6.0).
        if (ModLoader.Core.AppDataPaths.LastResolution is { } data)
        {
            if (data.Outcome == ModLoader.Core.DataFolderMigrationOutcome.UsingLegacy)
            {
                _context.Log.Warn("datos", data.Describe());
            }
            else
            {
                _context.Log.Info("datos", data.Describe());
            }
        }

        _context.Log.Info("inicio", $"{AppEdition.DisplayName} ({(AppEdition.IsBeta ? "Beta" : "Full")}) · Windows {Environment.OSVersion.Version}");

        // --activate-package is what new shortcuts use; --activate-profile keeps shortcuts made by older versions working.
        if ((Arg(args, "--activate-package") ?? Arg(args, "--activate-profile")) is { } profileName)
        {
            Shutdown(await ActivateHeadlessAsync(profileName, args.Contains("--launch")));
            return;
        }

        // A test session has its own data and its own copy of the game: it does not get in the way of the EITOX of the player.
        _single = new Mutex(true, ScreenshotMode.IsSandbox(_context.GameServices?.Game) ? AppEdition.MutexName + ".Pruebas" : AppEdition.MutexName, out var isNew);
        if (!isNew && Arg(args, "--screenshots") is null)
        {
            Views.EitoxDialog.Show(null, Views.DialogKind.Info, Lang.T("EITOX ya está abierto"), Lang.T("Busca la ventana de EITOX en la barra de tareas."), Lang.T("Entendido"), cancel: null);
            Shutdown(0);
            return;
        }

        // Ajustes › Pantalla: interface scale and animations, for this window and every one opened later.
        UiPrefs.Current.Apply(_context.Settings);
        UiPrefs.ScaleEveryWindow();
        SmoothWheel.Register();

        var dialogs = new DialogService();
        var main = new MainViewModel(new AppState(_context, dialogs));
        var window = new MainWindow { DataContext = main };
        MainWindow = window;
        window.SourceInitialized += (_, _) => FitPixelTitles(VisualTreeHelper.GetDpi(window).DpiScaleX);
        window.DpiChanged += (_, e) => FitPixelTitles(e.NewDpi.DpiScaleX);

        var shotDir = Arg(args, "--screenshots");
        if (shotDir is not null)
        {
            window.RememberPlacement = false;
            // EITOX_SCREENSHOT_SIZE=1280x672 renders every page at that window size (a 1080p screen at 150 %).
            if (Environment.GetEnvironmentVariable("EITOX_SCREENSHOT_SIZE")?.Split('x') is [var w, var h]
                && double.TryParse(w, out var width) && double.TryParse(h, out var height))
            {
                window.Width = width;
                window.Height = height;
            }

            await ScreenshotMode.RunAsync(window, main, shotDir);
            Shutdown(0);
            return;
        }

        Sfx.Start(main.State);
        window.Show();
        MusicPlayer.Current.Start(main.State); // from the safe room on, before its door opens
        try
        {
            OfferInterruptedRecovery(dialogs);
        }
        finally
        {
            await main.InitializeAsync(); // always, even if recovery failed (H-2)
        }

        // After the first scan, so the app is already visible behind the note.
        ShowBetaWelcome();
        await UpdateOffer.RunAsync(window, main.State);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _context?.Dispose();
        _single?.Dispose();
        base.OnExit(e);
        if (_opensAgain)
        {
            Process.Start(new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false })?.Dispose();
        }
    }

    /// <summary>The language of the player, or the one they have just chosen in the installer.</summary>
    private static void UseLanguage(ModLoaderContext context)
    {
        if (LanguageChoice.TakeFromSetup(context.Settings, AppContext.BaseDirectory))
        {
            try
            {
                context.SettingsStore.Save(context.Settings);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ModLoaderException)
            {
                context.Log.Warn("ajustes", $"No se pudieron guardar tus ajustes: {ex.Message}");
            }
        }

        LanguageChoice.Use(context.Settings.Language);
    }

    /// <summary>Once per version: the way back and where to report, in a calm tone.</summary>
    private void ShowBetaWelcome()
    {
        var settings = _context!.Settings;
        if (!AppEdition.IsBeta || settings.BetaWelcomeVersion == AppEdition.Version)
        {
            return;
        }

        Views.EitoxDialog.Show(MainWindow, Views.DialogKind.Info, Lang.F($"Bienvenido a {AppEdition.DisplayName}"),
            Lang.T("Cambia cómo se ve y suena tu Left 4 Dead 2 con unos clics.\n\n" +
            "Prueba sin miedo: antes de cada cambio se guarda una copia, y en «Reparar» puedes volver atrás.\n\n" +
            "¿Algo falla o tienes una idea? Pulsa la radio de abajo a la izquierda."),
            Lang.T("Empezar"), cancel: null);
        settings.BetaWelcomeVersion = AppEdition.Version;
        try
        {
            _context.SettingsStore.Save(settings);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ModLoaderException)
        {
            _context.Log.Warn("inicio", $"No se pudo guardar el ajuste de bienvenida: {ex.Message}");
        }
    }

    private void OfferInterruptedRecovery(DialogService dialogs)
    {
        var results = new ModLoader.Backup.InterruptedRecoveryService(_context!.Journal, _context.Log).Run(tx => dialogs.Confirm(Lang.T("Un cambio quedó a medias"),
            Lang.F($"El cambio «{Lang.Show(tx.Name)}» ({tx.StartedAt:g}) no terminó.\n\n¿Lo dejamos como estaba antes?"), danger: true));
        foreach (var failed in results.Where(r => r.Outcome == ModLoader.Backup.RecoveryOutcome.Failed))
        {
            dialogs.ShowError(Lang.T("No se pudo volver atrás"), $"«{Lang.Show(failed.Record.Name)}»: {Lang.Show(failed.Error)}");
        }
    }

    /// <summary>Desktop shortcut entry point: activate a mod package without opening the main window, then optionally start the game.</summary>
    private async Task<int> ActivateHeadlessAsync(string profileName, bool launch)
    {
        try
        {
            var gs = _context!.RequireGame();
            var profile = _context.Profiles.Find(profileName)
                ?? throw new ModLoaderException(ErrorCode.NotFound, $"No existe el paquete «{profileName}». Puede que lo hayas renombrado o eliminado.");
            var mods = await _context.LoadLibraryAsync();
            if (ModPackageService.IsVersusPackage(profile))
            {
                // Same engine path as the «Paquetes de mods» page; missing or blocked mods are left out, never forced in.
                var versus = await Task.Run(() => gs.Packages.PlanActivation(profile, mods));
                // Same thresholds as the interface and the CLI (VersusPlan): over 4 GB it is refused, over 2 GB only noted.
                if (versus.TooLarge)
                {
                    throw new ModLoaderException(ErrorCode.Unsupported, $"«{profileName}»: {PackageGuide.CapacityWarning(versus.TotalBytes)} Ábrelo en EITOX para quitarlos.");
                }

                if (versus.IsLarge)
                {
                    _context.Log.Warn("headless", $"«{profileName}»: {PackageGuide.CapacityWarning(versus.TotalBytes)}");
                }

                await Task.Run(() => gs.Packages.Activate(profile, versus));
                return launch ? LaunchAfterActivation(profileName) : 0;
            }

            var plan = ProfileActivator.Plan(profile, mods);
            if (!plan.CanApply)
            {
                throw new ModLoaderException(ErrorCode.NotFound, $"El paquete «{profileName}» está incompleto: faltan {plan.Resolved.Missing.Count} mod(s). Ábrelo en EITOX para revisarlo.");
            }

            await Task.Run(() => gs.Activator.Activate(plan));
            return launch ? LaunchAfterActivation(profileName) : 0;
        }
        catch (Exception ex) when (ex is ModLoaderException or IOException or UnauthorizedAccessException)
        {
            _context!.Log.Error("headless", ex.Message, ex);
            Views.EitoxDialog.Show(null, Views.DialogKind.Warning, Lang.T("No se pudo poner el paquete"), Lang.Show(ex.Message), Lang.T("Entendido"), cancel: null);
            return 2;
        }
    }

    /// <summary>
    /// Starts the game once the package is already active (P-3): a Steam failure here must not be reported as a failed
    /// activation, because the package did change. Exit code 3 tells the two cases apart.
    /// </summary>
    private int LaunchAfterActivation(string profileName)
    {
        try
        {
            ExternalApps.LaunchGame(_context!);
            return 0;
        }
        catch (ModLoaderException ex)
        {
            _context!.Log.Error("headless", ex.Message, ex);
            Views.EitoxDialog.Show(null, Views.DialogKind.Warning, Lang.T("El paquete está puesto, pero el juego no se abrió"),
                Lang.F($"«{profileName}» ya está puesto.\n\n{Lang.Show(ex.Message)}\n\nPuedes abrir Left 4 Dead 2 desde Steam."), Lang.T("Entendido"), cancel: null);
            return 3;
        }
    }

    private void OnUnhandled(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Record("Excepción no controlada en la interfaz", e.Exception);
        e.Handled = true;
        Views.EitoxDialog.Show(MainWindow, Views.DialogKind.Error, Lang.T("Algo ha fallado"),
            Lang.F($"Quedó anotado en el historial.\n\n{Lang.Show(e.Exception.Message)}"), Lang.T("Entendido"), cancel: null);
    }

    /// <summary>A crash on a worker thread: the process is about to end, so the only useful thing is to leave a trace (A3).</summary>
    private void OnDomainUnhandled(object sender, UnhandledExceptionEventArgs e) =>
        Record("Excepción no controlada fuera de la interfaz" + (e.IsTerminating ? " (EITOX se cierra)" : string.Empty), e.ExceptionObject as Exception);

    /// <summary>A faulted task nobody awaited: logged and marked observed, so the finalizer never takes EITOX down.</summary>
    private void OnUnobservedTask(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        Record("Tarea en segundo plano con error no observado", e.Exception);
        e.SetObserved();
    }

    private void Record(string message, Exception? exception)
    {
        if (_context is not null)
        {
            _context.Log.Error("crash", message, exception);
        }
        else
        {
            WriteFallbackLog(message, exception);
        }
    }

    /// <summary>Size at which the %TEMP% fallback log is rotated (P-4): one previous file is kept, so it never passes ~2 MB.</summary>
    private const long FallbackLogMaxBytes = 1024 * 1024;

    /// <summary>Last resort when the context (and its log) does not exist yet: a plain text file in %TEMP%.</summary>
    private static void WriteFallbackLog(string message, Exception? exception)
    {
        try
        {
            var line = $"{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss} {AppEdition.DisplayName}: {message}{Environment.NewLine}{exception}{Environment.NewLine}{Environment.NewLine}";
            CappedTextLog.Append(Path.Combine(Path.GetTempPath(), "EITOX-errores.log"), line, FallbackLogMaxBytes);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Nowhere left to write: the dialog (when there is one) still tells the user.
        }
    }

    private static string? Arg(string[] args, string name)
    {
        var i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }

    // Silkscreen has 8 font pixels per em: a title is crisp only when each one covers whole device pixels (DU19, day 4).
    // The same for the 8×8 icons. PixelArt.Snap picks the whole number of device pixels nearest to the design size.
    internal static void FitPixelTitles(double scale)
    {
        foreach (var (key, size) in new[] { ("TitleSize", 24.0), ("HeadSize", 16.0), ("IconSize", 16.0), ("IconSizeL", 24.0), ("IconSizeS", 12.0), ("LogoSize", 56.0) })
        {
            Current.Resources[key] = PixelArt.Snap(scale, size / 8) * 8;
        }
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
    /// <summary>A test session (scripts/pruebas/preparar.ps1): test data folder in EITOX_DATA/MODLOADER_DATA and the game copy from L4D2_DIR.</summary>
    internal static bool IsSandbox(GameInstallation? game) =>
        (Environment.GetEnvironmentVariable("EITOX_DATA") ?? Environment.GetEnvironmentVariable("MODLOADER_DATA")) is { Length: > 0 }
        && game?.Source == GameSource.Environment;

    public static async Task RunAsync(Window window, MainViewModel main, string dir)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(main);
        Directory.CreateDirectory(dir);
        // EITOX_SCREENSHOT_SCENES=2,9,15: only the living scenes at those seconds, and what each picture costs. EITOX_SCREENSHOT_PAGES=no_mercy, only that one.
        if (Environment.GetEnvironmentVariable("EITOX_SCREENSHOT_SCENES") is { Length: > 0 } seconds)
        {
            await ScenesAsync(dir, [.. seconds.Split(',').Select(x => double.Parse(x, System.Globalization.CultureInfo.InvariantCulture))]);
            window.Close();
            return;
        }

        window.WindowStartupLocation = WindowStartupLocation.Manual;
        window.Left = -20000;
        window.ShowActivated = false;
        Infrastructure.Scenes.SceneView.FrozenAt = 9.2; // the scenes stay still, so two captures can be compared
        // EITOX_SCREENSHOT_MOMENTS=80,300,600: each page also while it arrives, at those milliseconds.
        var moments = (Environment.GetEnvironmentVariable("EITOX_SCREENSHOT_MOMENTS")?.Split(',') ?? []).Select(m => int.Parse(m, System.Globalization.CultureInfo.InvariantCulture)).ToList();
        Motion.Still = moments.Count == 0;
        window.Show();
        await main.InitializeAsync();

        // EITOX_SCREENSHOT_PAGES=Home,Repair captures only those pages («Door»: the safe room of the start).
        var only = Environment.GetEnvironmentVariable("EITOX_SCREENSHOT_PAGES")?.Split(',', StringSplitOptions.RemoveEmptyEntries);
        if (window is MainWindow { FrozenDoor: { } skipped } && only?.Contains("Door") == false)
        {
            skipped.Skip();
        }

        // The startup door, step by step, over the home page.
        else if (window is MainWindow { FrozenDoor: { } door } mainWindow)
        {
            mainWindow.AskMotion(true);
            await CaptureAsync(window, Path.Combine(dir, "door-pregunta.png"));
            mainWindow.AskMotion(false);
            // «Revisando tus mods…» with the bar half way, then the green light, the door swinging and wide open.
            mainWindow.ShowReading(new ScanProgress(210, 348));
            foreach (var (moment, name) in new[] { (-1d, "cerrada"), (0.2, "verde"), (0.65, "abriendo"), (1.4, "abierta") })
            {
                door.Freeze(moment);
                mainWindow.HideDoorText(moment > 0.4);
                await CaptureAsync(window, Path.Combine(dir, $"door-{name}.png"));
            }

            door.Skip();
        }

        // Herramientas, module by module (EITOX_SCREENSHOT_TOOLS = «1», «only» or «apply»). «apply» writes the autoexec: sandbox games only.
        if (Environment.GetEnvironmentVariable("EITOX_SCREENSHOT_TOOLS") is { Length: > 0 } toolsMode)
        {
            var (width, height) = (window.Width, window.Height);
            var apply = toolsMode == "apply";
            if (apply && !IsSandbox(main.State.Context.GameServices?.Game))
            {
                // E-17: never write the autoexec of a game that may be the real one; the read-only captures still run.
                main.State.Context.Log.Warn("screenshots",
                    "EITOX_SCREENSHOT_TOOLS=apply rechazado: hace falta una carpeta de datos de prueba (EITOX_DATA o MODLOADER_DATA) y la copia del juego en L4D2_DIR. No se escribe nada.");
                apply = false;
            }

            await ToolsScreenshotsAsync(window, main, dir, apply);
            if (toolsMode is "only" or "apply")
            {
                window.Close();
                return;
            }

            // The tools pass widens the window; the pages go back to the requested size.
            window.Width = width;
            window.Height = height;
        }

        // Every page, and how long each one takes to be on screen (paginas-tiempo.txt).
        var opening = new List<string>();
        foreach (var page in main.Pages.Where(p => only is null || only.Any(o => p.GetType().Name == o + "ViewModel")))
        {
            var name = $"{main.Pages.IndexOf(page) + 1}-{page.GetType().Name.Replace("ViewModel", string.Empty, StringComparison.Ordinal)}";
            var clock = System.Diagnostics.Stopwatch.StartNew();
            main.Current = page; // OnCurrentChanged already calls OnShownAsync
            await window.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Loaded);
            opening.Add($"{name}: {clock.ElapsedMilliseconds} ms");
            foreach (var moment in moments)
            {
                await Task.Delay(Math.Max(0, moment - (int)clock.ElapsedMilliseconds));
                Save(window, Path.Combine(dir, $"{name}-{moment}.png"));
            }

            await WaitIdleAsync(main);
            await CaptureAsync(window, Path.Combine(dir, $"{name}.png"));
        }

        await File.WriteAllLinesAsync(Path.Combine(dir, "paginas-tiempo.txt"), opening);

        if (only is null || only.Contains("Repair"))
        {
            // Reparar, tab by tab (the page capture above shows «Arreglar»).
            main.Current = main.Repair;
            for (var i = 1; i < main.Repair.Tabs.Count; i++)
            {
                main.Repair.TabIndex = i;
                await WaitIdleAsync(main);
                await CaptureAsync(window, Path.Combine(dir, $"repair-{i}.png"));
            }

            main.Repair.TabIndex = 0;
        }

        if (only?.Contains("SprayCreator") == true && Environment.GetEnvironmentVariable("EITOX_SCREENSHOT_SPRAY") is { Length: > 0 } picture && File.Exists(picture))
        {
            main.Current = main.Sprays;
            await main.Sprays.LoadFileCommand.ExecuteAsync(picture);
            await Task.Delay(2500); // debounced conversion
            await CaptureAsync(window, Path.Combine(dir, "sprays-loaded.png"));
        }

        if (only is null || only.Contains("Flashlight"))
        {
            // Linterna: a drawing and a text with a ring, the game's own and a copy of it (nothing is saved nor put in the game).
            var light = main.Flashlight;
            main.Current = light;
            await WaitIdleAsync(main);
            if (Environment.GetEnvironmentVariable("EITOX_SCREENSHOT_SPRAY") is { Length: > 0 } drawing && File.Exists(drawing))
            {
                await light.Tools.LoadFileCommand.ExecuteAsync(drawing);
            }
            else
            {
                light.Shapes[0].ApplyCommand.Execute(null);
            }

            light.Rings[1].ChooseCommand.Execute(null);
            await CaptureAsync(window, Path.Combine(dir, "linterna-imagen.png"));
            light.Tools.AddTextCommand.Execute(null);
            await CaptureAsync(window, Path.Combine(dir, "linterna-texto.png"));
            light.Tools.UndoCommand.Execute(null);
            light.Tools.UndoCommand.Execute(null);
            light.Tools.UndoCommand.Execute(null);
            if (light.Rows.FirstOrDefault(r => r.IsGame) is { } original)
            {
                await light.OpenCommand.ExecuteAsync(original);
                await CaptureAsync(window, Path.Combine(dir, "linterna-original.png"));
                light.MakeMineCommand.Execute(null);
                light.Touches[0].ApplyCommand.Execute(null);
                await CaptureAsync(window, Path.Combine(dir, "linterna-copia.png"));
            }
        }

        if (only is null || only.Contains("Crosshair"))
        {
            // Mira: a shape, its pieces, a picture and the list (nothing is saved nor put in the game).
            var sight = main.Crosshair;
            main.Current = sight;
            await WaitIdleAsync(main);
            sight.Cards.First(c => c.Shape.Name == "Corazón").ChooseCommand.Execute(null);
            sight.Color.Rgb = 0xFF4D6D;
            await CaptureAsync(window, Path.Combine(dir, "mira-formas.png"));
            sight.Cards.First(c => c.Shape.Name == "Tres líneas").ChooseCommand.Execute(null);
            sight.TabIndex = 1;
            sight.SelectPieceCommand.Execute(sight.Pieces[^1]);
            sight.IsDay = true;
            await CaptureAsync(window, Path.Combine(dir, "mira-piezas.png"));
            if (Environment.GetEnvironmentVariable("EITOX_SCREENSHOT_SPRAY") is { Length: > 0 } own && File.Exists(own))
            {
                sight.TabIndex = 2;
                await sight.LoadFileCommand.ExecuteAsync(own);
                await CaptureAsync(window, Path.Combine(dir, "mira-imagen.png"));
            }

            sight.TabIndex = 3;
            await CaptureAsync(window, Path.Combine(dir, "mira-mias.png"));
        }

        if (only is null || only.Contains("SteamLook"))
        {
            // L4D2 en Steam: the editor of each picture (nothing is saved nor put in Steam).
            var steam = main.SteamLook;
            main.Current = steam;
            await WaitIdleAsync(main);
            if (steam.IsFound)
            {
                steam.NeedsRestart = true; // as after a change, with Steam open
                await CaptureAsync(window, Path.Combine(dir, "steam-reiniciar.png"));
                steam.NeedsRestart = false;
            }

            foreach (var card in steam.Cards.Where(_ => steam.IsFound))
            {
                await steam.ChangeCommand.ExecuteAsync(card);
                await CaptureAsync(window, Path.Combine(dir, $"steam-{card.Kind}-0.png"));
                if (Environment.GetEnvironmentVariable("EITOX_SCREENSHOT_SPRAY") is { Length: > 0 } mine && File.Exists(mine) && steam.IsLogo)
                {
                    await steam.Tools!.LoadFileCommand.ExecuteAsync(mine);
                }
                else if (steam.HasBackdrop)
                {
                    await steam.PutPlaceCommand.ExecuteAsync(steam.Places[(int)card.Kind]);
                }

                steam.Tools!.AddTextCommand.Execute(null);
                await Task.Delay(700); // painted aside
                await CaptureAsync(window, Path.Combine(dir, $"steam-{card.Kind}-1.png"));
                while (steam.Tools.UndoCommand.CanExecute(null))
                {
                    steam.Tools.UndoCommand.Execute(null);
                }

                await steam.LeaveCommand.ExecuteAsync(null);
            }
        }

        if (only is null || only.Contains("Backgrounds"))
        {
            // Menú del juego, section by section (the page capture above shows «Fondo»).
            main.Current = main.Backgrounds;
            foreach (var section in main.Backgrounds.Sections.Skip(1))
            {
                main.Backgrounds.Section = section;
                await WaitIdleAsync(main);
                await CaptureAsync(window, Path.Combine(dir, $"menu-{section.Id}.png"));
            }

            main.Backgrounds.Section = main.Backgrounds.Sections[0];
            if (Environment.GetEnvironmentVariable("EITOX_SCREENSHOT_SPRAY") is { Length: > 0 } wallpaper && File.Exists(wallpaper))
            {
                // The editor: a background with a picture and a text, the opening picture and an icon (nothing goes to the game).
                var art = main.Backgrounds.Art;
                await main.Backgrounds.LoadPictureCommand.ExecuteAsync(wallpaper);
                art.Tools!.AddTextCommand.Execute(null);
                await Task.Delay(700); // painted aside
                await CaptureAsync(window, Path.Combine(dir, "menu-editor-fondo.png"));
                art.Close();
                main.Backgrounds.Section = main.Backgrounds.Sections[1];
                await main.Backgrounds.ChoosePartCommand.ExecuteAsync(main.Backgrounds.Opening);
                await CaptureAsync(window, Path.Combine(dir, "menu-editor-abrir-0.png"));
                await art.PutPlaceCommand.ExecuteAsync(art.Places[0]);
                await Task.Delay(700);
                await CaptureAsync(window, Path.Combine(dir, "menu-editor-abrir-1.png"));
                art.Close();
                main.Backgrounds.Section = main.Backgrounds.Sections[2];
                if (main.Backgrounds.Icons.FirstOrDefault(i => i.HasOriginal) is { } icon)
                {
                    await main.Backgrounds.EditIconAsync(icon, wallpaper);
                    await Task.Delay(700);
                    await CaptureAsync(window, Path.Combine(dir, "menu-editor-icono.png"));
                    art.Close();
                }

                main.Backgrounds.Section = main.Backgrounds.Sections[0];
            }
        }

        if (only is null || only.Contains("Settings"))
        {
            // Ajustes, one category at a time (the page capture above shows «General»).
            main.Current = main.Settings;
            for (var i = 1; i < main.Settings.Categories.Count; i++)
            {
                main.Settings.CategoryIndex = i;
                await WaitIdleAsync(main);
                await CaptureAsync(window, Path.Combine(dir, $"settings-{main.Settings.Categories[i].Name}.png"));
            }

            main.Settings.CategoryIndex = 0;
        }

        if (only?.Contains("Library") == true)
        {
            // The card of a mod: in the game, one to put, one that only serves in campaign and one that cannot be used.
            main.Current = main.Library;
            var open = new Func<ModItemViewModel, bool>[] { i => i.InPackage, i => i.CanPut, i => i.Status == CompatStatus.CampaignOnly, i => i.Status == CompatStatus.Incompatible, i => !i.IsValid };
            for (var n = 0; n < open.Length; n++)
            {
                if (main.Library.Items.FirstOrDefault(open[n]) is { } item)
                {
                    main.Library.Selected = item;
                    await Task.Delay(400);
                    await CaptureAsync(window, Path.Combine(dir, $"library-card-{n}.png"));
                }
            }

            main.Library.Selected = null;
        }

        if (only is not null)
        {
            window.Close();
            return;
        }

        // Spray creator with a sample image (EITOX_SCREENSHOT_SPRAY = path of a PNG/GIF): loaded, then without background. Nothing is installed.
        if (Environment.GetEnvironmentVariable("EITOX_SCREENSHOT_SPRAY") is { Length: > 0 } sprayImage && File.Exists(sprayImage))
        {
            main.Current = main.Sprays;
            await main.Sprays.LoadFileCommand.ExecuteAsync(sprayImage);
            await Task.Delay(2500); // debounced conversion
            await CaptureAsync(window, Path.Combine(dir, "sprays-loaded.png"));
            await main.Sprays.RemoveBackgroundCommand.ExecuteAsync(null);
            await Task.Delay(2500);
            await CaptureAsync(window, Path.Combine(dir, "sprays-no-background.png"));

            // «Fondo»: pink, black, then transparent again (only composed: the cut-out stays as it was).
            foreach (var (bg, name) in new[] { ("#F53CA0", "pink"), ("#000000", "black"), ("", "transparent") })
            {
                main.Sprays.SetBackgroundCommand.Execute(bg);
                await Task.Delay(2500);
                await CaptureAsync(window, Path.Combine(dir, $"sprays-background-{name}.png"));
            }

            if (Environment.GetEnvironmentVariable("EITOX_SCREENSHOT_SPRAY_ONLY") == "1")
            {
                window.Close();
                return;
            }
        }

        // The library under each compatibility filter, so every status and its explanation can be reviewed.
        main.Current = main.Library;
        foreach (var filter in new[] { CompatFilter.Incompatible, CompatFilter.CampaignOnly, CompatFilter.Warnings, CompatFilter.Conflicts, CompatFilter.LocalCapable })
        {
            main.Library.ShowCompatCommand.Execute(filter);
            await CaptureAsync(window, Path.Combine(dir, $"library-{filter}.png"));
        }

        main.Library.ShowCompatCommand.Execute(CompatFilter.All);

        // Ticked rows (violet) and a ticked row with a warning (amber); only the selection changes, nothing is written.
        var ticked = main.Library.Items.Where(i => i.CanSelect && !i.IsSelected && !i.NeedsAttention).Take(2)
            .Concat(main.Library.Items.Where(i => i.CanSelect && !i.IsSelected && i.NeedsAttention).Take(1)).ToList();
        foreach (var item in ticked)
        {
            item.IsSelected = true;
        }

        await CaptureAsync(window, Path.Combine(dir, "library-selected.png"));
        // The detail drawer, for the first mod with a warning (more to show) or else the first one.
        main.Library.Selected = main.Library.Items.FirstOrDefault(i => i.NeedsAttention) ?? main.Library.Items.FirstOrDefault();
        await CaptureAsync(window, Path.Combine(dir, "library-detail.png"));
        main.Library.Selected = null;
        main.Library.IsGridView = true;
        await CaptureAsync(window, Path.Combine(dir, "library-grid.png"));
        main.Library.IsGridView = false;
        if (ticked.Count > 0)
        {
            // Only with something of ours to untick: with just the package ticked it would ask about «Quitar todos».
            await main.Library.ClearSelectionCommand.ExecuteAsync(null);
        }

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

        // «Quitar todos» summary: the current package when there is one, otherwise sample lines (shown only; nothing is written).
        var mountedIds = main.State.Mods.Where(m => m.Mounted).Select(m => m.Id).ToList();
        var vanillaSummary = main.State.Context.GameServices is { } game && mountedIds.Count > 0
            ? PackageGuide.Summarize(await Task.Run(() => game.Engine.PlanVersus([], [], main.State.Mods, cleanInstall: true)), mountedIds)
            : new PackageSummary(0, 0, [], [new(Tone.Info, "Mod de ejemplo", "Sale del paquete y vuelve a cargarse por separado, como antes.")], [], [], [], [], null);
        var vanilla = new Views.PackageSummaryWindow(vanillaSummary, vanilla: true)
        {
            WindowStartupLocation = WindowStartupLocation.Manual,
            Left = -20000,
            ShowActivated = false,
        };
        vanilla.Show();
        await CaptureAsync(vanilla, Path.Combine(dir, "package-vanilla.png"));
        vanilla.Close();

        // What «Desmarcar todos» offers when only the package is left ticked (shown only).
        var offer = new Views.EitoxDialog(Views.DialogKind.Question, LibraryViewModel.VanillaOfferTitle,
            LibraryViewModel.VanillaOfferText(Math.Max(1, mountedIds.Count)), Lang.T("Quitar todos"))
        {
            WindowStartupLocation = WindowStartupLocation.Manual,
            Left = -20000,
            ShowActivated = false,
        };
        offer.Show();
        await CaptureAsync(offer, Path.Combine(dir, "library-vanilla-offer.png"));
        offer.Close();

        // An EITOX notice and the package editor (shown only; nothing is saved).
        var notice = new Views.EitoxDialog(Views.DialogKind.Question, "Ponerlo suelto",
            "«Scenic Loading Screens» solo cambia pantallas de carga.\n\nEl juego lo usará sin paquete, también en el menú. Tu suscripción de Steam no cambia.", "Ponerlo suelto")
        {
            WindowStartupLocation = WindowStartupLocation.Manual,
            Left = -20000,
            ShowActivated = false,
        };
        notice.Show();
        await CaptureAsync(notice, Path.Combine(dir, "notice.png"));
        notice.Close();

        // A toast: its look, and the moment Narrator should announce it.
        main.State.Notify("Paquete creado: 12 mods en Versus.", ToastKind.Success);
        await CaptureAsync(window, Path.Combine(dir, "toast.png"));
        main.State.Toasts.Clear();

        var mods = main.State.Mods;
        var saved = main.State.Context.Profiles.List();
        var sample = (saved.Count > 0 ? saved[0] : null)
            ?? new Profile { Name = "Ejemplo", Mode = LoadMode.SearchPath, Mods = [.. mods.Where(m => m.VersusCompatible).Take(6).Select(m => ModRef.From(m))] };
        var editor = new Views.PackageEditorWindow(new PackageEditorViewModel(sample, mods, main.State.Context.Profiles.CoverPath(sample)))
        {
            WindowStartupLocation = WindowStartupLocation.Manual,
            Left = -20000,
            ShowActivated = false,
        };
        editor.Show();
        await CaptureAsync(editor, Path.Combine(dir, "package-editor.png"));
        editor.Close();

        main.State.Context.Log.Info("screenshots", $"Capturas guardadas en {dir}");
        window.Close();
    }

    /// <summary>«Autoexec»: every theme in both views, how a change looks and the autoexec.</summary>
    private static async Task ToolsScreenshotsAsync(Window window, MainViewModel main, string dir, bool apply)
    {
        var tools = main.Tools;
        main.Current = tools;
        await WaitIdleAsync(main);
        await Task.Delay(1500);
        await WaitIdleAsync(main);

        foreach (var view in new[] { ToolsView.All, ToolsView.Easy })
        {
            await Show(view);
            foreach (var m in tools.Modules)
            {
                tools.SelectedModule = m;
                await Shot($"{m.Id}-{view}");
            }
        }

        var glows = tools.Modules.OfType<GlowsToolModule>().Single();
        tools.SelectedModule = glows;
        foreach (var tab in glows.Tabs.Skip(1))
        {
            glows.SelectedTab = tab;
            await Shot($"glows-{tab.Group}");
        }

        glows.SelectedTab = glows.Tabs[0];
        glows.Looks.Options[^1].ChooseCommand.Execute(null);
        await Shot("glows-rainbow");
        glows.Chosen = glows.VisibleItems[1];
        await Shot("glows-blink");

        var binds = tools.Modules.OfType<BindsToolModule>().Single();
        tools.SelectedModule = binds;
        binds.ToggleCommand.Execute(binds.Phrases[1]);
        await Shot("binds-pending");

        if (apply)
        {
            await tools.SaveCommand.ExecuteAsync(null);
            await Shot("saved");
            tools.SelectedModule = glows;
            tools.RequestToggle(glows, false);
            await WaitIdleAsync(main);
            await Shot("glows-off");
            tools.RequestToggle(glows, true);
            await WaitIdleAsync(main);
        }
        else
        {
            tools.DiscardCommand.Execute(null);
        }

        await Show(ToolsView.File);
        tools.File.CaretLine = 2;
        await Shot("file");
        if (apply)
        {
            tools.File.Text += "\n// linea de prueba";
            await tools.SaveCommand.ExecuteAsync(null);
            await Shot("file-saved");
            var sample = Path.Combine(dir, "importar-prueba.cfg");
            await File.WriteAllTextAsync(sample, "cl_crosshair_red 10\nbind \"g\" \"say_team vamos\"\nmi_otro_comando 5\ncl_disablehtmlmotd 1\n");
            await tools.ImportAsync(sample);
            await Shot("import");
            tools.File.CancelImportCommand.Execute(null);
        }

        Task Shot(string name) => CaptureAsync(window, Path.Combine(dir, $"tools-{name}.png"));

        async Task Show(ToolsView view)
        {
            tools.ViewIndex = (int)view;
            await Task.Delay(300);
            await WaitIdleAsync(main);
        }
    }

    private static async Task WaitIdleAsync(MainViewModel main)
    {
        for (var i = 0; i < 80 && main.State.RunningOperations > 0; i++)
        {
            await Task.Delay(250);
        }
    }

    private static async Task ScenesAsync(string dir, double[] seconds)
    {
        var costs = new List<string>();
        var only = Environment.GetEnvironmentVariable("EITOX_SCREENSHOT_PAGES")?.Split(',', StringSplitOptions.RemoveEmptyEntries);
        foreach (var scene in Infrastructure.Scenes.LivingScenes.All.Where(s => only?.Contains(s.Id) != false))
        {
            await Task.Run(() =>
            {
                scene.Load();
                var canvas = new Infrastructure.Scenes.PixelCanvas();
                for (var i = 0; i < 60; i++)
                {
                    scene.Render(canvas, i); // warms up, so the measure is that of a running program
                }

                var start = System.Diagnostics.Stopwatch.GetTimestamp();
                for (var i = 0; i < 240; i++)
                {
                    scene.Render(canvas, i / 24.0 * 4);
                }

                costs.Add($"{scene.Id}: {System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds / 240:0.00} ms");
                foreach (var t in seconds)
                {
                    scene.Render(canvas, t);
                    var picture = BitmapSource.Create(Infrastructure.Scenes.PixelCanvas.Width, Infrastructure.Scenes.PixelCanvas.Height, 96, 96, PixelFormats.Bgr32, null,
                        canvas.Pixels, Infrastructure.Scenes.PixelCanvas.Width * 4);
                    var encoder = new PngBitmapEncoder();
                    encoder.Frames.Add(BitmapFrame.Create(picture));
                    using var file = File.Create(Path.Combine(dir, $"escena-{scene.Id}-{t:00.0##}.png"));
                    encoder.Save(file);
                }

                scene.Unload();
            });
        }

        await File.WriteAllLinesAsync(Path.Combine(dir, "escenas-coste.txt"), costs);
    }

    private static async Task CaptureAsync(Window window, string file)
    {
        if (double.TryParse(Environment.GetEnvironmentVariable("EITOX_SCREENSHOT_DPI"), out var shotDpi) && shotDpi >= 96)
        {
            App.FitPixelTitles(shotDpi / 96);
        }

        await Task.Delay(700);
        await window.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
        Save(window, file);
    }

    private static void Save(Window window, string file)
    {
        var root = (FrameworkElement)window.Content;
        // The brush keeps the content's margin (the small windows have one), which its own size leaves out.
        var bounds = new Rect(0, 0, root.ActualWidth + root.Margin.Left + root.Margin.Right, root.ActualHeight + root.Margin.Top + root.Margin.Bottom);
        // The content's own size leaves out the interface scale (its LayoutTransform), which the brush does draw: the
        // captured area grows by that scale, so the whole window fits as on screen.
        var scale = UiPrefs.Current.Scale;
        var target = new Rect(0, 0, bounds.Width * scale, bounds.Height * scale);
        var composed = new DrawingVisual();
        using (var dc = composed.RenderOpen())
        {
            // The window background is not part of its content tree; paint it so the capture matches the screen.
            dc.DrawRectangle(window.Background, null, target);
            // Absolute viewbox: a child drawn past the window edge must not shrink the whole capture.
            dc.DrawRectangle(new VisualBrush(root) { Viewbox = target, ViewboxUnits = BrushMappingMode.Absolute, Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top }, null, target);
        }

        // EITOX_SCREENSHOT_DPI=120 or 144 draws the same layout at 125 % or 150 % pixel density (an
        // approximation of Windows scaling: layout rounding still follows the monitor).
        var dpi = double.TryParse(Environment.GetEnvironmentVariable("EITOX_SCREENSHOT_DPI"), out var d) && d >= 96 ? d : 96;
        var bmp = new RenderTargetBitmap((int)(target.Width * dpi / 96), (int)(target.Height * dpi / 96), dpi, dpi, PixelFormats.Pbgra32);
        bmp.Render(composed);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using var fs = File.Create(file);
        enc.Save(fs);
    }
}
