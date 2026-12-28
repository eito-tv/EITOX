using ModLoader.Core;
using ModLoader.Library;
using ModLoader.Vpk;

namespace ModLoader.Services.Sounds;

/// <summary>One song of the game's main menu: a loose file of the game, or a file inside a mod (<see cref="Entry"/>).</summary>
/// <param name="Number">1–5: the game has one song per campaign and picks one when it starts.</param>
/// <param name="ModTitle">The mod that changes it, when it is known.</param>
public sealed record MenuSong(int Number, string FilePath, VpkEntry? Entry = null, string? ModTitle = null)
{
    private static readonly string[] Campaigns = ["Dead Center", "Dark Carnival", "Swamp Fever", "Hard Rain", "The Parish"];

    public bool FromMod => Entry is not null;

    /// <summary>The music itself: it stays the same when the package is made again or the title arrives from the Workshop.</summary>
    public string Id => Entry is { } entry ? $"{entry.Crc:x8}-{entry.TotalLength}" : FilePath;

    /// <summary>What to call it: its campaign, or the mod it comes from.</summary>
    public string Name => !FromMod ? Campaigns[Number - 1] : ModTitle is null ? "uno de tus mods" : $"tu mod «{ModTitle}»";
}

/// <summary>
/// The music that sounds when Left 4 Dead 2 opens, read from the player's own game like <see cref="GameSounds"/>: nothing of
/// the game travels with EITOX. The engine asks for <c>music/l4d2/l4d2_c%d_pc.mp3</c> (hallazgos.md, H21). The loose files
/// are the ones Steam installs; a mod changes them from its VPK, so both can be told apart.
/// </summary>
public static class MenuMusic
{
    private const int Count = 5;

    /// <summary>A long song at the best quality is around 25 MB; anything larger is not a song.</summary>
    private const int MaxBytes = 64 * 1024 * 1024;

    private const string CachePrefix = "menu-music-";

    /// <summary>
    /// The original songs of this game or, with its <paramref name="mods"/>, what the player hears there: the ones that are on
    /// may change them. A song that a mod brings several times counts once. The package goes before the loose mods; the order
    /// between them has not been checked in the game.
    /// </summary>
    public static IReadOnlyList<MenuSong> Songs(string? gameRoot, IReadOnlyList<ModRecord>? mods = null)
    {
        if (string.IsNullOrEmpty(gameRoot))
        {
            return [];
        }

        var changed = mods is null ? [] : FromMods(gameRoot, mods);
        return [.. Enumerable.Range(1, Count)
            .Select(n => changed.GetValueOrDefault(n) ?? (GameSounds.FindFile(gameRoot, FileOf(n)) is { } file ? new MenuSong(n, file) : null))
            .OfType<MenuSong>()
            .DistinctBy(s => s.Id)];
    }

    /// <summary>
    /// A file any player of music can open. The songs of the game are played where they are; the ones inside a mod are taken
    /// out to <paramref name="cacheFolder"/>, which keeps only the last one. Null when it can no longer be read.
    /// </summary>
    public static string? Prepare(MenuSong song, string cacheFolder)
    {
        ArgumentNullException.ThrowIfNull(song);
        if (song.Entry is not { } entry)
        {
            return File.Exists(song.FilePath) ? song.FilePath : null;
        }

        var path = Path.Combine(cacheFolder, $"{CachePrefix}{song.Id}.mp3");
        try
        {
            if (File.Exists(path))
            {
                return path;
            }

            Directory.CreateDirectory(cacheFolder);
            AtomicFile.WriteAllBytes(path, VpkArchive.Open(song.FilePath).ReadEntry(entry, MaxBytes));
            foreach (var old in Directory.GetFiles(cacheFolder, CachePrefix + "*").Where(f => !string.Equals(f, path, StringComparison.OrdinalIgnoreCase)))
            {
                TryDelete(old);
            }

            return path;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ModLoaderException)
        {
            return null; // decoration only: the interface goes on in silence
        }
    }

    /// <summary>One at random, and never the one that has just sounded while there is another.</summary>
    public static MenuSong? Next(IReadOnlyList<MenuSong> songs, MenuSong? current, Random random)
    {
        ArgumentNullException.ThrowIfNull(songs);
        ArgumentNullException.ThrowIfNull(random);
        var others = songs.Where(s => s.Id != current?.Id).ToList();
        return others.Count > 0 ? others[random.Next(others.Count)] : songs.Count > 0 ? songs[0] : null;
    }

    /// <summary>From the 0–100 of Ajustes to how much of the song passes: squared, because the ear does not hear in a straight line.</summary>
    public static double Gain(int volume) => volume / 100d * (volume / 100d);

    private static string FileOf(int number) => $"music/l4d2/l4d2_c{number}_pc.mp3";

    private static Dictionary<int, MenuSong> FromMods(string gameRoot, IReadOnlyList<ModRecord> mods)
    {
        var found = new Dictionary<int, MenuSong>();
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

    private static void Collect(Dictionary<int, MenuSong> found, string vpk, string? title)
    {
        try
        {
            var archive = VpkArchive.Open(vpk);
            for (var n = 1; n <= Count; n++)
            {
                if (archive.Find("sound/" + FileOf(n)) is { } entry)
                {
                    found.TryAdd(n, new MenuSong(n, vpk, entry, title));
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ModLoaderException)
        {
            // A damaged mod has its own notice in «Mis mods»; here the original song is enough.
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Still open by the song that is fading out: the next change of song takes it away.
        }
    }
}
