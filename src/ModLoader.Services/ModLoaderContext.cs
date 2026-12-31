using System.Text.Json;
using System.Text.Json.Serialization;
using ModLoader.Backgrounds;
using ModLoader.Backup;
using ModLoader.Config;
using ModLoader.Core;
using ModLoader.Diagnostics;
using ModLoader.Install;
using ModLoader.Library;
using ModLoader.Logging;
using ModLoader.Modpacks;
using ModLoader.Services.Crosshair;
using ModLoader.Services.Flashlight;
using ModLoader.Services.Opening;
using ModLoader.Services.MenuArt;
using ModLoader.Services.SteamLook;
using ModLoader.Sprays;
using ModLoader.Steam;

namespace ModLoader.Services;

/// <summary>Size and place of the main window when it does not fill the screen (only if that place is still on a screen).</summary>
public sealed record WindowPlacement(double Left, double Top, double Width, double Height);

public sealed class AppSettings
{
    public string? CustomGamePath { get; set; }

    /// <summary>«es» or «en» (<see cref="Lang.Known"/>). It is read when EITOX starts: changing it asks to open it again.</summary>
    public string Language { get; set; } = Lang.Spanish;

    /// <summary>The last choice of the installer that was already followed (<see cref="LanguageChoice"/>).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? LanguageFromSetup { get; set; }

    public bool FetchWorkshopDetails { get; set; } = true;

    /// <summary>Beta version whose welcome note was already shown (it appears once per beta version).</summary>
    public string? BetaWelcomeVersion { get; set; }

    public WindowPlacement? Window { get; set; }

    /// <summary>EITOX opens in a window. Otherwise it always fills the screen (the taskbar stays), whatever it was when it closed.</summary>
    public bool OpenInWindow { get; set; }

    /// <summary>When the pictures of Steam were last changed: until Steam starts again they may not be seen.</summary>
    public DateTimeOffset? SteamArtChanged { get; set; }

    // ---------- Configuración ----------

    /// <summary>What EITOX does once «Jugar» has started the game.</summary>
    public AfterLaunch AfterLaunch { get; set; } = AfterLaunch.Close;

    /// <summary>«Jugar» goes straight to the menu, without the video of the beginning.</summary>
    public bool SkipIntro { get; set; }

    /// <summary>Size of the whole interface (1 = 100 %). Read through <see cref="UiScaleOrDefault"/>: the file can be edited by hand.</summary>
    public double UiScale { get; set; } = 1;

    public MotionPreference Motion { get; set; } = MotionPreference.FollowWindows;

    /// <summary>The player already said whether EITOX moves (at the door or in Ajustes): it is not asked again.</summary>
    public bool MotionAsked { get; set; }

    /// <summary>
    /// Windows has its animations off and EITOX follows it. Many turn them off for speed, not because they do not want to see
    /// any, so it is asked once.
    /// </summary>
    public bool ShouldAskMotion(bool windowsAnimates) => Motion == MotionPreference.FollowWindows && !windowsAnimates && !MotionAsked;

    public void AnswerMotion(bool animate)
    {
        Motion = animate ? MotionPreference.Full : MotionPreference.FollowWindows;
        MotionAsked = true;
    }

    /// <summary>Sounds of the interface, played from the player's own Left 4 Dead 2 (see <see cref="ModLoader.Services.Sounds.GameSounds"/>).</summary>
    public bool Sounds { get; set; } = true;

    /// <summary>0–100. Read through <see cref="SoundVolumeOrDefault"/>: the file can be edited by hand.</summary>
    public int SoundVolume { get; set; } = DefaultSoundVolume;

    private const int DefaultSoundVolume = 50;

    public int SoundVolumeOrDefault() => SoundVolume is >= 0 and <= 100 ? SoundVolume : DefaultSoundVolume;

    /// <summary>Music of the player's own game behind EITOX (<see cref="Sounds.MenuMusic"/>).</summary>
    public bool Music { get; set; } = true;

    /// <summary>0–100. Read through <see cref="MusicVolumeOrDefault"/>: the file can be edited by hand.</summary>
    public int MusicVolume { get; set; } = DefaultMusicVolume;

    private const int DefaultMusicVolume = 40;

    public int MusicVolumeOrDefault() => MusicVolume is >= 0 and <= 100 ? MusicVolume : DefaultMusicVolume;

    /// <summary>The songs a mod that is on puts in the menu, instead of the original ones.</summary>
    public bool ModMusic { get; set; }

