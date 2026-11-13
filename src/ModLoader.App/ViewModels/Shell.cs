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
    [NotifyPropertyChangedFor(nameof(CanLaunch), nameof(LaunchHint))]
    [NotifyCanExecuteChangedFor(nameof(LaunchGameCommand))]
    private bool _hasPackage;

    public bool CanLaunch => GameFound && HasPackage && !GameRunning;

    public string LaunchHint => !GameFound ? "No se ha encontrado Left 4 Dead 2."
        : GameRunning ? "Left 4 Dead 2 ya está abierto."
        : !HasPackage ? "Crea primero tu paquete en EITOX."
        : "Inicia Left 4 Dead 2 a través de Steam";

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

    public async Task ReloadLibraryAsync()
    {
        var game = Context.GameServices?.Game;
        GameFound = game is not null;
        GameStatus = game is null ? "Juego no encontrado" : $"Left 4 Dead 2 · {game.Source switch { GameSource.Custom => "ruta personalizada", GameSource.Environment => "L4D2_DIR", _ => "Steam" }}";
        Mods = game is null ? [] : await Context.LoadLibraryAsync();
        HasPackage = Mods.Any(m => m.Mounted);
        LibraryReloaded?.Invoke();
    }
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

    /// <summary>Runs an operation, keeps the UI responsive and turns ModLoader errors into readable messages.</summary>
    protected async Task RunAsync(string label, Func<Task> action)
    {
        IsBusy = true;
        State.RunningOperations++;
        var working = label + "…";
        Status = working;
        try
        {
            await action();
            // A result message set by the action stays visible (silent notification); only the "working…" text is cleared.
            if (Status == working)
            {
                Status = string.Empty;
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
    private static string Describe(Exception ex) => ex switch
    {
        InvalidDataException => $"el archivo está dañado o no tiene el formato esperado. {ex.Message}",
        System.Text.Json.JsonException => $"se recibió o leyó un dato con un formato inesperado. {ex.Message}",
        NotSupportedException => $"el formato no es compatible. {ex.Message}",
        HttpRequestException => $"no se pudo conectar. {ex.Message}",
        UnauthorizedAccessException => $"sin permiso para acceder al archivo o la carpeta. {ex.Message}",
        _ => ex.Message,
    };

    /// <summary>When undoing the failed operation also failed (H-2), the error says so after the original one.</summary>
    private static string RollbackNote(Exception ex) =>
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
        Diagnostics = new DiagnosticsViewModel(state);
        Home = new HomeViewModel(state, this);
        Eito = new EitoViewModel(state);
        Feedback = new FeedbackViewModel(state);
        // The Beta hides the technical activity log (still reachable from Feedback → «Abrir registros»).
        NavPages = AppEdition.IsBeta
            ? [Home, Library, Packages, Sprays, Tools, Game, Diagnostics, Feedback]
            : [Home, Library, Packages, Sprays, Tools, Game, Diagnostics, new ActivityViewModel(state), Feedback];
        Pages = [.. NavPages, Eito];
        _current = Home;
    }

    public AppState State { get; }
    public HomeViewModel Home { get; }
    public LibraryViewModel Library { get; }
    public PackagesViewModel Packages { get; }
    public GameViewModel Game { get; }
    public ToolsViewModel Tools { get; }
    public SprayCreatorViewModel Sprays { get; }
    public DiagnosticsViewModel Diagnostics { get; }
    public EitoViewModel Eito { get; }
    public FeedbackViewModel Feedback { get; }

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

    [RelayCommand]
    private void Navigate(PageViewModel page) => Current = page;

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
