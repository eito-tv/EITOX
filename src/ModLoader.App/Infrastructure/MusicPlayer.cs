using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using ModLoader.App.ViewModels;
using ModLoader.Logging;
using ModLoader.Services;
using ModLoader.Services.Sounds;

namespace ModLoader.App.Infrastructure;

/// <summary>
/// The music of the game behind EITOX, from the moment the window appears. First, twice, the one of the
/// safe room (<see cref="MenuMusic.Welcome"/>), or always if Ajustes says so; then each scene of the home page brings its own
/// (<see cref="Follow"/>): the song of the menu of its campaign (<see cref="MenuMusic"/>). It is softer until the door of the
/// beginning opens. It goes quiet by itself while the game is open and, unless Ajustes says otherwise, while the player is in
/// another window; then it goes on from the same place. It never outlives the window. Only from the UI thread.
/// </summary>
public sealed partial class MusicPlayer : ObservableObject
{
    private const double FadeInSeconds = 1.5, FadeOutSeconds = 0.6;

    /// <summary>How loud it is behind the closed door, and how long it takes to come up once inside.</summary>
    private const double BehindTheDoor = 0.4, ComeInSeconds = 4;

    /// <summary>The songs of the menu are recorded much louder than anything else of the interface.</summary>
    private const double MenuSongs = 0.75;

    /// <summary>The songs of the menu spend their first seconds almost in silence (measured): they start where they can be heard.</summary>
    private static readonly TimeSpan Intro = TimeSpan.FromSeconds(3);

