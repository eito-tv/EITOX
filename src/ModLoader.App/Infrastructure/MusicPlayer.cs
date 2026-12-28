using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using ModLoader.App.ViewModels;
using ModLoader.Logging;
using ModLoader.Services.Sounds;

namespace ModLoader.App.Infrastructure;

/// <summary>
/// The music of the game's menu behind EITOX (<see cref="MenuMusic"/>). It comes in when the safe room door opens and it goes
/// quiet by itself while the game is open or the player is in another window, as the game does with its own. When it comes
/// back, it goes on from the same place. Only from the UI thread.
/// </summary>
public sealed partial class MusicPlayer : ObservableObject
{
    private const double FadeSeconds = 0.8;

    private readonly MediaPlayer _player = new();
    private readonly DispatcherTimer _fade = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(50) };
    private readonly HashSet<string> _unplayable = [];
    private AppState? _state;
    private IReadOnlyList<MenuSong> _songs = [];
    private MenuSong? _current;
    private double _level;
    private long _lastStep;
    private int _search;
    private bool _opened;
    private bool _inFront;

    private MusicPlayer()
    {
        _fade.Tick += (_, _) => Fade();
        _player.MediaEnded += (_, _) => Next();
        _player.MediaFailed += (_, e) =>
        {
            // Not a song, or a Windows without its music player: the next one, until there is none left.
            _state?.Context.Log.Warn("musica", $"No se pudo tocar la música del menú ({_current?.FilePath}): {e.ErrorException?.Message}");
            Discard();
        };
    }

    public static MusicPlayer Current { get; } = new();

    /// <summary>It can be heard now: the bars of its button move.</summary>
    [ObservableProperty]
    private bool _isPlaying;

    /// <summary>«Es la de Dark Carnival.», for Ajustes.</summary>
    [ObservableProperty]
    private string _about = string.Empty;

    /// <summary>There is more than one song: «Otra canción» makes sense.</summary>
    [ObservableProperty]
    private bool _hasOthers;

    /// <summary>A mod that is on changes the music of the menu, so the player may want that one.</summary>
    [ObservableProperty]
    private bool _isChangedByMod;

    private bool Wanted => _state is { GameRunning: false } state && state.Context.Settings.Music && state.Context.Settings.MusicVolumeOrDefault() > 0 && _inFront;

    /// <summary>The door is opening and the mods are read. Only the first call counts.</summary>
    public void Start(AppState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (_state is not null)
        {
            return;
        }

        _state = state;
        // Not Window.IsActive: Windows may open EITOX behind another window and still call it active.
        _ = GetWindowThreadProcessId(GetForegroundWindow(), out var owner);
        _inFront = owner == Environment.ProcessId;
        Application.Current.Activated += (_, _) => Focus(true);
        Application.Current.Deactivated += (_, _) => Focus(false);
        state.LibraryReloaded += Reload;
        state.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(AppState.GameRunning))
            {
                Update();
            }
        };
        Reload();
    }

    /// <summary>Something that decides whether it sounds, or how loud, has changed.</summary>
    public void Update()
    {
        var wanted = Wanted;
        if (wanted && !_opened)
        {
            Next();
            return;
        }

        IsPlaying = wanted && _opened;
        ApplyVolume();
        if (IsPlaying)
        {
            _player.Play();
        }

        _lastStep = Environment.TickCount64;
        _fade.Start();
    }

    /// <summary>Looks again for the songs (another package, a mod on or off, «la de mi mod»). The one that sounds goes on if it is still there.</summary>
    public async void Reload()
    {
        if (_state is not { } state)
        {
            return;
        }

        var search = ++_search;
        var root = state.Context.GameServices?.Game.Root;
        var mods = state.Mods;
        var modMusic = state.Context.Settings.ModMusic;
        var (songs, changed) = await Task.Run(() =>
        {
            var inGame = MenuMusic.Songs(root, mods);
            return (modMusic ? inGame : MenuMusic.Songs(root), inGame.Any(s => s.FromMod));
        });
        if (search != _search)
        {
            return; // a newer search is on its way
        }

        IsChangedByMod = changed;
        _songs = [.. songs.Where(s => !_unplayable.Contains(s.Id))];
        if (_current is not null && _songs.FirstOrDefault(s => s.Id == _current.Id) is { } same)
        {
            Describe(same);
            Update();
            return;
        }

        Describe(null);
        _opened = false;
        _player.Close();
        Update();
    }

    /// <summary>Another song from the beginning. Without music to play it stays quiet.</summary>
    public async void Next()
    {
        if (_state is not { } state)
        {
            return;
        }

        var song = MenuMusic.Next(_songs, _current, Random.Shared);
        Describe(song);
        _opened = false;
        _player.Close();
        var path = song is null ? null : await Task.Run(() => MenuMusic.Prepare(song, state.Context.Paths.Cache));
        if (!ReferenceEquals(song, _current))
        {
            return; // another one was chosen meanwhile
        }

        if (path is null)
        {
            Discard();
            return;
        }

        _level = 0;
        _opened = true;
        _player.Open(new Uri(path));
        Update();
    }

    /// <summary>The current song cannot be played: try with the others while there are any.</summary>
    private void Discard()
    {
        IsPlaying = false;
        if (_current is null)
        {
            return;
        }

        _unplayable.Add(_current.Id);
        _songs = [.. _songs.Where(s => !_unplayable.Contains(s.Id))];
        Next();
    }

    private void Focus(bool inFront)
    {
        _inFront = inFront;
        Update();
    }

    private void Describe(MenuSong? song)
    {
        _current = song;
        HasOthers = _songs.Count > 1;
        About = song is null ? "No encontramos la música en tu juego." : $"Es la de {song.Name}.";
    }

    /// <summary>By the clock, not by steps: a busy window fades in the same time.</summary>
    private void Fade()
    {
        var goal = IsPlaying ? 1 : 0;
        var now = Environment.TickCount64;
        var step = (now - _lastStep) / 1000d / FadeSeconds;
        _lastStep = now;
        _level = goal > _level ? Math.Min(goal, _level + step) : Math.Max(goal, _level - step);
        ApplyVolume();
        if (_level == goal)
        {
            _fade.Stop();
            if (goal == 0)
            {
                _player.Pause();
            }
        }
    }

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out int processId);

    private void ApplyVolume() => _player.Volume = MenuMusic.Gain(_state?.Context.Settings.MusicVolumeOrDefault() ?? 0) * _level;
}
