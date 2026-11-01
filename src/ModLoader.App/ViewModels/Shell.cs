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
    private bool _gameFound;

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
        LibraryReloaded?.Invoke();
    }
}

public abstract partial class PageViewModel(AppState state) : ObservableObject
{
    protected AppState State { get; } = state;
    protected ModLoaderContext Context => State.Context;
    protected IDialogService Dialogs => State.Dialogs;

    public abstract string Title { get; }
    public abstract string Glyph { get; }

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private string _status = string.Empty;

    public virtual Task OnShownAsync() => Task.CompletedTask;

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
            Dialogs.ShowError("ModLoader", ex.Message);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or HttpRequestException)
        {
            Status = ex.Message;
            Context.Log.Error("ui", label, ex);
            Dialogs.ShowError("ModLoader", $"{label}: {ex.Message}");
        }
        finally
        {
            State.RunningOperations--;
            IsBusy = State.RunningOperations > 0;
        }
    }

    protected Task RunAsync(string label, Action action) => RunAsync(label, () => Task.Run(action));
}

public sealed partial class MainViewModel : ObservableObject
{
    public MainViewModel(AppState state)
    {
        State = state;
        Pages =
        [
            new LibraryViewModel(state),
            new ProfilesViewModel(state),
            new GameViewModel(state),
            new ToolsViewModel(state),
            new DiagnosticsViewModel(state),
            new ActivityViewModel(state),
        ];
        _current = Pages[0];
    }

    public AppState State { get; }
    public ObservableCollection<PageViewModel> Pages { get; }

    [ObservableProperty]
    private PageViewModel _current;

    async partial void OnCurrentChanged(PageViewModel value) => await value.OnShownAsync();

    [RelayCommand]
    private void Navigate(PageViewModel page) => Current = page;

    public async Task InitializeAsync()
    {
        await State.ReloadLibraryAsync();
        await Current.OnShownAsync();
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
    private void OpenLogFolder() => System.Diagnostics.Process.Start("explorer.exe", Context.Paths.Logs)?.Dispose();
}
