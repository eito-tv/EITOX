using System.Text.RegularExpressions;

namespace ModLoader.Library;

/// <summary>Menu and loading resources the game reads on its own, outside any match (see docs/hallazgos.md H21).</summary>
public enum LocalResourceKind
{
    LoadingScreen,
    LoadingBar,
    MenuBackground,
    MenuMusic,
    MenuSound,
}

/// <summary>
/// Whether a mod is made only of menu/loading resources, so it can be installed as a local addon instead of going into the
/// Versus package. <see cref="Blocker"/> names the first file that is not such a resource when it cannot.
/// </summary>
public sealed record LocalResourceAssessment(bool Eligible, IReadOnlyList<LocalResourceKind> Kinds, string? Blocker)
{
    /// <summary>Format of the cached analysis; bump when the rules change so caches are recomputed.</summary>
    public const int RulesVersion = 1;

    public int Rules { get; init; } = RulesVersion;

    public static LocalResourceAssessment None { get; } = new(false, [], null);
}

/// <summary>
/// Recognises menu and loading resources by their exact path, using only names the game itself loads: engine.dll asks for
/// <c>music/l4d2/l4d2_c%d_pc.mp3</c>, <c>console/background%02d</c> and <c>console/startup_loading</c>; GameUI.dll for
/// <c>loadingbar</c>, <c>UI/menu_*.wav</c> and <c>UI/buttonclick.wav</c>; the stock paks ship <c>vgui/loadingscreen_*</c>.
/// A mod qualifies only when every file is one of these (addon metadata aside). Anything else, even a single model or
/// HUD file, keeps it out: the evidence would not cover it.
/// </summary>
public static partial class LocalResourceClassifier
{
    /// <param name="paths">Every file in the VPK.</param>
    /// <param name="existsInGame">
    /// Optional: whether the stock game has a file at that path. A new sound under sound/ui that the game does not have is
    /// never played by it (and the mod has no script to play it), so it does not keep the mod out.
    /// </param>
    public static LocalResourceAssessment Classify(IEnumerable<string> paths, Func<string, bool>? existsInGame = null)
    {
        ArgumentNullException.ThrowIfNull(paths);
        var kinds = new SortedSet<LocalResourceKind>();
        foreach (var raw in paths)
        {
            var path = raw.Replace('\\', '/').ToLowerInvariant();
            if (IsMetadata(path))
            {
                continue;
            }

            if (KindOf(path) is { } kind)
            {
                kinds.Add(kind);
                continue;
            }

            if (existsInGame is not null && path.StartsWith("sound/ui/", StringComparison.Ordinal) && path.EndsWith(".wav", StringComparison.Ordinal)
                && !path[9..].Contains('/', StringComparison.Ordinal) && !existsInGame(path))
            {
                continue;
            }

            return new LocalResourceAssessment(false, [.. kinds], raw);
        }

        return kinds.Count == 0 ? LocalResourceAssessment.None : new LocalResourceAssessment(true, [.. kinds], null);
    }

    public static LocalResourceKind? KindOf(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        var p = path.Replace('\\', '/').ToLowerInvariant();
        return LoadingScreen().IsMatch(p) ? LocalResourceKind.LoadingScreen
            : LoadingBar().IsMatch(p) ? LocalResourceKind.LoadingBar
            : MenuBackground().IsMatch(p) ? LocalResourceKind.MenuBackground
            : MenuMusic().IsMatch(p) ? LocalResourceKind.MenuMusic
            : MenuSound().IsMatch(p) ? LocalResourceKind.MenuSound
            : null;
    }

    public static string Label(LocalResourceKind kind) => kind switch
    {
        LocalResourceKind.LoadingScreen => "pantallas de carga",
        LocalResourceKind.LoadingBar => "barra de carga",
        LocalResourceKind.MenuBackground => "fondo del menú",
        LocalResourceKind.MenuMusic => "música del menú",
        _ => "sonidos del menú",
    };

    private static bool IsMetadata(string path) =>
        path is "addoninfo.txt" || (path.StartsWith("addonimage", StringComparison.Ordinal) && !path.Contains('/', StringComparison.Ordinal));

    [GeneratedRegex(@"^materials/vgui/loadingscreen[a-z0-9_]*\.(vtf|vmt)$")]
    private static partial Regex LoadingScreen();

    [GeneratedRegex(@"^materials/vgui/loadingbar[a-z0-9_]*\.(vtf|vmt)$")]
    private static partial Regex LoadingBar();

    [GeneratedRegex(@"^materials/console/(background\d{2}(_widescreen)?|background_menu(_widescreen)?|startup_loading)\.(vtf|vmt)$")]
    private static partial Regex MenuBackground();

    [GeneratedRegex(@"^sound/music/l4d2/l4d2_c\d+_pc\.mp3$")]
    private static partial Regex MenuMusic();

    [GeneratedRegex(@"^sound/ui/(menu_[a-z0-9_]+|buttonclick[a-z]*|buttonrollover)\.wav$")]
    private static partial Regex MenuSound();
}
