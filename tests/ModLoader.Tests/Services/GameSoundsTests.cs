using System.Buffers.Binary;
using ModLoader.Services;
using ModLoader.Services.Sounds;
using ModLoader.Tests.TestSupport;

namespace ModLoader.Tests.Services;

/// <summary>The sounds EITOX plays are the ones in the player's own Left 4 Dead 2: found, read and levelled here.</summary>
public sealed class GameSoundsTests : IDisposable
{
    private readonly TempDir _tmp = new();

    public void Dispose() => _tmp.Dispose();

    private string Put(string relative, byte[]? content = null)
    {
        var path = Path.Combine(_tmp.Path, relative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, content ?? Wav([1000]));
        return path;
    }

    /// <summary>A PCM WAV with a chunk before «data» that has to be skipped, as many of the game's files have.</summary>
    private static byte[] Wav(short[] samples, int channels = 1, int rate = 44100, int bits = 16, short format = 1)
    {
        var bytesPer = bits / 8;
        var data = new byte[samples.Length * bytesPer];
        for (var i = 0; i < samples.Length; i++)
        {
            if (bits == 16)
            {
                BinaryPrimitives.WriteInt16LittleEndian(data.AsSpan(i * 2), samples[i]);
            }
            else
            {
                data[i] = (byte)((samples[i] / 256) + 128);
            }
        }

        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        w.Write("RIFF"u8);
        w.Write(0);
        w.Write("WAVE"u8);
        w.Write("fmt "u8);
        w.Write(16);
        w.Write(format);
        w.Write((short)channels);
        w.Write(rate);
        w.Write(rate * channels * bytesPer);
        w.Write((short)(channels * bytesPer));
        w.Write((short)bits);
        w.Write("cue "u8);
        w.Write(3); // odd size: one padding byte follows
        w.Write(new byte[4]);
        w.Write("data"u8);
        w.Write(data.Length);
        w.Write(data);
        return ms.ToArray();
    }

    private static short[] Tone(double amplitude, int count = 44100) =>
        [.. Enumerable.Range(0, count).Select(i => (short)(Math.Sin(i * 0.1) * amplitude * short.MaxValue))];

    private static double Loudness(byte[] pcm)
    {
        double sum = 0;
        for (var i = 0; i < pcm.Length; i += 2)
        {
            var v = BinaryPrimitives.ReadInt16LittleEndian(pcm.AsSpan(i)) / 32768d;
            sum += v * v;
        }

        return Math.Sqrt(sum / (pcm.Length / 2));
    }

    [Fact]
    public void Every_sound_of_the_interface_names_files_inside_the_game_sound_folder()
    {
        foreach (var sound in Enum.GetValues<UiSound>())
        {
            var files = GameSounds.Candidates(sound);
            Assert.NotEmpty(files);
            Assert.All(files, f =>
            {
                Assert.EndsWith(".wav", f, StringComparison.Ordinal);
                Assert.DoesNotContain("..", f, StringComparison.Ordinal);
                Assert.False(Path.IsPathRooted(f));
            });
        }
    }

    [Fact]
    public void Find_uses_the_first_file_of_the_list_that_the_game_has()
    {
        var files = GameSounds.Candidates(UiSound.Door);
        Assert.True(files.Count > 1);
        var second = Put("left4dead2/sound/" + files[1]);
        Assert.Equal(second, GameSounds.Find(_tmp.Path, UiSound.Door));

        var first = Put("left4dead2/sound/" + files[0]);
        Assert.Equal(first, GameSounds.Find(_tmp.Path, UiSound.Door));
    }

    [Fact]
    public void Find_also_looks_in_the_update_folders_of_the_game()
    {
        var path = Put("update/sound/" + GameSounds.Candidates(UiSound.Spray)[0]);
        Assert.Equal(path, GameSounds.Find(_tmp.Path, UiSound.Spray));
    }

    [Fact]
    public void Without_the_game_or_its_sounds_there_is_simply_no_sound()
    {
        Assert.Null(GameSounds.Find(null, UiSound.Click));
        Assert.Null(GameSounds.Find(_tmp.Path, UiSound.Click));
        Assert.Null(GameSounds.Load(_tmp.Path, UiSound.Click));
    }

