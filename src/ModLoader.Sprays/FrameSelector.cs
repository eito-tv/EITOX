namespace ModLoader.Sprays;

/// <summary>Picks the frames of a GIF that a spray starts with.</summary>
public static class FrameSelector
{
    /// <summary>Frames a GIF starts with in the spray (the user can tick more).</summary>
    public const int DefaultFrames = 10;

    /// <summary>
    /// Up to <paramref name="max"/> frames that represent the whole animation: all of them when they are that few;
    /// otherwise frames that look the same as the one before are skipped (a GIF that holds a pose repeats it) and the rest
    /// are taken evenly spaced from start to end, never just the first ones. Indices are returned in order.
    /// </summary>
    public static IReadOnlyList<int> Representative(IReadOnlyList<RgbaImage> frames, int max = DefaultFrames, double sameBelow = 2.0)
    {
        ArgumentNullException.ThrowIfNull(frames);
        if (frames.Count == 0 || max < 1)
        {
            return [];
        }

        if (frames.Count <= max)
        {
            return [.. Enumerable.Range(0, frames.Count)];
        }

        var signatures = frames.Select(Signature).ToList();
        var distinct = new List<int> { 0 };
        for (var i = 1; i < frames.Count; i++)
        {
            if (Difference(signatures[i], signatures[distinct[^1]]) >= sameBelow)
            {
                distinct.Add(i);
            }
        }

        if (distinct.Count <= max)
        {
            return distinct;
        }

        // Evenly spaced over the distinct frames, the first and the last included.
        return [.. Enumerable.Range(0, max).Select(k => distinct[(int)Math.Round(k * (distinct.Count - 1) / (double)(max - 1))]).Distinct()];
    }

    /// <summary>16 × 16 thumbnail (colour weighted by alpha) to compare frames quickly.</summary>
    private static byte[] Signature(RgbaImage frame)
    {
        var small = ImageOps.Fit(frame, 16, 16, FitMode.Stretch);
        var sig = new byte[16 * 16 * 4];
        for (var i = 0; i < sig.Length; i += 4)
        {
            var a = small.Pixels[i + 3];
            sig[i] = (byte)(small.Pixels[i] * a / 255);
            sig[i + 1] = (byte)(small.Pixels[i + 1] * a / 255);
            sig[i + 2] = (byte)(small.Pixels[i + 2] * a / 255);
            sig[i + 3] = a;
        }

        return sig;
    }

    /// <summary>Mean absolute difference per channel (0–255).</summary>
    private static double Difference(byte[] a, byte[] b)
    {
        long sum = 0;
        for (var i = 0; i < a.Length; i++)
        {
            sum += Math.Abs(a[i] - b[i]);
        }

        return (double)sum / a.Length;
    }
}
