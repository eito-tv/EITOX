using System.Collections.ObjectModel;
using System.IO;
using System.Net.Http;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModLoader.App.Infrastructure;
using ModLoader.App.Infrastructure.Scenes;
using ModLoader.Core;
using ModLoader.Library;
using ModLoader.Logging;
using ModLoader.Services;
using ModLoader.Services.Mods;
using ModLoader.Services.Sounds;

namespace ModLoader.App.ViewModels;

/// <summary>State shared by every page: the context, the latest library scan and UI services.</summary>
public sealed partial class AppState : ObservableObject
{
    public AppState(ModLoaderContext context, IDialogService dialogs)
    {
        Context = context;
        Dialogs = dialogs;
        _hideSprays = context.Settings.HideSprays;
        _hideFlashlights = ModPhoto.CoversFlashlight = context.Settings.HideFlashlights;
        _showMark = !context.Settings.HideMark;
        _skipIntro = context.Settings.SkipIntro;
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

    public string LaunchHint => !GameFound ? Lang.T("No encontramos Left 4 Dead 2.")
        : GameRunning ? Lang.T("Left 4 Dead 2 ya está abierto.")
        : (HasPackage ? Lang.T("Abre el juego con tus mods.") : Lang.T("Abre el juego. Aún no tienes mods puestos."))
            + (Context.Settings.AfterLaunch is AfterLaunch.Close ? Lang.T(" EITOX se cierra solo; puedes cambiarlo en «Ajustes».") : string.Empty);

    /// <summary>«Saltar la intro», under «Jugar».</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SkipIntroHint))]
    private bool _skipIntro;

    /// <summary>Steam does it too, because the player wrote it in the options of the game: switching it off changes it there.</summary>
    [ObservableProperty]
    private bool _steamSkipsIntro;

    /// <summary>It is being changed in Steam.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSkipIntro), nameof(SkipIntroHint))]
    private bool _isChangingIntro;

    public bool CanSkipIntro => !IsChangingIntro;

    public string SkipIntroHint => IsChangingIntro ? Lang.T("Cambiándolo en Steam. Tarda unos segundos.")
        : SkipIntro ? Lang.T("No verás el video que sale al abrir Left 4 Dead 2.") : Lang.T("Esto salta el video que sale al abrir Left 4 Dead 2.");

    private bool _isShowingIntro;

    partial void OnSkipIntroChanged(bool value)
    {
        if (_isShowingIntro)
        {
            return;
        }

        Context.Settings.SkipIntro = value;
        SaveSettings();
        if (!value && SteamSkipsIntro)
        {
            _ = ShowIntroAgainAsync();
        }
    }

    partial void OnSteamSkipsIntroChanged(bool value) => ShowSkipIntro();

    /// <summary>The switch as things are, without asking for anything.</summary>
    private void ShowSkipIntro()
    {
        _isShowingIntro = true;
        SkipIntro = SteamSkipsIntro || Context.Settings.SkipIntro;
        _isShowingIntro = false;
    }

    /// <summary>The video comes back also when it was Steam who skipped it: that can only be written with Steam closed.</summary>
    private async Task ShowIntroAgainAsync()
    {
        try
        {
            IsChangingIntro = true;
            if (GameRunning)
            {
                Notify(Lang.T("Cierra Left 4 Dead 2 y vuelve a intentarlo."), ToastKind.Warning);
                return;
            }

            var isOpen = await Task.Run(() => Context.SteamClient.OpenSince) is not null;
            if (isOpen && !Dialogs.Confirm(Lang.T("Volver a ver la intro"), Lang.T("Steam también la está saltando. Para quitarlo, EITOX cierra Steam, lo cambia y lo vuelve a abrir. Si estás bajando algo, sigue después."),
                    confirmText: Lang.T("Cerrar y abrir Steam")))
            {
                return;
            }

            await Context.SteamIntro.ShowAgainAsync();
            SteamSkipsIntro = false;
            Notify(Lang.T("✓ Listo: verás la intro la próxima vez que juegues."), ToastKind.Success);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ModLoaderException)
        {
            Context.Log.Error("steam", "Volver a ver la intro", ex);
            Dialogs.ShowError(Lang.T("No se pudo cambiar"), Lang.Show(ex.Message));
        }
        finally
        {
            IsChangingIntro = false;
            ShowSkipIntro();
        }
    }

    /// <summary>What the player has in Steam, read in the background when EITOX starts.</summary>
    public async Task ReadSteamAsync() => SteamSkipsIntro = await Task.Run(() => Context.SteamIntro.IsSkipped);

    public void SetAfterLaunch(AfterLaunch value)
    {
        Context.Settings.AfterLaunch = value;
        SaveSettings();
        OnPropertyChanged(nameof(LaunchHint));
    }

    // ---------- Sidebar game card ----------

    /// <summary>«Steam · build 23990068», «carpeta elegida», «L4D2_DIR»…</summary>
    [ObservableProperty]
    private string _gameSourceText = string.Empty;

    /// <summary>«Listo para jugar», «Juego abierto», «Falta el juego».</summary>
    [ObservableProperty]
    private string _gameStateText = Lang.T("Buscando Left 4 Dead 2…");

    [ObservableProperty]
    private Tone _gameStateTone = Tone.Muted;

    /// <summary>«70 mods puestos · 1,67 GB» or «Sin mods puestos».</summary>
    [ObservableProperty]
    private string _packageSummary = string.Empty;

    private void RefreshGameState()
    {
        GameStateText = !GameFound ? Lang.T("Falta el juego") : GameRunning ? Lang.T("Juego abierto") : Lang.T("Listo para jugar");
        GameStateTone = !GameFound ? Tone.Bad : GameRunning ? Tone.Warn : Tone.Good;
    }

    partial void OnGameRunningChanged(bool value)
    {
        RefreshGameState();
        if (!value)
        {
            _ = FreeKeysAsync(); // the game has just written what its keys do
            _ = LookForModsAsync(); // and has downloaded the new subscriptions
        }
    }

    /// <summary>The keys taken out of «Frases» that the game has already forgotten are the player's again. Best effort: it can wait for the next time.</summary>
    public Task FreeKeysAsync() => Task.Run(() =>
    {
        try
        {
            Context.GameServices?.Autoexec.ForgetFreedKeys();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ModLoaderException)
        {
            Context.Log.Warn("autoexec", $"No se pudieron soltar las teclas quitadas: {ex.Message}");
        }
    });

    partial void OnGameFoundChanged(bool value) => RefreshGameState();

    // ---------- Window ----------

    /// <summary>Narrow window: the library folds its filters and the wide panels leave their place.</summary>
    [ObservableProperty]
    private bool _isCompact;

    /// <summary>Not even so does the page fit beside the menu with its names: only its icons.</summary>
    [ObservableProperty]
    private bool _isRailTight;

    /// <summary>A low window: the sections of the menu go closer together.</summary>
    [ObservableProperty]
    private bool _isRailLow;

    /// <summary>Lower still: the note under «Saltar la intro» leaves its place to the menu.</summary>
    [ObservableProperty]
    private bool _isRailShort;

    // ---------- Sprays ----------

    /// <summary>The player's sprays are covered on every page (<see cref="AppSettings.HideSprays"/>); in the game nothing changes.</summary>
    [ObservableProperty]
    private bool _hideSprays;

    partial void OnHideSpraysChanged(bool value)
    {
        Context.Settings.HideSprays = value;
        SaveSettings();
    }

    /// <summary>The same for the player's flashlights (<see cref="AppSettings.HideFlashlights"/>).</summary>
    [ObservableProperty]
    private bool _hideFlashlights;

    partial void OnHideFlashlightsChanged(bool value)
    {
        Context.Settings.HideFlashlights = value;
        SaveSettings();
    }

    partial void OnHideFlashlightsChanging(bool value) => ModPhoto.CoversFlashlight = value; // before anyone looks at it

    // ---------- The logo of the corner ----------

    /// <summary>A small logo of EITO goes in the corner of the menu backgrounds and the Steam pictures (<see cref="AppSettings.HideMark"/>).</summary>
    [ObservableProperty]
    private bool _showMark;

    partial void OnShowMarkChanged(bool value)
    {
        Context.Settings.HideMark = !value;
        SaveSettings();
    }

    /// <summary>What is drawn in the corner; null when the player took it off.</summary>
    public ModLoader.Sprays.RgbaImage? Mark => ShowMark ? Branding.Logo : null;

    // ---------- Sounds ----------

    /// <summary>Asks the interface for a sound (<see cref="Sfx"/> listens; without it, silence).</summary>
    public event Action<UiSound>? Sound;

    public void PlaySound(UiSound sound) => Sound?.Invoke(sound);

    // ---------- Toasts ----------

    /// <summary>Short notices at the bottom right: success and information close on their own; at most three at once.</summary>
    public ObservableCollection<ToastItem> Toasts { get; } = [];

    public void Notify(string text, ToastKind kind, UiSound? sound = null)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        PlaySound(sound ?? kind switch { ToastKind.Success => UiSound.Success, ToastKind.Warning => UiSound.Warning, _ => UiSound.Notice });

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
    private async Task LaunchGameAsync()
    {
        if (IsIdle)
        {
            await FreeKeysAsync();
        }

        try
        {
            ExternalApps.LaunchGame(Context);
        }
        catch (ModLoaderException ex)
        {
            Context.Log.Error("ui", ex.Message, ex);
            Dialogs.ShowError("EITOX", Lang.Show(ex.Message));
            return;
        }

        // Ajustes › General. EITOX never closes in the middle of an operation: it minimizes instead.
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

    /// <summary>Writes settings.json now (Ajustes saves each change at once). A failure is a notice, never a crash.</summary>
    public void SaveSettings()
    {
        try
        {
            Context.SettingsStore.Save(Context.Settings);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ModLoaderException)
        {
            Context.Log.Warn("ajustes", $"No se pudieron guardar tus ajustes: {ex.Message}");
            Notify(Lang.F($"No se pudieron guardar tus ajustes: {Lang.Show(ex.Message)}"), ToastKind.Warning);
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

    /// <summary>How far the reading of the mods is; null when nothing is being read.</summary>
    [ObservableProperty]
    private ScanProgress? _reading;

    /// <summary>
    /// Scans the library and shows it at once; the Workshop titles and dates arrive in a second pass (at most 15 s, the
    /// network never holds the list back), after which the pages are told again.
    /// </summary>
    public async Task ReloadLibraryAsync()
    {
        await ScanLibraryAsync();
        await CompleteLibraryAsync();
    }

    /// <summary>The folders of the mods as they were at the last scan; null until there has been one.</summary>
    private string? _addonsMark;

    private bool _isLooking;

    /// <summary>Mods just subscribed to in Steam that are not here yet: the game downloads them the next time it opens.</summary>
    [ObservableProperty]
    private int _waitingMods;

    /// <summary>
    /// The player comes back to EITOX or closes the game: whatever came or went in the meantime is read without being asked.
    /// When nothing changed it is only a look at two folders.
    /// </summary>
    public async Task LookForModsAsync()
    {
        if (_isLooking || _addonsMark is null || !IsIdle || GameRunning || Context.GameServices?.Game is not { } game)
        {
            return;
        }

        _isLooking = true;
        try
        {
            var (mark, waiting) = await Task.Run(() => LookOutside(game));
            WaitingMods = waiting;
            if (mark is null || mark == _addonsMark || !IsIdle)
            {
                return;
            }

            var before = Mods.Select(m => m.FullPath).ToHashSet(StringComparer.OrdinalIgnoreCase);
            RunningOperations++;
            try
            {
                await ScanLibraryAsync();
            }
            finally
            {
                RunningOperations--;
            }

            if (Mods.Count(m => !before.Contains(m.FullPath)) is > 0 and var fresh)
            {
                Notify(fresh == 1 ? Lang.T("Hay 1 mod nuevo en «Mis mods».") : Lang.F($"Hay {fresh} mods nuevos en «Mis mods»."), ToastKind.Success);
            }

            await CompleteLibraryAsync();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ModLoaderException)
        {
            // Nobody asked for this: it is tried again the next time the player comes back.
            Context.Log.Warn("library", $"No se pudo mirar si hay mods nuevos: {ex.Message}");
        }
        finally
        {
            _isLooking = false;
        }
    }

    private (string? Mark, int Waiting) LookOutside(GameInstallation game)
    {
        try
        {
            return (AddonsFolder.Mark(game), AddonsFolder.Waiting(Context.Steam.FindSteamRoot(), game, DateTimeOffset.Now).Count);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ModLoaderException)
        {
            Context.Log.Warn("library", $"No se pudo mirar la carpeta de mods: {ex.Message}");
            return (null, 0);
        }
    }

    /// <summary>What is on the disk: files, contents and what is in the game.</summary>
    public async Task ScanLibraryAsync()
    {
        var game = Context.GameServices?.Game;
        GameFound = game is not null;
        GameStatus = game is null ? Lang.T("Juego no encontrado") : $"Left 4 Dead 2 · {game.Source switch { GameSource.Custom => Lang.T("ruta personalizada"), GameSource.Environment => "L4D2_DIR", _ => "Steam" }}";
        GameSourceText = game is null ? Lang.T("Indica su carpeta en «Ajustes»")
            : (game.Source switch { GameSource.Custom => Lang.T("Carpeta elegida"), GameSource.Environment => "L4D2_DIR", _ => "Steam" }) + (game.BuildId is { } b ? Lang.F($" · build {b}") : string.Empty);
        (_addonsMark, WaitingMods) = game is null ? (null, 0) : await Task.Run(() => LookOutside(game));
        var local = game is null ? [] : await Context.ScanLibraryAsync(new Progress<ScanProgress>(p => Reading = p));
        Reading = null;
        Publish(local);
    }

    /// <summary>The Workshop titles and dates of what was scanned.</summary>
    public async Task CompleteLibraryAsync()
    {
        var local = Mods;
        if (!GameFound || local.Count == 0)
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

    /// <summary>The game uses a package of mods that are no longer on the PC: «Sin mods puestos» would not be true.</summary>
    private bool UsesDeletedMods()
    {
        try
        {
            return Context.GameServices?.Engine.GetMountState().ModsGone == true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ModLoaderException)
        {
            return false; // Inicio already says that the file of the game is damaged
        }
    }

    private void Publish(IReadOnlyList<ModRecord> mods)
    {
        Mods = mods;
        var packaged = mods.Where(m => m.Mounted).ToList();
        HasPackage = packaged.Count > 0;
        PackageSummary = !GameFound ? string.Empty
            : packaged.Count == 0 ? UsesDeletedMods() ? Lang.T("Quedan mods que borraste") : Lang.T("Sin mods puestos")
            : $"{packaged.Count} {(packaged.Count == 1 ? Lang.T("mod puesto") : Lang.T("mods puestos"))} · {ModItemViewModel.FormatSize(packaged.Sum(m => m.SizeBytes))}";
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

    /// <summary>The title in the menu, where a long one needs two lines.</summary>
    public virtual string NavTitle => Title;

    /// <summary>The section's pixel icon in Assets/Pixel/menu.</summary>
    public virtual string Sprite => string.Empty;

    /// <summary>Its colour and the place behind it.</summary>
    public virtual SectionLook Look => SectionLook.Plain;

    /// <summary>The page that is really working: this one, or the open tab of a page made of others («Reparar»).</summary>
    public virtual PageViewModel Active => this;

    /// <summary>Sound of the next result notice, instead of the usual one («paquete listo», «spray»…). Used once.</summary>
    protected UiSound? ResultSound { get; set; }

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
        var phase = p.Phase == "verificando" ? Lang.T("comprobando") : Lang.T("juntando");
        Status = Lang.F($"{working}: {phase} {p.Done / 1024d / 1024 / 1024:0.0} de {p.Total / 1024d / 1024 / 1024:0.0} GB · {p.Fraction * 100:0} %");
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

        State.Notify(text.TrimStart('✓', ' '), text.StartsWith('✓') ? ToastKind.Success : ToastKind.Info, ResultSound);
        ResultSound = null;
    }

    /// <summary>Runs an operation (its label in Spanish: it is what the log keeps), keeps the UI responsive and turns ModLoader errors into readable messages.</summary>
    protected async Task RunAsync(string label, Func<Task> action)
    {
        IsBusy = true;
        _inRun = true;
        State.RunningOperations++;
        var shown = Lang.Show(label);
        var working = shown + "…";
        Status = working;
        try
        {
            await action();
            // A result message set by the action becomes a toast; the "working…" text just goes away.
            if (Status == working)
            {
                Status = string.Empty;
            }
            else if (!Status.StartsWith(Lang.T("Cancelado"), StringComparison.Ordinal))
            {
                Toast(Status);
            }
        }
        catch (ModLoaderException ex) when (ex.Code == ErrorCode.Cancelled)
        {
            Status = Lang.T("Cancelado.");
        }
        catch (ModLoaderException ex)
        {
            Status = Lang.Show(ex.Message);
            Context.Log.Error("ui", label, ex);
            Dialogs.ShowError("EITOX", Lang.Show(ex.Message) + RollbackNote(ex));
        }
        catch (OperationCanceledException ex)
        {
            // A download or a Web API call that ran out of time (HttpClient reports it as a cancellation).
            Status = Lang.F($"{shown}: tardó demasiado.");
            Context.Log.Error("ui", label, ex);
            Dialogs.ShowError("EITOX", Lang.F($"{shown}: tardó demasiado. Revisa tu internet y prueba otra vez.") + RollbackNote(ex));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or HttpRequestException or InvalidDataException
            or System.Text.Json.JsonException or NotSupportedException or System.ComponentModel.Win32Exception)
        {
            // Disk, permissions, network, a damaged archive or JSON, an image the codecs cannot read, a program that will not start.
            Status = Lang.Show(ex.Message);
            Context.Log.Error("ui", label, ex);
            Dialogs.ShowError("EITOX", $"{shown}: {Describe(ex)}{RollbackNote(ex)}");
        }
        finally
        {
            State.RunningOperations--;
            IsBusy = State.RunningOperations > 0;
            Progress = null;
            ResultSound = null;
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
            Status = Lang.Show(ex.Message);
            Context.Log.Error("ui", ex.Message, ex);
            Dialogs.ShowError("EITOX", Lang.Show(ex.Message));
        }
    }

    /// <summary>The technical message plus, where it helps, what the user can do about it.</summary>
    protected static string Describe(Exception ex) => ex switch
    {
        InvalidDataException => Lang.F($"el archivo está dañado. {Lang.Show(ex.Message)}"),
        System.Text.Json.JsonException => Lang.F($"llegó un dato que no entendemos. {Lang.Show(ex.Message)}"),
        NotSupportedException => Lang.F($"ese tipo de archivo no sirve. {Lang.Show(ex.Message)}"),
        HttpRequestException => Lang.F($"no se pudo conectar. {Lang.Show(ex.Message)}"),
        UnauthorizedAccessException => Lang.F($"Windows no dejó abrir el archivo o la carpeta. {Lang.Show(ex.Message)}"),
        _ => Lang.Show(ex.Message),
    };

    /// <summary>When undoing the failed operation also failed (H-2), the error says so after the original one.</summary>
    protected static string RollbackNote(Exception ex) =>
        ex.Data["rollback"] is Exception r ? Environment.NewLine + Environment.NewLine + Lang.F($"Además, no se pudo deshacer: {Lang.Show(r.Message)}") : string.Empty;
}

public sealed partial class MainViewModel : ObservableObject
{
    public MainViewModel(AppState state)
    {
        State = state;
        Game = new GameViewModel(state);
        Library = new LibraryViewModel(state, () => Game.ChangePathCommand.ExecuteAsync(null));
        Packages = new PackagesViewModel(state, () => Current = Library);
        var scenes = new SceneChoice(state);
        Tools = new ToolsViewModel(state, scenes);
        Sprays = new SprayCreatorViewModel(state);
        Flashlight = new FlashlightViewModel(state);
        Crosshair = new CrosshairViewModel(state);
        Backgrounds = new BackgroundsViewModel(state);
        SteamLook = new SteamLookViewModel(state);
        // The Beta hides the technical log (still reachable from «Opinar» → «Abrir registros»).
        Repair = new RepairViewModel(state, Game, AppEdition.IsBeta ? null : new ActivityViewModel(state), () => Current = Library);
        Home = new HomeViewModel(state, this, scenes);
        Eito = new EitoViewModel(state, scenes);
        Feedback = new FeedbackViewModel(state);
        Rate = new RateViewModel(state);
        Settings = new SettingsViewModel(state, Game, scenes);
        NavPages = [Home, Library, Packages, Sprays, Flashlight, Crosshair, Backgrounds, SteamLook, Tools, Repair, Rate];
        Pages = [.. NavPages, Settings, Feedback, Eito];
        _current = Home;
        _railCollapsed = state.Context.Settings.RailCollapsed;
        State.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(AppState.IsRailTight))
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

    /// <summary>«L4D2 en Steam»: how the game looks in the library of the player.</summary>
    public SteamLookViewModel SteamLook { get; }
    public SprayCreatorViewModel Sprays { get; }

    /// <summary>«Linterna»: a picture in the light of the flashlight.</summary>
    public FlashlightViewModel Flashlight { get; }

    /// <summary>«Mira»: a crosshair with the shape the player wants.</summary>
    public CrosshairViewModel Crosshair { get; }

    /// <summary>«Menú del juego»: its background, opening picture, icons, song and sounds.</summary>
    public BackgroundsViewModel Backgrounds { get; }

    /// <summary>«Reparar»: the check-up, the safety copies with the trash, and the history.</summary>
    public RepairViewModel Repair { get; }
    public EitoViewModel Eito { get; }
    public FeedbackViewModel Feedback { get; }
    public RateViewModel Rate { get; }

    /// <summary>«Ajustes»: a small button at the foot of the rail (DU8, DU23).</summary>
    public SettingsViewModel Settings { get; }

    /// <summary>The sections of the rail; Ajustes, Opinar and Eito are small buttons at its foot.</summary>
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

    /// <summary>Done when the startup door has opened: dialogs wait for it instead of covering it.</summary>
    public Task Entrance { get; set; } = Task.CompletedTask;

    async partial void OnCurrentChanged(PageViewModel value) => await value.OnShownAsync();

    partial void OnCurrentChanged(PageViewModel? oldValue, PageViewModel newValue) => oldValue?.OnHidden();

    [RelayCommand]
    private void Navigate(PageViewModel page) => Current = page;

    /// <summary>The user's own choice for the rail; a narrow window folds it anyway (<see cref="AppState.IsRailTight"/>).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsRailNarrow))]
    private bool _railCollapsed;

    /// <summary>Icons only on the navigation rail.</summary>
    public bool IsRailNarrow => RailCollapsed || State.IsRailTight;

    [RelayCommand]
    private void ToggleRail() => RailCollapsed = !RailCollapsed;

    /// <summary>Remembered for the next time EITOX opens (saved with the window placement on close).</summary>
    partial void OnRailCollapsedChanged(bool value) => State.Context.Settings.RailCollapsed = value;

    [RelayCommand]
    private void DismissToast(ToastItem toast) => toast?.Dismiss();

    /// <summary>Opens «Autoexec» on a module («crosshair», «glows»…); null keeps the last one.</summary>
    public void OpenTools(string? moduleId)
    {
        Tools.Focus(moduleId);
        Current = Tools;
    }

    public void OpenRepair(RepairTab tab)
    {
        Repair.TabIndex = (int)tab;
        Current = Repair;
    }

    public async Task InitializeAsync()
    {
        IsLoading = true;
        _ = State.WatchGameAsync();
        _ = State.ReadSteamAsync();
        try
        {
            await State.ScanLibraryAsync();
            await State.FreeKeysAsync();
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

        // The door does not wait for the network: the Workshop titles arrive behind it.
        await State.CompleteLibraryAsync();
        await Entrance;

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
            Entries.Insert(0, Shown(e));
        }

        Context.Memory.EntryWritten += e => System.Windows.Application.Current?.Dispatcher.BeginInvoke(() =>
        {
            Entries.Insert(0, Shown(e));
            if (Entries.Count > 500)
            {
                Entries.RemoveAt(Entries.Count - 1);
            }
        });
    }

    /// <summary>The log is in Spanish whatever the language is: it is what the player sends when something fails.</summary>
    private static OperationLogEntry Shown(OperationLogEntry entry) => Lang.IsEnglish ? entry with { Operation = Lang.T(entry.Operation), Message = Lang.Show(entry.Message) } : entry;

    public override string Title => Lang.T("Historial");
    public override string Glyph => "";
    public ObservableCollection<OperationLogEntry> Entries { get; } = [];

    [RelayCommand]
    private void OpenLogFolder() => Guard(() => ExternalApps.OpenFolder(Context.Paths.Logs));
}
