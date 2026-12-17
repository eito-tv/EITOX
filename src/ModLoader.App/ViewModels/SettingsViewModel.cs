using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModLoader.App.Infrastructure;
using ModLoader.Services;

namespace ModLoader.App.ViewModels;

/// <summary>
/// «Configuración» (DU23): categories on the left and their options on the right, like Steam, Discord or Vortex. Each change
/// is saved at once to settings.json. The game folder reuses the Juego page's commands, so both places stay the same.
/// </summary>
public sealed partial class SettingsViewModel : PageViewModel
{
    public SettingsViewModel(AppState state, GameViewModel game)
        : base(state)
    {
        Game = game;
        var s = state.Context.Settings;
        // A hand-edited settings.json can hold any number: unknown values show the default.
        _afterLaunchIndex = Enum.IsDefined(s.AfterLaunch) ? (int)s.AfterLaunch : 0;
        _motionIndex = Enum.IsDefined(s.Motion) ? (int)s.Motion : 0;
        _scaleIndex = Math.Max(0, AppSettings.UiScales.ToList().IndexOf(s.UiScaleOrDefault()));
        _fetchWorkshopDetails = s.FetchWorkshopDetails;
    }

    public override string Title => "Configuración";
    public override string Glyph => "";

    public GameViewModel Game { get; }

    public IReadOnlyList<string> Categories { get; } = ["General", "Juego", "Carpetas", "Accesibilidad"];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsGeneral), nameof(IsGame), nameof(IsFolders), nameof(IsAccessibility))]
    private int _categoryIndex;

    public bool IsGeneral => CategoryIndex == 0;
    public bool IsGame => CategoryIndex == 1;
    public bool IsFolders => CategoryIndex == 2;
    public bool IsAccessibility => CategoryIndex == 3;

    // ---------- General ----------

    public IReadOnlyList<string> AfterLaunchOptions { get; } = ["Dejar EITOX abierto", "Minimizar EITOX", "Cerrar EITOX"];

    [ObservableProperty]
    private int _afterLaunchIndex;

    partial void OnAfterLaunchIndexChanged(int value)
    {
        if (value < 0)
        {
            return;
        }

        Context.Settings.AfterLaunch = (AfterLaunch)value;
        State.SaveSettings();
    }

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

    [RelayCommand]
    private void OpenFolder(string which) => Guard(() => ExternalApps.OpenFolder(which switch
    {
        "logs" => Context.Paths.Logs,
        "backups" => Context.Paths.Backups,
        _ => Context.Paths.Root,
    }));

    // ---------- Accesibilidad ----------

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

    public IReadOnlyList<string> MotionOptions { get; } = ["Como en Windows", "Menos animaciones", "Todas las animaciones"];

    [ObservableProperty]
    private int _motionIndex;

    partial void OnMotionIndexChanged(int value)
    {
        if (value < 0)
        {
            return;
        }

        Context.Settings.Motion = (MotionPreference)value;
        UiPrefs.Current.Apply(Context.Settings);
        State.SaveSettings();
    }

    /// <summary>The game folder text comes from the Juego page, which reads it off the UI thread.</summary>
    public override Task OnShownAsync() => Game.RefreshCommand.ExecuteAsync(null);
}
