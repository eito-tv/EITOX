using System.Collections.ObjectModel;
using System.IO;
using System.Net.Http;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModLoader.App.Infrastructure;
using ModLoader.Core;
using ModLoader.Library;
using ModLoader.Logging;
using ModLoader.Services;

namespace ModLoader.App.ViewModels;

/// <summary>State shared by every page: the context, the latest library scan and UI services.</summary>
public sealed partial class AppState : ObservableObject
{
    public AppState(ModLoaderContext context, IDialogService dialogs)
    {
        Context = context;
        Dialogs = dialogs;
    }

    public ModLoaderContext Context { get; }
    public IDialogService Dialogs { get; }

    [ObservableProperty]
    private IReadOnlyList<ModRecord> _mods = [];

    [ObservableProperty]
    private string _gameStatus = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanLaunch), nameof(LaunchHint))]
    [NotifyCanExecuteChangedFor(nameof(LaunchGameCommand))]
    private bool _gameFound;

    /// <summary>left4dead2.exe is open (checked every few seconds by <see cref="WatchGameAsync"/>); nothing is installed meanwhile.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanLaunch), nameof(LaunchHint))]
    [NotifyCanExecuteChangedFor(nameof(LaunchGameCommand))]
    private bool _gameRunning;

    /// <summary>A Versus package is installed (some mod of the last scan is in it).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LaunchHint))]
    private bool _hasPackage;

    /// <summary>«Jugar» works whenever the game is found and closed; with no package it simply starts the game as it is (N-5).</summary>
    public bool CanLaunch => GameFound && !GameRunning;

    public string LaunchHint => !GameFound ? "No se ha encontrado Left 4 Dead 2."
        : GameRunning ? "Left 4 Dead 2 ya está abierto."
        : !HasPackage ? "Inicia Left 4 Dead 2 a través de Steam (sin paquete Versus: el juego carga sus addons normales)."
        : "Inicia Left 4 Dead 2 a través de Steam";

    // ---------- Sidebar game card ----------

    /// <summary>«Steam · build 23990068», «carpeta elegida», «L4D2_DIR»…</summary>
    [ObservableProperty]
    private string _gameSourceText = string.Empty;

    /// <summary>«Listo para jugar», «Abierto: no se puede instalar», «No encontrado».</summary>
    [ObservableProperty]
    private string _gameStateText = "Buscando Left 4 Dead 2…";

    [ObservableProperty]
    private Tone _gameStateTone = Tone.Muted;

    /// <summary>«70 mods en Versus · 1,67 GB» or «Sin paquete Versus».</summary>
    [ObservableProperty]
    private string _packageSummary = string.Empty;

    private void RefreshGameState()
    {
        GameStateText = !GameFound ? "No encontrado" : GameRunning ? "Abierto: no se puede instalar" : "Listo para jugar";
        GameStateTone = !GameFound ? Tone.Bad : GameRunning ? Tone.Warn : Tone.Good;
    }

    partial void OnGameRunningChanged(bool value) => RefreshGameState();

    partial void OnGameFoundChanged(bool value) => RefreshGameState();

    // ---------- Window ----------

    /// <summary>Narrow window: the navigation rail shows icons only and the library folds its filters.</summary>
    [ObservableProperty]
    private bool _isCompact;

    // ---------- Toasts ----------

    /// <summary>Short notices at the bottom right: success and information close on their own; at most three at once.</summary>
    public ObservableCollection<ToastItem> Toasts { get; } = [];

    public void Notify(string text, ToastKind kind)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        while (Toasts.Count >= 3)
        {
            Toasts.RemoveAt(0);
        }

        var toast = new ToastItem(text, kind, this);
        Toasts.Add(toast);
        _ = DismissLaterAsync(toast);
    }

    private async Task DismissLaterAsync(ToastItem toast)
    {
        await Task.Delay(toast.Kind == ToastKind.Success ? 5000 : 7000);
        Toasts.Remove(toast);
    }

    public void Dismiss(ToastItem toast) => Toasts.Remove(toast);

    [RelayCommand(CanExecute = nameof(CanLaunch))]
    private void LaunchGame()
    {
        try
        {
            ExternalApps.LaunchGame();
        }
        catch (ModLoaderException ex)
        {
            Context.Log.Error("ui", ex.Message, ex);
            Dialogs.ShowError("EITOX", ex.Message);
            return;
        }

        // Configuración › General. EITOX never closes in the middle of an operation: it minimizes instead.
        if (System.Windows.Application.Current?.MainWindow is not { } window)
        {
            return;
        }

        switch (Context.Settings.AfterLaunch)
        {
            case AfterLaunch.Close when RunningOperations == 0:
                window.Close();
                break;
            case AfterLaunch.Close or AfterLaunch.Minimize:
                window.WindowState = System.Windows.WindowState.Minimized;
                break;
        }
    }

    /// <summary>Writes settings.json now (Configuración saves each change at once). A failure is a notice, never a crash.</summary>
    public void SaveSettings()
    {
        try
        {
            Context.SettingsStore.Save(Context.Settings);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ModLoaderException)
        {
            Context.Log.Warn("ajustes", $"No se pudo guardar la configuración: {ex.Message}");
            Notify($"No se pudo guardar la configuración: {ex.Message}", ToastKind.Warning);
        }
    }

    /// <summary>
    /// Keeps <see cref="GameRunning"/> current while EITOX is open (started once, on the UI thread). A failed poll is logged
    /// and the next one goes on (N-4): the engine checks again on its own before writing anything.
    /// </summary>
    public async Task WatchGameAsync()
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(2));
        do
        {
            try
            {
                GameRunning = await Task.Run(Context.Monitor.IsGameRunning);
            }
            catch (Exception ex)
            {
                // Whatever the process query throws, the watcher must survive; the error is only informative here.
                Context.Log.Warn("juego", $"No se pudo comprobar si Left 4 Dead 2 está abierto: {ex.Message}");
            }
        }
        while (await timer.WaitForNextTickAsync());
    }

    /// <summary>Operations currently running from any page. While non-zero, page actions are disabled.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    private int _runningOperations;

    public bool IsIdle => RunningOperations == 0;

    public event Action? LibraryReloaded;

    /// <summary>
    /// Scans the library and shows it at once; the Workshop titles and dates arrive in a second pass (at most 15 s, the
    /// network never holds the list back), after which the pages are told again.
    /// </summary>
    public async Task ReloadLibraryAsync()
    {
        var game = Context.GameServices?.Game;
        GameFound = game is not null;
        GameStatus = game is null ? "Juego no encontrado" : $"Left 4 Dead 2 · {game.Source switch { GameSource.Custom => "ruta personalizada", GameSource.Environment => "L4D2_DIR", _ => "Steam" }}";
        GameSourceText = game is null ? "Indica su carpeta en «Juego»"
            : (game.Source switch { GameSource.Custom => "Carpeta elegida", GameSource.Environment => "L4D2_DIR", _ => "Steam" }) + (game.BuildId is { } b ? $" · build {b}" : string.Empty);
        var local = game is null ? [] : await Context.ScanLibraryAsync();
        Publish(local);
        if (game is null || local.Count == 0)
        {
            return;
        }

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var enriched = await Context.EnrichWithWorkshopAsync(local, timeout.Token);
        if (!ReferenceEquals(enriched, local) && ReferenceEquals(Mods, local))
        {
            Publish(enriched);
        }
    }

    private void Publish(IReadOnlyList<ModRecord> mods)
    {
        Mods = mods;
        var packaged = mods.Where(m => m.Mounted).ToList();
        HasPackage = packaged.Count > 0;
        PackageSummary = !GameFound ? string.Empty
            : packaged.Count == 0 ? "Sin paquete Versus"
            : $"{packaged.Count} mods en Versus · {ModItemViewModel.FormatSize(packaged.Sum(m => m.SizeBytes))}";
        RefreshGameState();
        LibraryReloaded?.Invoke();
    }
}

