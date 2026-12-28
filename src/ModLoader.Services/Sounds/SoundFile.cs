using System.Runtime.InteropServices;
using ModLoader.Core;
using NAudio.MediaFoundation;
using NAudio.Wave;

namespace ModLoader.Services.Sounds;

/// <summary>
/// Any song or sound of the player's (mp3, wav, m4a, flac, the audio of an mp4…) turned into what the game expects in the same
/// place, with the media part of Windows. The game mixes everything at 44.1 kHz: another rate would sound faster or slower.
/// </summary>
public static class SoundFile
{
    /// <summary>What the page offers to choose and accepts when dropped.</summary>
    public static IReadOnlyList<string> Extensions { get; } = [".mp3", ".wav", ".m4a", ".aac", ".wma", ".flac", ".mp4", ".mov"];

    /// <summary>The «N» editions of Windows come without it.</summary>
    public static bool IsAvailable { get; } = OperatingSystem.IsWindows() && File.Exists(Path.Combine(Environment.SystemDirectory, "mfreadwrite.dll"));

    private const int Rate = 44100;
    private const int SongBitRate = 128_000;
    private const double MaxSongSeconds = 600;

    /// <summary>The songs of the menu measure about this (<see cref="WavClip.Loudness"/>).</summary>
    private const double SongLoudness = 0.48;

    /// <summary>Below this nothing is heard (−46 dBFS): a sound starts where it passes it.</summary>
    private const int Silence = 164;

    public static bool IsSupported(string path) => Extensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    /// <summary>A sound of the menu: 16-bit .wav, one channel, without the silence before it, as loud as the one it replaces.</summary>
    public static byte[] ToMenuSound(string file, double maxSeconds, double loudness)
    {
        var samples = Read(file, channels: 1, maxSeconds + 10);
        var start = Array.FindIndex(samples, s => Math.Abs((int)s) > Silence);
        if (start < 0)
        {
            throw new ModLoaderException(ErrorCode.Unsupported, "En ese archivo no se oye nada al principio. Prueba con otro.");
        }

        var part = samples.AsSpan(start, Math.Min(samples.Length - start, (int)(maxSeconds * Rate))).ToArray();
        FadeEnd(part, channels: 1, seconds: 0.04);
        return WavClip.Write(WavClip.FromSamples(part, 1, Rate, loudness).ToSamples(1), 1, Rate);
    }

    /// <summary>A song of the menu: stereo .mp3 at 128 kbit/s, like the game's own.</summary>
    public static byte[] ToMenuSong(string file, string tempFolder)
    {
        var samples = Read(file, channels: 2, MaxSongSeconds);
        if (samples.Length >= MaxSongSeconds * Rate * 2)
        {
            FadeEnd(samples, channels: 2, seconds: 4);
        }

        var wav = WavClip.Write(WavClip.FromSamples(samples, 2, Rate, SongLoudness).ToSamples(1), 2, Rate);
        Directory.CreateDirectory(tempFolder);
        var made = Path.Combine(tempFolder, $"menu-song-{Guid.NewGuid():N}.mp3");
        try
        {
            return Guarded(() =>
            {
                using var reader = new WaveFileReader(new MemoryStream(wav));
                MediaFoundationEncoder.EncodeToMp3(reader, made, SongBitRate);
                return File.ReadAllBytes(made);
            });
        }
        finally
        {
            File.Delete(made);
        }
    }

    private static short[] Read(string file, int channels, double maxSeconds) => Guarded(() =>
    {
        using var reader = new MediaFoundationReader(file);
        using var converted = new MediaFoundationResampler(reader, new WaveFormat(Rate, 16, channels));
        using var pcm = new MemoryStream();
        var block = new byte[Rate * channels * 2];
        var left = (long)(maxSeconds * Rate) * channels * 2;
        int read;
        while (left > 0 && (read = converted.Read(block, 0, (int)Math.Min(block.Length, left))) > 0)
        {
            pcm.Write(block, 0, read);
            left -= read;
        }

        return MemoryMarshal.Cast<byte, short>(pcm.GetBuffer().AsSpan(0, (int)pcm.Length)).ToArray() is { Length: > 0 } samples
            ? samples
            : throw new ModLoaderException(ErrorCode.Unsupported, "Ese archivo no tiene sonido. Prueba con otro.");
    });

    private static T Guarded<T>(Func<T> work)
    {
        if (!IsAvailable)
        {
            throw new ModLoaderException(ErrorCode.Unsupported, "A tu Windows le falta el «Paquete de características multimedia». Se instala gratis desde Configuración › Características opcionales.");
        }

        try
        {
            MediaFoundationApi.Startup();
            return work();
        }
        catch (Exception ex) when (ex is COMException or InvalidOperationException or InvalidCastException or ArgumentException)
        {
            throw new ModLoaderException(ErrorCode.Unsupported, "No se pudo leer ese archivo de audio. Prueba con otro (MP3, WAV o M4A).", ex);
        }
    }

    private static void FadeEnd(short[] samples, int channels, double seconds)
    {
        var frames = Math.Min(samples.Length / channels, (int)(seconds * Rate));
        var first = samples.Length - (frames * channels);
        for (var i = 0; i < frames * channels; i++)
        {
            samples[first + i] = (short)(samples[first + i] * (1 - ((i / channels) + 1d) / frames));
        }
    }
}
