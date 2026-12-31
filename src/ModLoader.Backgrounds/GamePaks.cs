using ModLoader.Core;
using ModLoader.Logging;
using ModLoader.Vpk;

namespace ModLoader.Backgrounds;

/// <summary>The game's own files, read from its pak01_dir.vpk with the priority of gameinfo.txt. Mods are left out on purpose.</summary>
public sealed class GamePaks
{
    private static readonly string[] Folders = ["update", "left4dead2_dlc3", "left4dead2_dlc2", "left4dead2_dlc1", GameInstallation.GameFolderName];

    private readonly List<VpkArchive> _archives = [];

    private GamePaks()
    {
    }

    public static GamePaks Open(GameInstallation game, IOperationLog log)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(log);
        var result = new GamePaks();
        foreach (var pak in Folders.Select(f => Path.Combine(game.Root, f, "pak01_dir.vpk")).Where(File.Exists))
        {
            try
            {
                result._archives.Add(VpkArchive.Open(pak));
            }
            catch (ModLoaderException ex)
            {
                log.Warn("menu", $"No se pudo leer {pak}: {ex.Message}");
            }
        }

        return result;
    }

    /// <summary>The files there are, in no order.</summary>
    public IReadOnlyList<string> Find(Func<string, bool> wanted)
    {
        ArgumentNullException.ThrowIfNull(wanted);
        return [.. _archives.SelectMany(a => a.Entries).Select(e => e.Path).Where(wanted).Distinct(StringComparer.Ordinal)];
    }

    /// <summary>The picture or texture at <paramref name="path"/>; null when this version of the game does not have it.</summary>
    public byte[]? Read(string path)
    {
        foreach (var archive in _archives)
        {
            if (archive.Find(path) is { } entry)
            {
                return archive.ReadEntry(entry, VpkArchive.MaxImageBytes);
            }
        }

        return null;
    }
}