public enum ToastKind
{
    Success,
    Info,
    Warning,
}

/// <summary>One notice of the toast stack.</summary>
public sealed class ToastItem(string text, ToastKind kind, AppState owner)
{
    public string Text { get; } = text;
    public ToastKind Kind { get; } = kind;
    public Tone Tone => Kind switch { ToastKind.Success => Tone.Good, ToastKind.Warning => Tone.Warn, _ => Tone.Info };

    public void Dismiss() => owner.Dismiss(this);
}

public abstract partial class PageViewModel(AppState state) : ObservableObject
{
    public AppState State { get; } = state;
    protected ModLoaderContext Context => State.Context;
    protected IDialogService Dialogs => State.Dialogs;

    public abstract string Title { get; }
    public abstract string Glyph { get; }

    /// <summary>Technical or unfinished options: shown on the full build, hidden on the Beta (the code is the same).</summary>
    public bool ShowAdvanced => !AppEdition.IsBeta;

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private string _status = string.Empty;

    /// <summary>0–1 while an operation can say how far it is; null shows the indeterminate bar.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasProgress), nameof(ProgressPercent))]
    private double? _progress;

    public bool HasProgress => Progress is not null;
    public double ProgressPercent => (Progress ?? 0) * 100;

    public virtual Task OnShownAsync() => Task.CompletedTask;

