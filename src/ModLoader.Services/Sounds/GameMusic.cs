using ModLoader.Core;
using ModLoader.Vpk;

namespace ModLoader.Services.Sounds;

/// <summary>
/// What every piece of music of the game needs to sound behind EITOX, whether it comes from the game or from a mod
/// (<see cref="MenuMusic"/>): a file that Windows can open, which one goes next and how loud. The game's files are only read.
/// </summary>
public static class GameMusic
{
    /// <summary>A long song at the best quality is around 25 MB; anything larger is not a song.</summary>
    private const int MaxBytes = 64 * 1024 * 1024;

    private const string CachePrefix = "menu-music-";

    /// <summary>
    /// A file any player of music can open. The songs of the menu are played where they are; the ones inside a mod are taken
    /// out to <paramref name="cacheFolder"/>, which keeps only the last one. Null when it cannot be read.
    /// </summary>
    public static string? Prepare(GameSong song, string cacheFolder)
    {
        ArgumentNullException.ThrowIfNull(song);
        if (song.Entry is not { } entry)
        {
            return File.Exists(song.FilePath) ? song.FilePath : null;
        }

        var path = Path.Combine(cacheFolder, CachePrefix + song.Id + ".mp3");
        try
        {
            if (File.Exists(path))
            {
                return path;
            }

            var bytes = VpkArchive.Open(song.FilePath).ReadEntry(entry, MaxBytes);
            Directory.CreateDirectory(cacheFolder);
            AtomicFile.WriteAllBytes(path, bytes);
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
    public static GameSong? Next(IReadOnlyList<GameSong> songs, GameSong? current, Random random)
    {
        ArgumentNullException.ThrowIfNull(songs);
        ArgumentNullException.ThrowIfNull(random);
        var others = songs.Where(s => s.Id != current?.Id).ToList();
        return others.Count > 0 ? others[random.Next(others.Count)] : songs.Count > 0 ? songs[0] : null;
    }

    /// <summary>From the 0–100 of Ajustes to how much of the song passes: squared, because the ear does not hear in a straight line.</summary>
    public static double Gain(int volume) => volume / 100d * (volume / 100d);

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