    /// <summary>The music goes on with EITOX minimized or behind another window (never with the game open).</summary>
    public bool MusicInBackground { get; set; }

    /// <summary>The music of the safe room (<see cref="Sounds.MenuMusic.Welcome"/>) over and over, instead of twice before the others.</summary>
    public bool RepeatWelcome { get; set; }

    /// <summary>The scene of the home page the player keeps; null lets it change by itself.</summary>
    public string? HomeScene { get; set; }

    /// <summary>The scene EITOX opens with when they change by themselves; null, the first of all (<see cref="Home.SceneOrder"/>).</summary>
    public string? FirstScene { get; set; }

    /// <summary>Seconds in each scene of the home page before it goes to another; 0, only another one each time EITOX opens.</summary>
    public int SceneSeconds { get; set; } = DefaultSceneSeconds;

    private const int DefaultSceneSeconds = 30;

    /// <summary>What the home page offers; anything else in the file falls back to the default.</summary>
    public static readonly IReadOnlyList<int> SceneTimes = [30, 60, 180, 600, 0];

    public int SceneSecondsOrDefault() => SceneTimes.Contains(SceneSeconds) ? SceneSeconds : DefaultSceneSeconds;

    /// <summary>What the 0.6.0 wrote instead of <see cref="SceneSeconds"/>. Only read (<see cref="Update"/>).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? SceneMinutes { get; set; }

    /// <summary>
    /// Brings the settings of an earlier version to this one. Its pace, 3 minutes, was the default, and 1 the fastest:
    /// both go to the fastest there is now. The other two were chosen, so they stay.
    /// </summary>
    internal AppSettings Update()
    {
        if (SceneMinutes is { } minutes)
        {
            SceneSeconds = minutes is 0 or 10 ? minutes * 60 : DefaultSceneSeconds;
            SceneMinutes = null;
        }

        return this;
    }

    /// <summary>The last one shown, for when each time EITOX opens it is the next.</summary>
    public string? LastScene { get; set; }

    /// <summary>The sprays are covered: many players carry pictures that are not for every eye.</summary>
    public bool HideSprays { get; set; }

    /// <summary>The same for the flashlights; in the game they are still seen.</summary>
    public bool HideFlashlights { get; set; }

    /// <summary>The player took the logo of EITO off what they make. Once off, it stays off.</summary>
    public bool HideMark { get; set; }

    /// <summary>«Autoexec» opens with every option instead of the simple questions.</summary>
    public bool AllToolOptions { get; set; }

    /// <summary>The navigation rail folded by the user (a narrow window folds it anyway).</summary>
    public bool RailCollapsed { get; set; }

    /// <summary>Biblioteca: cards (true) or list, and the sort order (a <c>LibrarySort</c> value).</summary>
    public bool LibraryGrid { get; set; } = true;

    public int LibrarySort { get; set; }

    /// <summary>The scales Configuración offers; anything else in the file falls back to 100 %.</summary>
    public static readonly IReadOnlyList<double> UiScales = [1, 1.1, 1.25, 1.5];

    public double UiScaleOrDefault() => UiScales.Contains(UiScale) ? UiScale : 1;
}

public enum AfterLaunch
{
    StayOpen,
    Minimize,
    Close,
}

public enum MotionPreference
{
    /// <summary>Animations follow Windows (Accesibilidad › Efectos de animación).</summary>
    FollowWindows,
    Reduced,
    Full,
}

public sealed class SettingsStore(AppDataPaths paths, IOperationLog? log = null)
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    private bool _unreadable;

    private string File_ => Path.Combine(paths.Config, "settings.json");

    /// <summary>Copy kept aside when settings.json was damaged (the settings started from scratch), or null.</summary>
    public string? DamagedCopy { get; private set; }

    /// <summary>
    /// The saved settings, or the defaults when there are none. A damaged file is kept aside and reported (the custom game
    /// path is the setting that matters); a file that cannot be read right now (locked, no permission) gives the defaults
    /// for this run and blocks <see cref="Save"/>, so the real file is never replaced by defaults.
    /// </summary>
    public AppSettings Load()
    {
        try
        {
            return File.Exists(File_) ? JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(File_), Json)?.Update() ?? new AppSettings() : new AppSettings();
        }
        catch (JsonException ex)
        {
            DamagedCopy = AtomicFile.KeepDamagedCopy(File_);
            log?.Warn("ajustes", $"settings.json está dañado: se empieza con los ajustes por defecto (si tenías una carpeta del juego personalizada, vuelve a elegirla). Copia en {DamagedCopy}. {ex.Message}");
            return new AppSettings();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _unreadable = true;
            log?.Warn("ajustes", $"No se pudo leer settings.json ({ex.Message}): se usan los ajustes por defecto esta vez y no se guardará nada encima.");
            return new AppSettings();
        }
    }

    public void Save(AppSettings settings)
    {
        if (_unreadable)
        {
            throw new ModLoaderException(ErrorCode.Unknown, "Los ajustes no se pudieron leer al abrir EITOX, así que no se guardan para no perder los anteriores. Cierra y vuelve a abrir EITOX.");
        }

        AtomicFile.WriteAllText(File_, JsonSerializer.Serialize(settings, Json));
    }
}

