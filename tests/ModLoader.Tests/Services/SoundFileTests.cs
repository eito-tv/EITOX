using ModLoader.Core;
using ModLoader.Services.Sounds;
using ModLoader.Tests.TestSupport;

namespace ModLoader.Tests.Services;

/// <summary>Any audio of the player's becomes what the game expects. It needs the media part of Windows, which some editions lack.</summary>
public sealed class SoundFileTests : IDisposable
{
    private readonly TempDir _tmp = new();

    public void Dispose() => _tmp.Dispose();

    /// <summary>Silence and then a tone, in stereo at 48 kHz: neither the channels nor the rate are the ones of the game.</summary>
    private string Tone(double silence, double seconds, double level = 0.2)
    {
        const int rate = 48000;
        var samples = new short[(int)((silence + seconds) * rate) * 2];
        for (var i = (int)(silence * rate); i < samples.Length / 2; i++)
        {
            samples[i * 2] = samples[(i * 2) + 1] = (short)(Math.Sin(i * 2 * Math.PI * 440 / rate) * level * 32767);
        }

        var path = _tmp.Combine($"{Guid.NewGuid():N}.wav");
        File.WriteAllBytes(path, WavClip.Write(samples, 2, rate));
        return path;
    }

    [MediaFact]
    public void ASoundStartsAtOnceIsShortAndHasTheFormatOfTheGame()
    {
        var clip = WavClip.TryRead(SoundFile.ToMenuSound(Tone(silence: 0.4, seconds: 3), maxSeconds: 1, loudness: 0.1))!;

        Assert.Equal((1, 44100), (clip.Channels, clip.SampleRate));
        Assert.InRange(clip.Samples.Count / 44100d, 0.9, 1.0);
        Assert.Contains(clip.Samples.Take(1500), s => Math.Abs((int)s) > 300); // the silence is gone
        Assert.InRange(clip.Loudness, 0.09, 0.11);
        Assert.InRange(Math.Abs((int)clip.Samples[^1]), 0, 60); // it ends without a click
    }

    [MediaFact]
    public void ASongBecomesAnMp3LikeTheOnesOfTheMenu()
    {
        var mp3 = SoundFile.ToMenuSong(Tone(silence: 0, seconds: 4), _tmp.Path);

        var start = mp3.AsSpan().IndexOf([(byte)0xFF, (byte)0xFB]);
        Assert.InRange(start, 0, 4096);
        Assert.Equal(0x90, mp3[start + 2] & 0xFC); // 128 kbit/s at 44.1 kHz
        Assert.NotEqual(0xC0, mp3[start + 3] & 0xC0); // two channels
        Assert.InRange(mp3.Length, 55_000, 75_000);
        Assert.Single(Directory.GetFiles(_tmp.Path)); // nothing of its own is left behind
    }

    [MediaFact]
    public void WhatIsNotAudioIsSaidInPlainWords()
    {
        var path = _tmp.Combine("nota.mp3");
        File.WriteAllText(path, "esto no es música");

        Assert.Throws<ModLoaderException>(() => SoundFile.ToMenuSound(path, 1, 0.1));
        Assert.Throws<ModLoaderException>(() => SoundFile.ToMenuSong(path, _tmp.Path));
        Assert.Throws<ModLoaderException>(() => SoundFile.ToMenuSound(Tone(silence: 1, seconds: 0), 1, 0.1));
    }

    private sealed class MediaFactAttribute : FactAttribute
    {
        public MediaFactAttribute()
        {
            if (!SoundFile.IsAvailable)
            {
                Skip = "Este Windows no trae la parte de audio y video (Media Foundation).";
            }
        }
    }
}
