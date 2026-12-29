using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModLoader.App.ViewModels;
using ModLoader.Services;
using ModLoader.Services.Home;

namespace ModLoader.App.Infrastructure.Scenes;

/// <summary>When the scene of the home page changes. <paramref name="Minutes"/> as in <see cref="AppSettings.SceneMinutes"/>; null, never.</summary>
public sealed record ScenePace(string Name, string Summary, int? Minutes)
{
    /// <summary>What a closed list and a screen reader show.</summary>
    public override string ToString() => Name;
}

/// <summary>
/// The scene behind the home page and its music. The player says with which one EITOX opens and when it goes to the next
/// (<see cref="SceneOrder"/>): after some minutes, each time EITOX opens or never. When its time comes it waits for the music
/// to end, so that nothing is cut. It keeps the scene in memory, so the home page comes back with its picture.
/// </summary>
public sealed partial class SceneChoice : ObservableObject
{
    private readonly AppState _state;
    private readonly DispatcherTimer _time = new(DispatcherPriority.Background);
    private bool _due;

    public SceneChoice(AppState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        _state = state;
        var settings = state.Context.Settings;
        _pace = Paces.First(p => settings.HomeScene is not null ? p.Minutes is null : p.Minutes == settings.SceneMinutesOrDefault());
        _scene = LivingScenes.Get(SceneOrder.Opening(settings, LivingScenes.Ids));
        settings.LastScene = _scene.Id; // written when the window closes, with its position
        Task.Run(_scene.Load);
        MusicPlayer.Current.Follow(_scene.Song);
        MusicPlayer.Current.Relay = () => _due && Rotate();
        _time.Tick += (_, _) =>
        {
            _due = true;
            if (!MusicPlayer.Current.IsPlaying && !PixelClock.Paused)
            {
                Rotate();
            }
        };
        Wait();
    }

    public static IReadOnlyList<ScenePace> Paces { get; } =
    [
        .. AppSettings.SceneTimes.Select(m => m switch
        {
            0 => new ScenePace("Cada vez que abro EITOX", "Cambia al abrir", 0),
            1 => new ScenePace("Cada minuto", "Cambia cada minuto", 1),
            _ => new ScenePace($"Cada {m} minutos", $"Cambia cada {m} min", m),
        }),
        new("Nunca: que se quede este", "Se queda este", null),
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
        get => Pace.Minutes is > 0 ? LivingScenes.Get(_state.Context.Settings.FirstScene) : Scene;
        set
        {
            if (value is null || (value == Chosen && value == Scene))
            {
                return;
            }

            if (Pace.Minutes is > 0)
            {
                _state.Context.Settings.FirstScene = value == LivingScenes.All[0] ? null : value.Id;
                _state.SaveSettings();
            }

            Scene = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsAsItComes));
        }
    }

    public string ChosenMeans => Pace.Minutes switch
    {
        null => "El que elijas se queda siempre.",
        0 => "Cada vez que abras EITOX sale el siguiente.",
        _ => "EITOX abre con el que elijas. Luego siguen los demás.",
    };

    /// <summary>Nothing changed by the player: The Parish first and then the others.</summary>
    public bool IsAsItComes => Pace == AsItComes && Chosen == LivingScenes.All[0];

    private static ScenePace AsItComes { get; } = Paces.First(p => p.Minutes == new AppSettings().SceneMinutes);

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
        MusicPlayer.Current.Follow(newValue.Song);
        _state.Context.Settings.LastScene = newValue.Id;
        Wait();
        if (Pace.Minutes is null)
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
        settings.HomeScene = Pace.Minutes is null ? Scene.Id : null;
        settings.SceneMinutes = Pace.Minutes ?? settings.SceneMinutes;
        _state.SaveSettings();
    }

    /// <summary>The time of this scene starts now.</summary>
    private void Wait()
    {
        _due = false;
        _time.Stop();
        if (Pace.Minutes is > 0 and var minutes)
        {
            _time.Interval = TimeSpan.FromMinutes(minutes);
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

    /// <summary>The next place, with its music. Always true, for whoever asks in one line.</summary>
    private bool Rotate()
    {
        Scene = Step(1);
        return true;
    }
}