/// <summary>Services that only exist once a game installation is known.</summary>
public sealed class GameServices
{
    internal GameServices(ModLoaderContext ctx, GameInstallation game)
    {
        Game = game;
        Engine = new InstallEngine(game, ctx.Journal, ctx.Backups, ctx.Trash, ctx.Ownership, ctx.Monitor, ctx.Log);
        Activator = new ProfileActivator(Engine, ctx.Paths, ctx.Log);
        Packages = new ModPackageService(ctx.Profiles, Engine, ctx.Paths, ctx.Log);
        Autoexec = new ModLoader.Config.Autoexec.AutoexecService(game, ctx.Paths, ctx.Journal, ctx.Backups, ctx.Log);
        Config = new ConfigManager(game, ctx.Paths, ctx.Journal, ctx.Log, Autoexec);
        InfectedVision = new InfectedVisionManager(game, ctx.Journal, ctx.Log);
        Sprays = new SprayInstaller(game, ctx.Paths, ctx.Journal, ctx.Trash, ctx.Log);
        SpraySelection = new SpraySelection(game, Config);
        Diagnostics = new DiagnosticsService(game, Engine, ctx.Journal, ctx.Backups, ctx.Scanner, ctx.Monitor, ctx.Log, ctx.LibraryStore);
        Backgrounds = new MenuBackgroundService(game, ctx.Paths, ctx.Backups, ctx.Monitor.IsGameRunning, ctx.Log);
        MenuIcons = new MenuIconService(game, ctx.Paths, ctx.Journal, ctx.Monitor.IsGameRunning, ctx.Log);
        MenuLook = new MenuLookService(game, ctx.Paths, ctx.Journal, ctx.Monitor.IsGameRunning, ctx.Log);
        Flashlight = new FlashlightService(game, Engine, ctx.Journal, () => ctx.ScanLibraryAsync(), ctx.Log);
        Crosshair = new CrosshairService(game, Engine, ctx.Journal, () => ctx.ScanLibraryAsync(), Autoexec, ctx.Log);
        Opening = new OpeningService(game, Engine, ctx.Journal, () => ctx.ScanLibraryAsync(), ctx.Log);
        FreshStart = new FreshStart(this, ctx.Log);
    }

    public GameInstallation Game { get; }
    public InstallEngine Engine { get; }
    public ProfileActivator Activator { get; }

    /// <summary>«Paquetes de mods»: saved Versus packages, activated through <see cref="Engine"/>.</summary>
    public ModPackageService Packages { get; }

    public ConfigManager Config { get; }

    /// <summary>Herramientas: the autoexec managed module by module.</summary>
    public ModLoader.Config.Autoexec.AutoexecService Autoexec { get; }

    /// <summary>Herramientas → «Visión de infectado» (game files, not the autoexec).</summary>
    public InfectedVisionManager InfectedVision { get; }
    public SprayInstaller Sprays { get; }

    /// <summary>Which of them is the player's spray (<c>cl_logofile</c> in autoexec.cfg).</summary>
    public SpraySelection SpraySelection { get; }

    public DiagnosticsService Diagnostics { get; }

    /// <summary>Fondos: the background of the game's menus (left4dead2\media\l4d2_background01-05.bik).</summary>
    public MenuBackgroundService Backgrounds { get; }

    /// <summary>«Menú principal › Íconos»: the player's own icons for the game modes (an addon of EITOX's own).</summary>
    public MenuIconService MenuIcons { get; }

    /// <summary>«Menú del juego»: the song and the sounds of the menu (another addon of EITOX's own).</summary>
    public MenuLookService MenuLook { get; }

    /// <summary>«Linterna»: which flashlight the game has and putting another one into the package.</summary>
    public FlashlightService Flashlight { get; }

    /// <summary>«Mira»: the same with the crosshair.</summary>
    public CrosshairService Crosshair { get; }

