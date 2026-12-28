using System.Buffers.Binary;

namespace ModLoader.Services.Sounds;

/// <summary>A short sound read from a plain PCM .wav (8 or 16 bits, mono or stereo), which is how the game keeps its loose sounds.</summary>
public sealed class WavClip
{
    /// <summary>Loudness every clip is brought to at full volume (about −16 dBFS in its loudest moment).</summary>
    private const double TargetLoudness = 0.16;

    /// <summary>Highest sample after levelling, so nothing clips.</summary>
    private const double Ceiling = 0.95;

    private readonly double _gain;

    private WavClip(int channels, int sampleRate, short[] samples)
    {
        Channels = channels;
        SampleRate = sampleRate;
        Samples = samples;
        _gain = LevelGain(samples, channels, sampleRate);
    }

    public int Channels { get; }
    public int SampleRate { get; }
    public IReadOnlyList<short> Samples { get; }

    /// <summary>Reads the file, or returns null when it is damaged, empty or in a format EITOX does not play.</summary>
    public static WavClip? TryRead(byte[] file)
    {
        ArgumentNullException.ThrowIfNull(file);
        var bytes = file.AsSpan();
        if (bytes.Length < 12 || !bytes[..4].SequenceEqual("RIFF"u8) || !bytes[8..12].SequenceEqual("WAVE"u8))
        {
            return null;
        }

        int channels = 0, rate = 0, bits = 0;
        for (long at = 12; at + 8 <= bytes.Length;)
        {
            var id = bytes.Slice((int)at, 4);
            var size = BinaryPrimitives.ReadUInt32LittleEndian(bytes[((int)at + 4)..]);
            var body = bytes[((int)at + 8)..];
            var chunk = body[..(int)Math.Min(size, (uint)body.Length)];
            if (id.SequenceEqual("fmt "u8) && chunk.Length >= 16)
            {
                if (BinaryPrimitives.ReadInt16LittleEndian(chunk) != 1)
                {
                    return null; // compressed
                }

                channels = BinaryPrimitives.ReadInt16LittleEndian(chunk[2..]);
                rate = BinaryPrimitives.ReadInt32LittleEndian(chunk[4..]);
                bits = BinaryPrimitives.ReadInt16LittleEndian(chunk[14..]);
            }
            else if (id.SequenceEqual("data"u8))
            {
                return channels is 1 or 2 && rate is >= 8000 and <= 48000 && Decode(chunk, bits) is { Length: > 0 } samples
                    ? new WavClip(channels, rate, samples)
                    : null;
            }

            at += 8 + size + (size & 1);
        }

        return null;
    }

    /// <summary>16-bit samples ready for the sound card, with every clip at the same loudness. Volume from 0 to 1.</summary>
    public byte[] ToPcm(double volume)
    {
        var gain = _gain * Math.Clamp(volume, 0, 1);
        var pcm = new byte[Samples.Count * 2];
        for (var i = 0; i < Samples.Count; i++)
        {
            BinaryPrimitives.WriteInt16LittleEndian(pcm.AsSpan(i * 2), (short)(Samples[i] * gain));
        }

        return pcm;
    }

    private static short[]? Decode(ReadOnlySpan<byte> data, int bits)
    {
        if (bits is not (8 or 16))
        {
            return null;
        }

        var samples = new short[data.Length / (bits / 8)];
        for (var i = 0; i < samples.Length; i++)
        {
            samples[i] = bits == 16 ? BinaryPrimitives.ReadInt16LittleEndian(data[(i * 2)..]) : (short)((data[i] - 128) * 256);
        }

        return samples;
    }

    /// <summary>The game's files differ by more than 20 dB: the loudest 50 ms of each one decide its gain, up to the ceiling.</summary>
    private static double LevelGain(short[] samples, int channels, int sampleRate)
    {
        var window = Math.Min(samples.Length, Math.Max(1, sampleRate * channels / 20));
        double loudest = 0, peak = 0;
        for (var start = 0; start < samples.Length; start += window)
        {
            var part = samples.AsSpan(start, Math.Min(window, samples.Length - start));
            double sum = 0;
            foreach (var s in part)
            {
                var v = s / 32768d;
                sum += v * v;
                peak = Math.Max(peak, Math.Abs(v));
            }

            loudest = Math.Max(loudest, Math.Sqrt(sum / part.Length));
        }

        return peak == 0 ? 0 : Math.Min(TargetLoudness / loudest, Ceiling / peak);
    }
}
