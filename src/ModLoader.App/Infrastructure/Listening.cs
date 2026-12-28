using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using ModLoader.App.ViewModels;
using ModLoader.Logging;

namespace ModLoader.App.Infrastructure;

/// <summary>Plays a song or a sound the player wants to hear before choosing it. One at a time; the music of EITOX waits meanwhile.</summary>
public sealed partial class Listening : ObservableObject
{
    private readonly MediaPlayer _player = new();
    private readonly AppState _state;

    public Listening(AppState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        _state = state;
        _player.MediaEnded += (_, _) => Stop();
        _player.MediaFailed += (_, e) =>
        {
            _state.Context.Log.Warn("escuchar", $"No se pudo tocar {Playing}: {e.ErrorException?.Message}");
            Stop();
        };
    }

    /// <summary>The file that sounds now.</summary>
    [ObservableProperty]
    private string? _playing;

    /// <summary>Starts it or, if it is the one that sounds, stops it.</summary>
    public void Toggle(string? path)
    {
        var start = path is not null && path != Playing;
        Stop();
        if (!start || path is null)
        {
            return;
        }

        var volume = _state.Context.Settings.MusicVolumeOrDefault();
        Playing = path;
        MusicPlayer.Current.Hush(true);
        _player.Volume = (volume > 0 ? volume : 60) / 100d;
        _player.Open(new Uri(path));
        _player.Play();
    }

    public void Stop()
    {
        _player.Close(); // also lets go of the file, which may be replaced next
        if (Playing is not null)
        {
            Playing = null;
            MusicPlayer.Current.Hush(false);
        }
    }
}
