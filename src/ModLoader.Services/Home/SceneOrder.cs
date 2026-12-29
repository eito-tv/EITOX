namespace ModLoader.Services.Home;

/// <summary>
/// In which order the places of «Inicio» go by. The list comes in the order of the house; the one the player wants first
/// (<see cref="AppSettings.FirstScene"/>) goes ahead and the rest keep theirs. An id that is not in the list counts as none.
/// </summary>
public static class SceneOrder
{
    /// <summary>The place EITOX opens with.</summary>
    public static string Opening(AppSettings settings, IReadOnlyList<string> places)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(places);
        if (settings.HomeScene is { } kept && places.Contains(kept))
        {
            return kept;
        }

        return settings.SceneMinutesOrDefault() == 0 && settings.LastScene is { } last && places.Contains(last)
            ? Step(settings, places, last, 1)
            : InOrder(settings, places)[0];
    }

    /// <summary>The one after (1) or before (-1), around and around.</summary>
    public static string Step(AppSettings settings, IReadOnlyList<string> places, string from, int by)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(places);
        var order = InOrder(settings, places);
        var next = (order.IndexOf(from) + by) % order.Count;
        return order[next < 0 ? next + order.Count : next];
    }

    private static List<string> InOrder(AppSettings settings, IReadOnlyList<string> places) =>
        [.. places.OrderBy(p => p == settings.FirstScene ? 0 : 1)];
}