    [Fact]
    public void Load_returns_null_for_a_damaged_file()
    {
        Put("left4dead2/sound/" + GameSounds.Candidates(UiSound.Click)[0], [1, 2, 3]);
        Assert.Null(GameSounds.Load(_tmp.Path, UiSound.Click));
    }

    [Theory]
    [InlineData(1, 44100, 16)]
    [InlineData(2, 22050, 16)]
    [InlineData(1, 11025, 8)]
    public void Reads_the_plain_formats_the_game_uses(int channels, int rate, int bits)
    {
        var clip = WavClip.TryRead(Wav([0, 8192, -8192, 16384], channels, rate, bits));
        Assert.NotNull(clip);
        Assert.Equal(channels, clip.Channels);
        Assert.Equal(rate, clip.SampleRate);
        Assert.Equal([0, 8192, -8192, 16384], clip.Samples);
    }

    [Fact]
    public void Compressed_or_empty_files_are_not_read()
    {
        Assert.Null(WavClip.TryRead(Wav([1, 2], format: 2)));
        Assert.Null(WavClip.TryRead(Wav([])));
        Assert.Null(WavClip.TryRead([]));
        Assert.Null(WavClip.TryRead(Wav([1, 2, 3])[..20]));
    }

    [Fact]
    public void A_file_cut_short_keeps_what_there_is()
    {
        var whole = Wav([1, 2, 3, 4]);
        Assert.Equal([1, 2, 3], WavClip.TryRead(whole[..^2])!.Samples);
    }

    [Fact]
    public void Quiet_and_loud_files_come_out_equally_loud()
    {
        var quiet = WavClip.TryRead(Wav(Tone(0.05)))!.ToPcm(0.5);
        var loud = WavClip.TryRead(Wav(Tone(0.9)))!.ToPcm(0.5);
        Assert.Equal(Loudness(loud), Loudness(quiet), 0.005);
    }

    [Fact]
    public void Volume_goes_from_silence_to_full_without_clipping()
    {
        var clip = WavClip.TryRead(Wav([.. Tone(0.02), short.MaxValue, short.MinValue]))!;
        Assert.All(clip.ToPcm(0), b => Assert.Equal(0, b));
        Assert.True(Loudness(clip.ToPcm(1)) > Loudness(clip.ToPcm(0.3)));
        var full = clip.ToPcm(5); // out of range: treated as 100 %
        Assert.Equal(clip.ToPcm(1), full);
        Assert.InRange(BinaryPrimitives.ReadInt16LittleEndian(full.AsSpan(full.Length - 4)), (short)1, short.MaxValue);
        Assert.InRange(BinaryPrimitives.ReadInt16LittleEndian(full.AsSpan(full.Length - 2)), short.MinValue, (short)-1);
    }

    [Theory]
    [InlineData(50, 50)]
    [InlineData(0, 0)]
    [InlineData(100, 100)]
    [InlineData(-3, 50)]
    [InlineData(900, 50)]
    public void A_volume_out_of_range_in_the_settings_file_falls_back(int saved, int used) =>
        Assert.Equal(used, new AppSettings { SoundVolume = saved }.SoundVolumeOrDefault());

    [Fact]
    public void Sounds_are_on_the_first_time()
    {
        var settings = new AppSettings();
        Assert.True(settings.Sounds);
        Assert.Equal(50, settings.SoundVolumeOrDefault());
    }

    /// <summary>The door scared Eito the first time: nothing that sounds without being asked for is louder than a button.</summary>
    [Theory]
    [InlineData(UiSound.DoorUnlock)]
    [InlineData(UiSound.Door)]
    [InlineData(UiSound.Notice)]
    [InlineData(UiSound.Hover)]
    public void WhatSoundsByItselfIsSofterThanAButton(UiSound sound) =>
        Assert.True(GameSounds.Level(sound) < GameSounds.Level(UiSound.Click));
}