    private readonly MediaPlayer _player = new();
    private readonly DispatcherTimer _fade = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(40) };
    private readonly HashSet<string> _unplayable = [];
    private AppState? _state;
    private IReadOnlyList<GameSong> _songs = [];
    private GameSong? _current, _next, _welcome;
    private int _campaign, _welcomes;
    private double _level, _room = BehindTheDoor;
    private long _lastStep;
    private int _search, _opening;
    private bool _opened, _changing, _inFront, _modsRead, _inside, _hushed, _welcomed;

    private MusicPlayer()
    {
        _fade.Tick += (_, _) => Fade();
        _player.MediaOpened += (_, _) =>
        {
            if (_current is { FromMod: false, Number: > 0 } && _player.NaturalDuration is { HasTimeSpan: true } length && length.TimeSpan > Intro * 4)
            {
                _player.Position = Intro;
            }
        };
        _player.MediaEnded += (_, _) => Finished();
        _player.MediaFailed += (_, e) =>
        {
            // Not a song, or a Windows without its music player: the next one, until there is none left.
            _state?.Context.Log.Warn("musica", $"No se pudo tocar la música ({_current?.FilePath}): {e.ErrorException?.Message}");
            Discard();
        };
    }

    public static MusicPlayer Current { get; } = new();

    /// <summary>It can be heard now: the bars of its button move.</summary>
    [ObservableProperty]
    private bool _isPlaying;

    /// <summary>«Suena la del menú de Dark Carnival.», for Ajustes.</summary>
    [ObservableProperty]
    private string _about = string.Empty;

    /// <summary>There is more than one song: «Otra canción» makes sense.</summary>
    [ObservableProperty]
    private bool _hasOthers;

    /// <summary>A mod that is on changes the music of the menu, so the player may want that one.</summary>
    [ObservableProperty]
    private bool _isChangedByMod;

    /// <summary>The game has the music of the safe room, so it can be repeated.</summary>
    [ObservableProperty]
    private bool _hasWelcome;

    /// <summary>Asked when a song ends: true when the home page goes then to another scene, which brings its own.</summary>
    public Func<bool>? Relay { get; set; }

    private bool Wanted => !_hushed && _state is { GameRunning: false } state && state.Context.Settings is { Music: true } settings && settings.MusicVolumeOrDefault() > 0
        && (_inFront || settings.MusicInBackground);

    /// <summary>The window is on screen. Only the first call counts.</summary>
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
        state.LibraryReloaded += () =>
        {
            _modsRead = true;
            Reload();
        };
        state.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(AppState.GameRunning))
            {
                Update();
            }
        };
        Reload();
    }

    /// <summary>EITOX closes: silence, whatever Ajustes says.</summary>
    public void Stop()
    {
        _state = null;
        _fade.Stop();
        _player.Close();
        IsPlaying = false;
    }

    /// <summary>The door is open: it comes up to the volume of Ajustes.</summary>
    public void Enter()
    {
        _inside = true;
        Update();
    }

    /// <summary>The player listens to something else (<see cref="Listening"/>): it waits, and then goes on from the same place.</summary>
    public void Hush(bool hushed)
    {
        _hushed = hushed;
        Update();
    }

    /// <summary>The scene of the home page has changed: its music comes in, unless it is the one that sounds or the game does not have it. The welcome is never cut.</summary>
    public void Follow(int campaign)
    {
        _campaign = campaign;
        if (_state is not null && !IsWelcome(_changing ? _next : _current) && MenuMusic.For(_songs, campaign) is { } song && song.Id != (_changing ? _next : _current)?.Id)
        {
            Change(song);
        }
    }

    /// <summary>The player asks for another one.</summary>
    public void Another()
    {
        _welcomed = true;
        Change(Next());
    }

    /// <summary>Ajustes: the music of the safe room over and over, from now. When it is no longer wanted it ends, and the others follow.</summary>
    public void RepeatWelcome()
    {
        if (Repeats)
        {
            _welcomed = false;
            if (_state is not null && _welcome is not null && !IsWelcome(_changing ? _next : _current))
            {
                Change(_welcome);
            }
        }
    }

    private bool Repeats => _state?.Context.Settings.RepeatWelcome == true;

    private bool IsWelcome(GameSong? song) => !_welcomed && song is not null && song.Id == _welcome?.Id;

    private GameSong? Next() => GameMusic.Next(_songs, _current, Random.Shared);

    private void Finished()
    {
        if (IsWelcome(_current) && MenuMusic.WelcomeAgain(++_welcomes, Repeats))
        {
            _player.Position = TimeSpan.Zero; // made by the game to go round: it is not even noticed
            _player.Play();
            if (Repeats)
            {
                Relay?.Invoke(); // no other song will come: the scene changes with each round
            }

            return;
        }

        _opened = false;
        if (IsWelcome(_current))
        {
            _welcomed = true;
            Change(Beginning());
        }
        else if (Relay?.Invoke() != true || !_changing)
        {
            Another();
        }
    }

    private GameSong? Beginning() => !_welcomed && _welcome is not null ? _welcome : MenuMusic.For(_songs, _campaign) ?? Next();

    /// <summary>Something that decides whether it sounds, or how loud, has changed.</summary>
    public void Update()
    {
        var wanted = Wanted;
        if (wanted && !_opened && !_changing && (_songs.Count > 0 || !_welcomed && _welcome is not null))
        {
            Change(Beginning());
            return;
        }

        IsPlaying = wanted && _opened && !_changing;
        ApplyVolume();
        if (IsPlaying)
        {
            _player.Play();
        }

        if (!_fade.IsEnabled)
        {
            _lastStep = Environment.TickCount64;
            _fade.Start();
        }
    }

    /// <summary>Looks again for the songs (another package, a mod on or off, «la de mi mod»). The one that sounds goes on if it is still there.</summary>
    public async void Reload()
    {
        if (_state is not { } state || (state.Context.Settings.ModMusic && !_modsRead))
        {
            return; // the songs of the mods are known once the mods are read: better a moment of silence than two songs
        }

        var search = ++_search;
        var root = state.Context.GameServices?.Game.Root;
        var mods = state.Mods;
        var modMusic = state.Context.Settings.ModMusic;
        var (songs, changed, welcome) = await Task.Run(() =>
        {
            var inGame = MenuMusic.Songs(root, mods);
            return (modMusic ? inGame : MenuMusic.Songs(root), inGame.Any(s => s.FromMod), MenuMusic.Welcome(root));
        });
        if (search != _search || _state is null)
        {
            return; // a newer search is on its way
        }

        IsChangedByMod = changed;
        _welcome = welcome is not null && !_unplayable.Contains(welcome.Id) ? welcome : null;
        HasWelcome = _welcome is not null;
        _songs = [.. songs.Where(s => !_unplayable.Contains(s.Id))];
        if (_opened && !_changing && _current is not null && (IsWelcome(_current) ? _current : _songs.FirstOrDefault(s => s.Id == _current.Id)) is { } same)
        {
            Describe(same);
            Update();
            return;
        }

        Change(Beginning());
    }

    /// <summary>What sounds fades out and this one comes in. Null: silence.</summary>
    private void Change(GameSong? song)
    {
        _next = song;
        _changing = true;
        if (_opened && _level > 0)
        {
            Update(); // Fade opens the next one when this one can no longer be heard
        }
        else
        {
            OpenNext();
        }
    }

    private async void OpenNext()
    {
        var (song, turn) = (_next, ++_opening);
        _changing = false;
        _opened = false;
        _level = 0;
        _player.Close();
        Describe(song);
        if (song is null || _state is not { } state)
        {
            IsPlaying = false;
            return;
        }

        if (!Wanted)
        {
            return; // nobody listens: Update opens it when somebody does
        }

        _changing = true;
        var path = await Task.Run(() => GameMusic.Prepare(song, state.Context.Paths.Cache));
        if (turn != _opening)
        {
            return; // another one was chosen meanwhile
        }

        _changing = false;
        if (_state is null)
        {
            return;
        }

        if (path is null)
        {
            Discard();
            return;
        }

        _opened = true;
        _player.Open(new Uri(path));
        Update();
    }

    /// <summary>The current song cannot be played: try with the others while there are any.</summary>
    private void Discard()
    {
        IsPlaying = false;
        _opened = false;
        if (_current is null)
        {
            return;
        }

        if (IsWelcome(_current))
        {
            (_welcomed, _welcome, HasWelcome) = (true, null, false);
        }

        _unplayable.Add(_current.Id);
        _songs = [.. _songs.Where(s => !_unplayable.Contains(s.Id))];
        Change(Beginning());
    }

    private void Focus(bool inFront)
    {
        _inFront = inFront;
        Update();
    }

    private void Describe(GameSong? song)
    {
        _current = song;
        HasOthers = _songs.Count > 1;
        About = song is null ? "No encontramos la música en tu juego." : $"Suena {song.Name}.";
    }

    /// <summary>By the clock, not by steps: a busy window fades in the same time.</summary>
    private void Fade()
    {
        var goal = IsPlaying ? 1 : 0;
        var now = Environment.TickCount64;
        var seconds = (now - _lastStep) / 1000d;
        _lastStep = now;
        _level = goal > _level ? Math.Min(goal, _level + (seconds / FadeInSeconds)) : Math.Max(goal, _level - (seconds / FadeOutSeconds));
        if (_inside && _level > 0)
        {
            _room = Math.Min(1, _room + ((1 - BehindTheDoor) * seconds / ComeInSeconds));
        }

        ApplyVolume();
        if (_level != goal || (_inside && _room < 1 && goal == 1))
        {
            return;
        }

        _fade.Stop();
        if (goal == 0 && _changing && _opened)
        {
            OpenNext();
        }
        else if (goal == 0 && _opened)
        {
            _player.Pause();
        }
    }

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out int processId);

    private void ApplyVolume() => _player.Volume = GameMusic.Gain(_state?.Context.Settings.MusicVolumeOrDefault() ?? 0) * _level * _room * MenuSongs;
}
