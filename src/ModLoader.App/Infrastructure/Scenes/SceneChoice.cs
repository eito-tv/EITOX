using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModLoader.App.ViewModels;
using ModLoader.Core;
using ModLoader.Services;
using ModLoader.Services.Home;

namespace ModLoader.App.Infrastructure.Scenes;

/// <summary>When the scene of the home page changes. <paramref name="Seconds"/> as in <see cref="AppSettings.SceneSeconds"/>; null, never.</summary>
public sealed record ScenePace(string Name, string Summary, int? Seconds)
{
    /// <summary>What a closed list and a screen reader show.</summary>
    public override string ToString() => Name;
}

/// <summary>
/// The scene behind the home page and its music. The player says with which one EITOX opens and when it goes to the next
/// (<see cref="SceneOrder"/>): after some time, each time EITOX opens or never. The music goes at its own pace: the song that
/// sounds is not cut. It keeps the scene in memory, so the home page comes back with its picture.
/// </summary>
public sealed partial class SceneChoice : ObservableObject
{
    private readonly AppState _state;
    private readonly DispatcherTimer _time = new(DispatcherPriority.Background);
    private bool _byItself;

    public SceneChoice(AppState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        _state = state;
        var settings = state.Context.Settings;
        _pace = Paces.First(p => settings.HomeScene is not null ? p.Seconds is null : p.Seconds == settings.SceneSecondsOrDefault());
        _scene = LivingScenes.Get(SceneOrder.Opening(settings, LivingScenes.Ids));
        settings.LastScene = _scene.Id; // written when the window closes, with its position
        Task.Run(_scene.Load);
        MusicPlayer.Current.Follow(_scene.Song, now: true);
        _time.Tick += (_, _) =>
        {
            if (!PixelClock.Paused && !IsChoosing)
            {
                _byItself = true;
                Scene = Step(1);
                _byItself = false;
            }
        };
        Wait();
    }

    public static IReadOnlyList<ScenePace> Paces { get; } =
    [
        .. AppSettings.SceneTimes.Select(s => s switch
        {
            0 => new ScenePace(Lang.T("Cada vez que abro EITOX"), Lang.T("Cambia al abrir"), 0),
            < 60 => new ScenePace(Lang.F($"Cada {s} segundos"), Lang.F($"Cambia cada {s} s"), s),
            60 => new ScenePace(Lang.T("Cada minuto"), Lang.T("Cambia cada minuto"), s),
            _ => new ScenePace(Lang.F($"Cada {s / 60} minutos"), Lang.F($"Cambia cada {s / 60} min"), s),
        }),
        new(Lang.T("Nunca: que se quede este"), Lang.T("Se queda este"), null),
    ];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Chosen), nameof(IsAsItComes))]
    private LivingScene _scene;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Chosen), nameof(ChosenMeans), nameof(IsAsItComes))]
    private ScenePace _pace;

    /// <summary>
    /// The one marked in Ajustes: the first of all while they change by themselves and, if not, the one on screen. Choosing
    /// another shows it at once.
    /// </summary>
    public LivingScene? Chosen
    {
        get => Pace.Seconds is > 0 ? LivingScenes.Get(_state.Context.Settings.FirstScene) : Scene;
        set
        {
            if (value is null || (value == Chosen && value == Scene))
            {
                return;
            }

            if (Pace.Seconds is > 0)
            {
                _state.Context.Settings.FirstScene = value == LivingScenes.All[0] ? null : value.Id;
                _state.SaveSettings();
            }

            Scene = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsAsItComes));
        }
    }

    public string ChosenMeans => Pace.Seconds switch
    {
        null => Lang.T("El que elijas se queda siempre."),
        0 => Lang.T("Cada vez que abras EITOX sale el siguiente."),
        _ => Lang.T("EITOX abre con el que elijas. Luego siguen los demás."),
    };

    /// <summary>Nothing changed by the player: the first of all and then the others.</summary>
    public bool IsAsItComes => Pace == AsItComes && Chosen == LivingScenes.All[0];

    private static ScenePace AsItComes { get; } = Paces.First(p => p.Seconds == new AppSettings().SceneSeconds);

    /// <summary>The list of <see cref="Paces"/> is open.</summary>
    [ObservableProperty]
    private bool _isChoosing;

    partial void OnSceneChanged(LivingScene? oldValue, LivingScene newValue)
    {
        Task.Run(() =>
        {
            newValue.Load();
            oldValue?.Unload();
        });
        MusicPlayer.Current.Follow(newValue.Song, now: !_byItself);
        _state.Context.Settings.LastScene = newValue.Id;
        Wait();
        if (Pace.Seconds is null)
        {
            Remember();
        }
    }

    partial void OnPaceChanged(ScenePace value)
    {
        Wait();
        Remember();
        OnPropertyChanged(nameof(Chosen));
        IsChoosing = false;
    }

    private void Remember()
    {
        var settings = _state.Context.Settings;
        settings.HomeScene = Pace.Seconds is null ? Scene.Id : null;
        settings.SceneSeconds = Pace.Seconds ?? settings.SceneSeconds;
        _state.SaveSettings();
    }

    /// <summary>The time of this scene starts now.</summary>
    private void Wait()
    {
        _time.Stop();
        if (Pace.Seconds is > 0 and var seconds)
        {
            _time.Interval = TimeSpan.FromSeconds(seconds);
            _time.Start();
        }
    }

    [RelayCommand]
    private void Next() => Scene = Step(1);

    [RelayCommand]
    private void Previous() => Scene = Step(-1);

    [RelayCommand]
    private void Restore()
    {
        Pace = AsItComes;
        Chosen = LivingScenes.All[0];
    }

    private LivingScene Step(int by) => LivingScenes.Get(SceneOrder.Step(_state.Context.Settings, LivingScenes.Ids, Scene.Id, by));
}
