namespace ModLoader.Services;

/// <summary>
/// Guides of the spray canvas (edges, thirds and centre) and the "magnet" used while moving or scaling the image:
/// an image edge or centre within <see cref="Threshold"/> pixels of a guide is pulled onto it.
/// </summary>
public static class CanvasSnap
{
    public const double Threshold = 6;

    /// <summary>Guide positions on a canvas of <paramref name="size"/> pixels: 0, ⅓, ½, ⅔ and the far edge.</summary>
    public static IReadOnlyList<double> Guides(double size) => [0, size / 3, size / 2, size * 2 / 3, size];

    /// <summary>
    /// Snaps a span (an image's left/top and its length) on one axis. The start, centre and end are tried against every guide
    /// and the closest match wins.
    /// </summary>
    /// <returns>The new start, and the guide it snapped to (null when none was close enough).</returns>
    public static (double Start, double? Guide) SnapSpan(double start, double length, double size)
    {
        double? bestGuide = null;
        var bestShift = 0.0;
        var bestDistance = Threshold;
        foreach (var guide in Guides(size))
        {
            foreach (var offset in (ReadOnlySpan<double>)[0, length / 2, length])
            {
                var shift = guide - (start + offset);
                if (Math.Abs(shift) <= bestDistance)
                {
                    bestDistance = Math.Abs(shift);
                    bestShift = shift;
                    bestGuide = guide;
                }
            }
        }

        return (start + bestShift, bestGuide);
    }

    /// <summary>
    /// Snaps the moving edge of a corner resize: <paramref name="edge"/> is where that edge would be,
    /// <paramref name="anchor"/> the fixed opposite edge.
    /// </summary>
    /// <returns>The guide the edge snapped to and how far it is from the edge (null when none was close enough).</returns>
    public static (double Guide, double Distance)? SnapEdge(double edge, double anchor, double size)
    {
        (double Guide, double Distance)? best = null;
        foreach (var guide in Guides(size))
        {
            var distance = Math.Abs(guide - edge);
            // A guide on the anchor itself would collapse the image to nothing.
            if (distance <= Threshold && Math.Abs(guide - anchor) > Threshold && (best is null || distance < best.Value.Distance))
            {
                best = (guide, distance);
            }
        }

        return best;
    }
}