    /// <summary>«Menú del juego › Al abrir»: the picture of when the game opens, inside the package.</summary>
    public OpeningService Opening { get; }

    /// <summary>«Reparar › Volver al juego original».</summary>
    public FreshStart FreshStart { get; }
}

/// <summary>
/// Composition root shared by the WPF app and the CLI. The UI talks to this facade only, never to file formats directly.
/// </summary>
public sealed class ModLoaderContext : IDisposable
{
    private readonly HttpClient _http;
    private readonly bool _ownsHttp;

    private ModLoaderContext(AppDataPaths paths, ISteamRegistry registry, IGameProcessMonitor monitor, HttpClient? http)
    {
        Paths = paths;
        Memory = new MemoryOperationLog();
        Log = new CompositeOperationLog(new JsonlOperationLog(paths.Logs), Memory);
        SettingsStore = new SettingsStore(paths, Log);
        Settings = SettingsStore.Load();
        Steam = new SteamLocator(registry);
        Monitor = monitor;
        Trash = new TrashBin(paths, Log);
        Backups = new BackupStore(paths, Log, Trash);
        Journal = new TransactionJournal(paths, Backups, Trash, Log);
        Ownership = new OwnershipRegistry(paths, Log);
        LibraryStore = new LibraryStore(paths, Log);
        Scanner = new LibraryScanner(paths, Log);
        Profiles = new ProfileStore(paths, Log);
        Flashlights = new FlashlightStore(paths, Trash, Log);
        Crosshairs = new CrosshairStore(paths, Trash, Log);
        SteamArts = new SteamArtStore(paths, Trash, Log);
        MenuArts = new MenuArtStore(paths, Trash, Log);
        SteamArt = new SteamArtService(Steam, paths, Journal, Log);
        SteamClient = new SteamClient(Steam);
        SteamIntro = new SteamIntro(Steam, SteamClient, paths, Log);
        _ownsHttp = http is null;
        _http = http ?? CreateHttp();
        Workshop = new WorkshopClient(_http, paths, Log);
        Downloader = new WorkshopDownloader(_http, paths, Log);
        RadTools = new RadVideoTools(paths, _http, Log);
        LocateGame();
    }

    public static ModLoaderContext Create(AppDataPaths? paths = null, ISteamRegistry? registry = null, IGameProcessMonitor? monitor = null, HttpClient? http = null) =>
        new(paths ?? AppDataPaths.Default(), registry ?? new WindowsSteamRegistry(), monitor ?? new GameProcessMonitor(), http);

    public AppDataPaths Paths { get; }
    public IOperationLog Log { get; }
    public MemoryOperationLog Memory { get; }
    public SettingsStore SettingsStore { get; }
    public AppSettings Settings { get; }
    public SteamLocator Steam { get; }
    public IGameProcessMonitor Monitor { get; }
    public TrashBin Trash { get; }
    public BackupStore Backups { get; }
    public TransactionJournal Journal { get; }
    public OwnershipRegistry Ownership { get; }
    public LibraryStore LibraryStore { get; }
    public LibraryScanner Scanner { get; }
    public ProfileStore Profiles { get; }

    /// <summary>«Mis linternas»: the ones the player made.</summary>
    public FlashlightStore Flashlights { get; }

    /// <summary>«Mis miras»: the ones made here.</summary>
    public CrosshairStore Crosshairs { get; }

    /// <summary>What the player made for each picture of the game in Steam.</summary>
    public SteamArtStore SteamArts { get; }
    public MenuArtStore MenuArts { get; }

    /// <summary>Those pictures, in the player's Steam.</summary>
    public SteamArtService SteamArt { get; }

    public SteamClient SteamClient { get; }
    public SteamIntro SteamIntro { get; }
    public WorkshopClient Workshop { get; }
    public WorkshopDownloader Downloader { get; }

    /// <summary>The Bink compressor for Fondos, downloaded the first time it is needed.</summary>
    public RadVideoTools RadTools { get; }

    /// <summary>The stars of EITOX on GitHub, for «Califica nuestra app». Only asked when the player opens that page.</summary>
    public Task<ProjectStars> CountStarsAsync(CancellationToken cancellationToken = default) => ProjectStars.CountAsync(_http, ProjectStars.Project, cancellationToken);

    public GameServices? GameServices { get; private set; }

    public GameServices RequireGame() =>
        GameServices ?? throw new ModLoaderException(ErrorCode.NotFound, "No se ha encontrado Left 4 Dead 2. Indica su carpeta en Ajustes.");

