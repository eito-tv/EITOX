using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModLoader.App.Infrastructure;
using ModLoader.App.Infrastructure.Scenes;
using ModLoader.Core;
using ModLoader.Services;
using ModLoader.Services.Sounds;

namespace ModLoader.App.ViewModels;

/// <summary>A section of «Ajustes»: its name and its 16×16 drawing.</summary>
public sealed record SettingsCategory(string Name, string Sprite)
{
    /// <summary>What a screen reader says.</summary>
    public override string ToString() => Name;
}

/// <summary>
/// «Ajustes» (DU23): categories on the left and their options on the right, like Steam, Discord or Vortex. Each change
/// is saved at once to settings.json. The game folder reuses the Juego page's commands, so both places stay the same.
/// </summary>
public sealed partial class SettingsViewModel : PageViewModel
{
    public SettingsViewModel(AppState state, GameViewModel game, SceneChoice scenes)
        : base(state)
    {
        Game = game;
        Scenes = scenes;
        var s = state.Context.Settings;
        // A hand-edited settings.json can hold any number: unknown values show the default.
        _languageIndex = Lang.Known(s.Language) == Lang.English ? 1 : 0;
        _afterLaunchIndex = (int)(Enum.IsDefined(s.AfterLaunch) ? s.AfterLaunch : AfterLaunch.Close);
        _motionIndex = Enum.IsDefined(s.Motion) ? (int)s.Motion : 0;
        _openIndex = s.OpenInWindow ? 1 : 0;
        _scaleIndex = Math.Max(0, AppSettings.UiScales.ToList().IndexOf(s.UiScaleOrDefault()));
        _fetchWorkshopDetails = s.FetchWorkshopDetails;
        _soundsOn = s.Sounds;
        _soundVolume = s.SoundVolumeOrDefault();
        _musicOn = s.Music;
        _musicVolume = s.MusicVolumeOrDefault();
        _modMusic = s.ModMusic;
        _musicInBackground = s.MusicInBackground;
        _repeatWelcome = s.RepeatWelcome;
    }

    public override string Title => Lang.T("Ajustes");
    public override string Sprite => "menu/ajustes";
    public override string Glyph => "";
    public override SectionLook Look => SectionLooks.Settings;

    public GameViewModel Game { get; }

    /// <summary>The background of «Inicio»: which one and when it changes.</summary>
    public SceneChoice Scenes { get; }

