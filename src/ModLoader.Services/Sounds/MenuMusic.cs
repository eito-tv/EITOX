using ModLoader.Core;
using ModLoader.Library;
using ModLoader.Vpk;

namespace ModLoader.Services.Sounds;

/// <summary>
/// The music that sounds when Left 4 Dead 2 opens, read from the player's own game like <see cref="GameSounds"/>: nothing of
/// the game travels with EITOX. The engine asks for <c>music/l4d2/l4d2_c%d_pc.mp3</c> (hallazgos.md, H21). The loose files
/// are the ones Steam installs; a mod changes them from its VPK, so both can be told apart. <see cref="Welcome"/> goes
/// before them.
/// </summary>
public static class MenuMusic
{
    private const int Count = 5;

    /// <summary>«Pray for Death», <c>Event.CheckPointBaseLoop_*</c>: the same in the five campaigns (hallazgos.md, H23).</summary>
    private const string SafeRoom = "music/cpmusic/prayfordeath.wav";

    /// <summary>Times that the welcome sounds before the songs of the menu.</summary>
    private const int WelcomeTimes = 2;

    private static readonly string[] Campaigns = ["Dead Center", "Dark Carnival", "Swamp Fever", "Hard Rain", "The Parish"];

    /// <summary>
    /// The original songs of this game or, with its <paramref name="mods"/>, what the player hears there: the ones that are on
    /// may change them. A song that a mod brings several times counts once. The package goes before the loose mods; the order
    /// between them has not been checked in the game.
    /// </summary>
    public static IReadOnlyList<GameSong> Songs(string? gameRoot, IReadOnlyList<ModRecord>? mods = null)
    {
        if (string.IsNullOrEmpty(gameRoot))
        {
            return [];
        }

        var changed = mods is null ? [] : FromMods(gameRoot, mods);
        return [.. Enumerable.Range(1, Count)
            .Select(n => changed.GetValueOrDefault(n) ?? (GameSounds.FindFile(gameRoot, FileOf(n)) is { } file ? new GameSong(file, Lang.F($"la del menú de {Campaigns[n - 1]}"), n) : null))
            .OfType<GameSong>()
            .DistinctBy(s => s.Id)];
    }

    /// <summary>What the game plays in the safe room where a chapter begins: it receives the player when EITOX opens.</summary>
    public static GameSong? Welcome(string? gameRoot) =>
        !string.IsNullOrEmpty(gameRoot) && GameSounds.FindFile(gameRoot, SafeRoom) is { } file ? new GameSong(file, Lang.T("la del refugio al empezar un capítulo")) : null;

    /// <summary>The welcome has ended and it has been <paramref name="heard"/> so many times: whether it sounds again.</summary>
    public static bool WelcomeAgain(int heard, bool always) => always || heard < WelcomeTimes;

    /// <summary>The song of a campaign (1-5), for the scene of the home page; null when this game does not have it.</summary>
    public static GameSong? For(IReadOnlyList<GameSong> songs, int number)
    {
        ArgumentNullException.ThrowIfNull(songs);
        return songs.FirstOrDefault(s => s.Number == number);
    }

    /// <summary>What comes when <paramref name="current"/> ends: the song of the place on screen; if it is the one that has just sounded, another.</summary>
    public static GameSong? After(IReadOnlyList<GameSong> songs, int number, GameSong? current, Random random) =>
        For(songs, number) is { } own && own.Id != current?.Id ? own : GameMusic.Next(songs, current, random);

    private static string FileOf(int number) => $"music/l4d2/l4d2_c{number}_pc.mp3";

    private static Dictionary<int, GameSong> FromMods(string gameRoot, IReadOnlyList<ModRecord> mods)
    {
        var found = new Dictionary<int, GameSong>();
        if (mods.Any(m => m.Mounted))
        {
            Collect(found, Path.Combine(gameRoot, "mods", "pak01_dir.vpk"), title: null);
        }

        foreach (var mod in mods.Where(m => !m.Mounted && m.EnabledInAddonList == true && m.Info?.Content.HasFlag(AddonContent.Sound) != false))
        {
            Collect(found, mod.FullPath, mod.DisplayTitle);
        }

        return found;
    }

    private static void Collect(Dictionary<int, GameSong> found, string vpk, string? title)
    {
        try
        {
            var archive = VpkArchive.Open(vpk);
            for (var n = 1; n <= Count; n++)
            {
                if (archive.Find("sound/" + FileOf(n)) is { } entry)
                {
                    found.TryAdd(n, new GameSong(vpk, title is null ? Lang.T("la de uno de tus mods") : Lang.F($"la de tu mod «{title}»"), n, entry));
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ModLoaderException)
        {
            // A damaged mod has its own notice in «Mis mods»; here the original song is enough.
        }
    }
}
