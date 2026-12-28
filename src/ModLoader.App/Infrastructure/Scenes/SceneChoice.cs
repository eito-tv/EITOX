using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModLoader.App.ViewModels;
using ModLoader.Services;

namespace ModLoader.App.Infrastructure.Scenes;

/// <summary>When the scene of the home page changes. <paramref name="Minutes"/> as in <see cref="AppSettings.SceneMinutes"/>; null, never.</summary>
public sealed record ScenePace(string Name, string Summary, int? Minutes);

/// <summary>
/// The scene behind the home page and its music. The player says when it goes to another one: after some minutes, each time
/// EITOX opens or never. When its time comes it waits for the music to end, so that nothing is cut. It keeps the scene in
/// memory, so the home page comes back with its picture.
/// </summary>
public sealed partial class SceneChoice : ObservableObject
{
    /// <summary>How many of the last scenes do not come back yet.</summary>
    private const int Remembered = 5;

    private readonly AppState _state;
    private readonly List<LivingScene> _recent = [];
    private readonly DispatcherTimer _time = new(DispatcherPriority.Background);
    private bool _due;

    public SceneChoice(AppState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        _state = state;
        var settings = state.Context.Settings;
        _pace = Paces.First(p => settings.HomeScene is not null ? p.Minutes is null : p.Minutes == settings.SceneMinutesOrDefault());
        _scene = settings.HomeScene is not null ? LivingScenes.Get(settings.HomeScene) : Other(s => s.Id != settings.LastScene);
        settings.LastScene = _scene.Id; // written when the window closes, with its position
        _recent.Add(_scene);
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
    private LivingScene _scene;

    [ObservableProperty]
    private ScenePace _pace;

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
    private void Next() => Scene = LivingScenes.Step(Scene, 1);

    [RelayCommand]
    private void Previous() => Scene = LivingScenes.Step(Scene, -1);

    /// <summary>Another place, with other music. Always true, for whoever asks in one line.</summary>
    private bool Rotate()
    {
        Scene = Other(s => s.Song != Scene.Song && !_recent.Contains(s));
        _recent.Add(Scene);
        if (_recent.Count > Remembered)
        {
            _recent.RemoveAt(0);
        }

        return true;
    }

    private static LivingScene Other(Func<LivingScene, bool> suits)
    {
        var options = LivingScenes.All.Where(suits).ToList();
        return options.Count > 0 ? options[Random.Shared.Next(options.Count)] : LivingScenes.All[Random.Shared.Next(LivingScenes.All.Count)];
    }
}