    public IReadOnlyList<SettingsCategory> Categories { get; } =
    [
        new(Lang.T("General"), "menu/ajustes"), new(Lang.T("Sonido"), "temas/sonido"), new(Lang.T("Juego"), "menu/juego"), new(Lang.T("Carpetas"), "menu/carpetas"), new(Lang.T("Pantalla"), "menu/pantalla"),
    ];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsGeneral), nameof(IsSound), nameof(IsGame), nameof(IsFolders), nameof(IsAccessibility))]
    private int _categoryIndex;

    public bool IsGeneral => CategoryIndex == 0;
    public bool IsSound => CategoryIndex == 1;
    public bool IsGame => CategoryIndex == 2;
    public bool IsFolders => CategoryIndex == 3;
    public bool IsAccessibility => CategoryIndex == 4;

    // ---------- General ----------

    /// <summary>Each one in its own language: whoever does not understand the other has to find theirs.</summary>
    public IReadOnlyList<string> LanguageOptions { get; } = ["Español", "English"];

    [ObservableProperty]
    private int _languageIndex;

    /// <summary>Another language was chosen and this EITOX still speaks the one it opened with.</summary>
    public bool IsLanguageWaiting => LanguageIndex == 1 != Lang.IsEnglish;

    partial void OnLanguageIndexChanged(int value)
    {
        if (value < 0)
        {
            return;
        }

        Context.Settings.Language = value == 1 ? Lang.English : Lang.Spanish;
        State.SaveSettings();
        OnPropertyChanged(nameof(IsLanguageWaiting));
        // Once the list has closed: a window opened from inside it would leave it hanging.
        _ = System.Windows.Application.Current?.Dispatcher.InvokeAsync(OfferRestart, System.Windows.Threading.DispatcherPriority.Background);
    }

    /// <summary>In both languages: whoever changes it by mistake, or cannot read this one, also understands it.</summary>
    private void OfferRestart()
    {
        if (IsLanguageWaiting && Dialogs.Confirm("Idioma · Language",
            "EITOX se verá en el idioma nuevo cuando lo vuelvas a abrir.\n\nEITOX will be in the new language when you open it again.", confirmText: "Reiniciar · Restart"))
        {
            RestartEitox();
        }
    }

    [RelayCommand]
    private void RestartEitox()
    {
        if (!State.IsIdle)
        {
            State.Notify(Lang.T("EITOX está terminando algo. Espera un momento y prueba otra vez."), ToastKind.Info);
            return;
        }

        (System.Windows.Application.Current as App)?.Restart();
    }

    public IReadOnlyList<string> AfterLaunchOptions { get; } = [Lang.T("Dejar EITOX abierto"), Lang.T("Minimizar EITOX"), Lang.T("Cerrar EITOX")];

    [ObservableProperty]
    private int _afterLaunchIndex;

    partial void OnAfterLaunchIndexChanged(int value)
    {
        if (value < 0)
        {
            return;
        }

        State.SetAfterLaunch((AfterLaunch)value);
    }

    /// <summary>Everything of this page as the first time. The folder of the game stays: without it EITOX may not find the game.</summary>
    [RelayCommand]
    private void Reset()
    {
        if (!Dialogs.Confirm(Lang.T("Ajustes como vienen"), Lang.T("El sonido, la pantalla y lo demás de esta página vuelven a como estaban la primera vez.\n\nTus mods, tus diseños y tu juego no se tocan."), confirmText: Lang.T("Restablecer")))
        {
            return;
        }

        var first = new AppSettings();
        AfterLaunchIndex = (int)first.AfterLaunch;
        FetchWorkshopDetails = first.FetchWorkshopDetails;
        (SoundsOn, SoundVolume) = (first.Sounds, first.SoundVolume);
        (MusicOn, MusicVolume, ModMusic, MusicInBackground, RepeatWelcome) = (first.Music, first.MusicVolume, first.ModMusic, first.MusicInBackground, first.RepeatWelcome);
        ScaleIndex = AppSettings.UiScales.ToList().IndexOf(first.UiScaleOrDefault());
        MotionIndex = (int)first.Motion;
        OpenIndex = first.OpenInWindow ? 1 : 0;
        (State.HideSprays, State.HideFlashlights, State.ShowMark) = (first.HideSprays, first.HideFlashlights, !first.HideMark);
        Scenes.RestoreCommand.Execute(null);
        State.Notify(Lang.T("Tus ajustes están como la primera vez."), ToastKind.Success);
    }

    // ---------- Sonido ----------

    /// <summary>The game's own sounds in EITOX. Also the small speaker at the foot of the menu.</summary>
    [ObservableProperty]
    private bool _soundsOn;

    partial void OnSoundsOnChanged(bool value)
    {
        Context.Settings.Sounds = value;
        State.SaveSettings();
        State.PlaySound(UiSound.Success);
    }

    /// <summary>0–100.</summary>
    [ObservableProperty]
    private int _soundVolume;

    partial void OnSoundVolumeChanged(int value)
    {
        Context.Settings.SoundVolume = value;
        State.SaveSettings();
    }

    [RelayCommand]
    private void TrySound() => State.PlaySound(UiSound.PackageReady);

    public MusicPlayer Player => MusicPlayer.Current;

    /// <summary>The music of the game behind EITOX. Also the small note at the foot of the menu.</summary>
    [ObservableProperty]
    private bool _musicOn;

    partial void OnMusicOnChanged(bool value)
    {
        Context.Settings.Music = value;
        State.SaveSettings();
        Player.Update();
    }

    /// <summary>0–100.</summary>
    [ObservableProperty]
    private int _musicVolume;

    partial void OnMusicVolumeChanged(int value)
    {
        Context.Settings.MusicVolume = value;
        State.SaveSettings();
        Player.Update();
    }

    /// <summary>The music a mod puts in the menu, instead of the original one.</summary>
    [ObservableProperty]
    private bool _modMusic;

    partial void OnModMusicChanged(bool value)
    {
        Context.Settings.ModMusic = value;
        State.SaveSettings();
        Player.Reload();
    }

    /// <summary>It goes on with EITOX minimized or behind another window, until EITOX closes.</summary>
    [ObservableProperty]
    private bool _musicInBackground;

    partial void OnMusicInBackgroundChanged(bool value)
    {
        Context.Settings.MusicInBackground = value;
        State.SaveSettings();
        Player.Update();
    }

    /// <summary>«Pray for Death» over and over, instead of twice before the songs of the menu.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSkipSong))]
    private bool _repeatWelcome;

    partial void OnRepeatWelcomeChanged(bool value)
    {
        Context.Settings.RepeatWelcome = value;
        State.SaveSettings();
        Player.RepeatWelcome();
    }

    /// <summary>«Otra canción» makes no sense while one repeats.</summary>
    public bool CanSkipSong => !RepeatWelcome;

    [RelayCommand]
    private void NextSong() => Player.Another();

    // ---------- Juego ----------

    [ObservableProperty]
    private bool _fetchWorkshopDetails;

    partial void OnFetchWorkshopDetailsChanged(bool value)
    {
        Context.Settings.FetchWorkshopDetails = value;
        State.SaveSettings();
    }

    // ---------- Carpetas ----------

    public string DataFolder => PathDisplay.Exact(Context.Paths.Root);
    public string LogsFolder => PathDisplay.Exact(Context.Paths.Logs);
    public string BackupsFolder => PathDisplay.Exact(Context.Paths.Backups);

    public string ModsFolder => Context.GameServices is { } game ? PathDisplay.Exact(game.Game.AddonsDir) : NoGame;
    public string SpraysFolder => Context.GameServices is { } game ? PathDisplay.Exact(game.Sprays.CustomDir) : NoGame;

    private static string NoGame => Lang.T("Primero dinos dónde está el juego.");

    [RelayCommand]
    private void OpenFolder(string which) => Guard(() => ExternalApps.OpenFolder(which switch
    {
        "mods" => Context.RequireGame().Game.AddonsDir,
        "sprays" => Context.RequireGame().Sprays.CustomDir,
        "logs" => Context.Paths.Logs,
        "backups" => Context.Paths.Backups,
        _ => Context.Paths.Root,
    }));

    // ---------- Pantalla ----------

    public IReadOnlyList<string> OpenOptions { get; } = [Lang.T("En pantalla completa"), Lang.T("En una ventana")];

    [ObservableProperty]
    private int _openIndex;

    /// <summary>Seen at once, and like that every time EITOX opens.</summary>
    partial void OnOpenIndexChanged(int value)
    {
        if (value < 0)
        {
            return;
        }

        Context.Settings.OpenInWindow = value == 1;
        State.SaveSettings();
        if (System.Windows.Application.Current?.MainWindow is { } window)
        {
            window.WindowState = value == 1 ? System.Windows.WindowState.Normal : System.Windows.WindowState.Maximized;
        }
    }

    public IReadOnlyList<string> ScaleOptions { get; } = [.. AppSettings.UiScales.Select(s => $"{s * 100:0} %")];

    [ObservableProperty]
    private int _scaleIndex;

    partial void OnScaleIndexChanged(int value)
    {
        if (value < 0 || value >= AppSettings.UiScales.Count)
        {
            return;
        }

        Context.Settings.UiScale = AppSettings.UiScales[value];
        UiPrefs.Current.Apply(Context.Settings);
        State.SaveSettings();
    }

    public IReadOnlyList<string> MotionOptions { get; } = [Lang.T("Como en Windows"), Lang.T("Menos animaciones"), Lang.T("Todas las animaciones")];

    [ObservableProperty]
    private int _motionIndex;

    partial void OnMotionIndexChanged(int value)
    {
        if (value < 0)
        {
            return;
        }

        Context.Settings.Motion = (MotionPreference)value;
        Context.Settings.MotionAsked = true;
        UiPrefs.Current.Apply(Context.Settings);
        State.SaveSettings();
    }

    /// <summary>The answer to the question of the startup door (<see cref="AppSettings.ShouldAskMotion"/>).</summary>
    public void AnswerMotion(bool animate)
    {
        Context.Settings.AnswerMotion(animate);
        State.SaveSettings();
        MotionIndex = (int)Context.Settings.Motion; // a new value is applied at once
    }

    /// <summary>The game folder text comes from the Juego page, which reads it off the UI thread.</summary>
    public override Task OnShownAsync()
    {
        OnPropertyChanged(nameof(ModsFolder));
        OnPropertyChanged(nameof(SpraysFolder));
        return Game.RefreshCommand.ExecuteAsync(null);
    }
}