    /// <summary>Shows a mount's progress in the status text and the bar («Creando el paquete: 1,2 de 1,9 GB · 63 %»).</summary>
    protected IProgress<ModLoader.Install.MountProgress> MountProgressTo(string working) => new Progress<ModLoader.Install.MountProgress>(p =>
    {
        Progress = p.Fraction;
        var phase = p.Phase == "verificando" ? "verificando" : "combinando";
        Status = $"{working}: {phase} {p.Done / 1024d / 1024 / 1024:0.0} de {p.Total / 1024d / 1024 / 1024:0.0} GB · {p.Fraction * 100:0} %";
    });

    /// <summary>Called when another page takes the screen: a page stops its animations here.</summary>
    public virtual void OnHidden()
    {
    }

    /// <summary>A message set outside an operation («✓ 3 mod(s) marcados») is a toast; while busy, the pill shows it.</summary>
    partial void OnStatusChanged(string value)
    {
        if (!IsBusy && !_inRun)
        {
            Toast(value);
        }
    }

    private bool _inRun;

    private void Toast(string text)
    {
        if (text.Length == 0)
        {
            return;
        }

        State.Notify(text.TrimStart('✓', ' '), text.StartsWith('✓') ? ToastKind.Success : ToastKind.Info);
    }

    /// <summary>Runs an operation, keeps the UI responsive and turns ModLoader errors into readable messages.</summary>
    protected async Task RunAsync(string label, Func<Task> action)
    {
        IsBusy = true;
        _inRun = true;
        State.RunningOperations++;
        var working = label + "…";
        Status = working;
        try
        {
            await action();
            // A result message set by the action becomes a toast; the "working…" text just goes away.
            if (Status == working)
            {
                Status = string.Empty;
            }
            else if (!Status.StartsWith("Cancelado", StringComparison.Ordinal))
            {
                Toast(Status);
            }
        }
        catch (ModLoaderException ex) when (ex.Code == ErrorCode.Cancelled)
        {
            Status = "Cancelado.";
        }
        catch (ModLoaderException ex)
        {
            Status = ex.Message;
            Context.Log.Error("ui", label, ex);
            Dialogs.ShowError("EITOX", ex.Message + RollbackNote(ex));
        }
        catch (OperationCanceledException ex)
        {
            // A download or a Web API call that ran out of time (HttpClient reports it as a cancellation).
            Status = $"{label}: tardó demasiado y se ha cancelado.";
            Context.Log.Error("ui", label, ex);
            Dialogs.ShowError("EITOX", $"{label}: la operación tardó demasiado y se ha cancelado. Comprueba la conexión e inténtalo de nuevo.{RollbackNote(ex)}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or HttpRequestException or InvalidDataException
            or System.Text.Json.JsonException or NotSupportedException or System.ComponentModel.Win32Exception)
        {
            // Disk, permissions, network, a damaged archive or JSON, an image the codecs cannot read, a program that will not start.
            Status = ex.Message;
            Context.Log.Error("ui", label, ex);
            Dialogs.ShowError("EITOX", $"{label}: {Describe(ex)}{RollbackNote(ex)}");
        }
        finally
        {
            State.RunningOperations--;
            IsBusy = State.RunningOperations > 0;
            Progress = null;
            _inRun = false;
        }
    }

    protected Task RunAsync(string label, Action action) => RunAsync(label, () => Task.Run(action));

    /// <summary>Runs a quick action on the UI thread (open Steam, the Explorer…) and turns its failure into a readable notice.</summary>
    protected void Guard(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        try
        {
            action();
        }
        catch (ModLoaderException ex)
        {
            Status = ex.Message;
            Context.Log.Error("ui", ex.Message, ex);
            Dialogs.ShowError("EITOX", ex.Message);
        }
    }

    /// <summary>The technical message plus, where it helps, what the user can do about it.</summary>
    protected static string Describe(Exception ex) => ex switch
    {
        InvalidDataException => $"el archivo está dañado o no tiene el formato esperado. {ex.Message}",
        System.Text.Json.JsonException => $"se recibió o leyó un dato con un formato inesperado. {ex.Message}",
        NotSupportedException => $"el formato no es compatible. {ex.Message}",
        HttpRequestException => $"no se pudo conectar. {ex.Message}",
        UnauthorizedAccessException => $"sin permiso para acceder al archivo o la carpeta. {ex.Message}",
        _ => ex.Message,
    };

    /// <summary>When undoing the failed operation also failed (H-2), the error says so after the original one.</summary>
    protected static string RollbackNote(Exception ex) =>
        ex.Data["rollback"] is Exception r ? $"{Environment.NewLine}{Environment.NewLine}Además, no se pudo deshacer: {r.Message}" : string.Empty;
}

public sealed partial class MainViewModel : ObservableObject
{
    public MainViewModel(AppState state)
    {
        State = state;
        Library = new LibraryViewModel(state);
        Packages = new PackagesViewModel(state);
        Game = new GameViewModel(state);
        Tools = new ToolsViewModel(state);
        Sprays = new SprayCreatorViewModel(state);
        Backgrounds = new BackgroundsViewModel(state);
        Diagnostics = new DiagnosticsViewModel(state);
        Home = new HomeViewModel(state, this);
        Eito = new EitoViewModel(state);
        Feedback = new FeedbackViewModel(state);
        Settings = new SettingsViewModel(state, Game);
        // The Beta hides the technical activity log (still reachable from Feedback → «Abrir registros»).
        NavPages = AppEdition.IsBeta
            ? [Home, Library, Packages, Sprays, Backgrounds, Tools, Game, Diagnostics, Feedback]
            : [Home, Library, Packages, Sprays, Backgrounds, Tools, Game, Diagnostics, new ActivityViewModel(state), Feedback];
        Pages = [.. NavPages, Settings, Eito];
        _current = Home;
        _railCollapsed = state.Context.Settings.RailCollapsed;
        State.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(AppState.IsCompact))
            {
                OnPropertyChanged(nameof(IsRailNarrow));
            }
        };
    }

    public AppState State { get; }
    public HomeViewModel Home { get; }
    public LibraryViewModel Library { get; }
    public PackagesViewModel Packages { get; }
    public GameViewModel Game { get; }
    public ToolsViewModel Tools { get; }
    public SprayCreatorViewModel Sprays { get; }

    /// <summary>«Fondos»: the background of the game's menus.</summary>
    public BackgroundsViewModel Backgrounds { get; }
    public DiagnosticsViewModel Diagnostics { get; }
    public EitoViewModel Eito { get; }
    public FeedbackViewModel Feedback { get; }

    /// <summary>«Configuración»: at the bottom of the rail, above «Eito» (DU8, DU23).</summary>
    public SettingsViewModel Settings { get; }

    /// <summary>Main navigation rail; «Eito» sits apart at the bottom.</summary>
    public IReadOnlyList<PageViewModel> NavPages { get; }

    /// <summary>Every page, in rail order (used by the screenshot mode).</summary>
    public ObservableCollection<PageViewModel> Pages { get; }

    /// <summary>«EITOX 0.6.0-beta.1» on the sidebar (with «· Developer» on the full build).</summary>
    public static string Version => AppEdition.DisplayName;

    public static bool IsBeta => AppEdition.IsBeta;

    [ObservableProperty]
    private PageViewModel _current;

    /// <summary>True while the first library scan runs (the loading screen is shown).</summary>
    [ObservableProperty]
    private bool _isLoading = true;

    /// <summary>Left 4 Dead 2's own icon, read from the installed game's executable.</summary>
    [ObservableProperty]
    private System.Windows.Media.ImageSource? _gameIcon;

    async partial void OnCurrentChanged(PageViewModel value) => await value.OnShownAsync();

    partial void OnCurrentChanged(PageViewModel? oldValue, PageViewModel newValue) => oldValue?.OnHidden();

    [RelayCommand]
    private void Navigate(PageViewModel page) => Current = page;

    /// <summary>The user's own choice for the rail; a narrow window folds it anyway (<see cref="AppState.IsCompact"/>).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsRailNarrow))]
    private bool _railCollapsed;

    /// <summary>Icons only on the navigation rail.</summary>
    public bool IsRailNarrow => RailCollapsed || State.IsCompact;

    [RelayCommand]
    private void ToggleRail() => RailCollapsed = !RailCollapsed;

    /// <summary>Remembered for the next time EITOX opens (saved with the window placement on close).</summary>
    partial void OnRailCollapsedChanged(bool value) => State.Context.Settings.RailCollapsed = value;

    [RelayCommand]
    private void DismissToast(ToastItem toast) => toast?.Dismiss();

    /// <summary>Opens Herramientas on a module («crosshair», «glows»…); null keeps the last one.</summary>
    public void OpenTools(string? moduleId)
    {
        Tools.Focus(moduleId);
        Current = Tools;
    }

    public async Task InitializeAsync()
    {
        IsLoading = true;
        _ = State.WatchGameAsync();
        try
        {
            await State.ReloadLibraryAsync();
            if (State.Context.GameServices?.Game is { } game)
            {
                GameIcon = GameIconLoader.Load(Path.Combine(game.Root, "left4dead2.exe"));
            }

            await Current.OnShownAsync();
        }
        finally
        {
            IsLoading = false;
        }

        // After loading: if Steam put the game's menu backgrounds back over the player's one, offer to apply it again.
        await Backgrounds.CheckAtStartupAsync();
    }
}

public sealed partial class ActivityViewModel : PageViewModel
{
    public ActivityViewModel(AppState state)
        : base(state)
    {
        foreach (var e in Context.Memory.Entries)
        {
            Entries.Insert(0, e);
        }

        Context.Memory.EntryWritten += e => System.Windows.Application.Current?.Dispatcher.BeginInvoke(() =>
        {
            Entries.Insert(0, e);
            if (Entries.Count > 500)
            {
                Entries.RemoveAt(Entries.Count - 1);
            }
        });
    }

    public override string Title => "Actividad";
    public override string Glyph => "";
    public ObservableCollection<OperationLogEntry> Entries { get; } = [];

    [RelayCommand]
    private void OpenLogFolder() => Guard(() => ExternalApps.OpenFolder(Context.Paths.Logs));
}