    /// <summary>Re-detects the game (custom path first) and rebuilds game-bound services.</summary>
    public GameInstallation? LocateGame()
    {
        var game = new GameLocator(Steam).Locate(Settings.CustomGamePath);
        GameServices = game is null ? null : new GameServices(this, game);
        return game;
    }

    public void SetCustomGamePath(string? path)
    {
        if (path is not null && !GameInstallation.IsValidRoot(path))
        {
            throw new ModLoaderException(ErrorCode.NotFound, "La carpeta no contiene left4dead2\\gameinfo.txt.");
        }

        Settings.CustomGamePath = path;
        SettingsStore.Save(Settings);
        LocateGame();
    }

    public IReadOnlyList<ulong> SubscribedIds()
    {
        var root = Steam.FindSteamRoot();
        return root is null ? [] : [.. WorkshopSubscriptions.Load(root).Select(s => s.PublishedFileId)];
    }

    /// <summary>Scans the library and, when allowed, enriches Workshop items with official metadata (best effort).</summary>
    public async Task<IReadOnlyList<ModRecord>> LoadLibraryAsync(CancellationToken cancellationToken = default)
    {
        var mods = await ScanLibraryAsync(null, cancellationToken).ConfigureAwait(false);
        return await EnrichWithWorkshopAsync(mods, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>The local part only: files, VPK contents, classification and package state. No network.</summary>
    public async Task<IReadOnlyList<ModRecord>> ScanLibraryAsync(IProgress<ScanProgress>? progress = null, CancellationToken cancellationToken = default)
    {
        var services = RequireGame();
        return await Task.Run(() => MarkMounted(services, Scanner.Scan(services.Game, SubscribedIds(), progress, cancellationToken)), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Adds the official Workshop titles, descriptions and dates (best effort: without network, or past the time limit, the
    /// same records come back unchanged). The interface shows the local scan first and calls this afterwards (A10).
    /// </summary>
    public async Task<IReadOnlyList<ModRecord>> EnrichWithWorkshopAsync(IReadOnlyList<ModRecord> mods, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(mods);
        if (!Settings.FetchWorkshopDetails)
        {
            return mods;
        }

        var ids = mods.Where(m => m.WorkshopId is not null).Select(m => m.WorkshopId!.Value).ToList();
        if (ids.Count == 0)
        {
            return mods;
        }

        try
        {
            var details = (await Workshop.GetDetailsAsync(ids, cancellationToken).ConfigureAwait(false)).ToDictionary(d => d.Id);
            return [.. mods.Select(m => m.WorkshopId is { } id && details.TryGetValue(id, out var d) ? m with { Workshop = d } : m)];
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or ModLoaderException)
        {
            Log.Warn("workshop", $"Sin datos de la Web API de Steam; se usan solo datos locales. {ex.Message}");
            return mods;
        }
        catch (OperationCanceledException)
        {
            Log.Warn("workshop", "La Web API de Steam tardó demasiado; se usan solo datos locales.");
            return mods;
        }
    }

    /// <summary>Flags the mods served by the Versus load path (mods/pak01_dir.vpk), so the library shows them as active.</summary>
    private IReadOnlyList<ModRecord> MarkMounted(GameServices services, IReadOnlyList<ModRecord> mods)
    {
        mods = MarkLocalCopies(mods);
        try
        {
            var state = services.Engine.GetMountState();
            if (!state.IsMounted)
            {
                return mods;
            }

            var mounted = state.ModIds.ToHashSet(StringComparer.Ordinal);
            return [.. mods.Select(m => mounted.Contains(m.Id) ? m with { Mounted = true } : m)];
        }
        catch (Exception ex) when (ex is ModLoaderException or IOException)
        {
            Log.Warn("library", $"No se pudo leer el estado de la ruta de carga: {ex.Message}");
            return mods;
        }
    }

    private IReadOnlyList<ModRecord> MarkLocalCopies(IReadOnlyList<ModRecord> mods) => InstallEngine.LinkLocalCopies(mods, Ownership.LocalCopies);

    public void Dispose()
    {
        if (_ownsHttp)
        {
            _http.Dispose();
        }
    }

    private static HttpClient CreateHttp()
    {
        var http = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
        // Version from Directory.Build.props (H-15), so the User-Agent never falls behind the release (H-13). No repository link: it is private.
        http.DefaultRequestHeaders.UserAgent.ParseAdd($"EITOX/{typeof(ModLoaderContext).Assembly.GetName().Version!.ToString(3)}");
        return http;
    }
}
