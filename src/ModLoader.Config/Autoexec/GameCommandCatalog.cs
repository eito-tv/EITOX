using System.Text;
using ModLoader.Core;

namespace ModLoader.Config.Autoexec;

/// <summary>
/// Names that appear in the installed game's binaries. Every console command and variable is registered by name in
/// one of them, so a name absent from all of them cannot be a Left 4 Dead 2 command (the engine answers «Unknown
/// command»). The reverse is not guaranteed — a name may appear for other reasons — so this is only used to flag
/// lines the game ignores, never to decide that something works. Built once per game version and cached.
/// </summary>
public sealed class GameCommandCatalog
{
    private const int Version = 1;
    private readonly HashSet<string> _names;

    private GameCommandCatalog(HashSet<string> names) => _names = names;

    public int Count => _names.Count;

    public bool Contains(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return _names.Contains(name.ToLowerInvariant());
    }

    public static GameCommandCatalog FromNames(IEnumerable<string> names) =>
        new(names.Select(n => n.ToLowerInvariant()).ToHashSet(StringComparer.Ordinal));

    /// <summary>Loads from <paramref name="cacheFile"/> when it matches the game files; otherwise scans and rewrites it. Null without the libraries of the game: the .exe alone knows almost nothing, and good lines would look wrong.</summary>
    public static GameCommandCatalog? Load(GameInstallation game, string cacheFile)
    {
        ArgumentNullException.ThrowIfNull(game);
        var files = Binaries(game).ToList();
        if (!files.Exists(f => f.Extension.Equals(".dll", StringComparison.OrdinalIgnoreCase)))
        {
            return null;
        }

        var signature = $"v{Version}|" + string.Join('|', files.Select(f => $"{f.Name}:{f.Length}:{f.LastWriteTimeUtc.Ticks}"));
        try
        {
            if (File.Exists(cacheFile))
            {
                using var reader = new StreamReader(cacheFile, Encoding.UTF8);
                if (reader.ReadLine() == signature)
                {
                    var cached = new HashSet<string>(StringComparer.Ordinal);
                    while (reader.ReadLine() is { } line)
                    {
                        cached.Add(line);
                    }

                    return new GameCommandCatalog(cached);
                }
            }
        }
        catch (IOException)
        {
            // An unreadable cache is rebuilt below.
        }

        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var f in files)
        {
            Scan(File.ReadAllBytes(f.FullName), names);
        }

        try
        {
            AtomicFile.WriteAllText(cacheFile, signature + "\n" + string.Join('\n', names.Order(StringComparer.Ordinal)) + "\n");
        }
        catch (IOException)
        {
            // The catalog still works without a cache.
        }

        return new GameCommandCatalog(names);
    }

    private static IEnumerable<FileInfo> Binaries(GameInstallation game)
    {
        var dirs = new[] { Path.Combine(game.Root, "bin"), Path.Combine(game.GameDir, "bin") };
        foreach (var dir in dirs.Where(Directory.Exists))
        {
            foreach (var f in Directory.EnumerateFiles(dir, "*.dll"))
            {
                yield return new FileInfo(f);
            }
        }

        var exe = Path.Combine(game.Root, "left4dead2.exe");
        if (File.Exists(exe))
        {
            yield return new FileInfo(exe);
        }
    }

    /// <summary>Collects runs of identifier characters (letters, digits, _ + -) of 2–64 bytes, lower-cased.</summary>
    public static void Scan(ReadOnlySpan<byte> data, HashSet<string> names)
    {
        var start = -1;
        for (var i = 0; i <= data.Length; i++)
        {
            var ok = i < data.Length && IsIdent(data[i]);
            if (ok)
            {
                if (start < 0)
                {
                    start = i;
                }

                continue;
            }

            if (start >= 0)
            {
                var len = i - start;
                if (len is >= 2 and <= 64)
                {
                    names.Add(Encoding.ASCII.GetString(data.Slice(start, len)).ToLowerInvariant());
                }

                start = -1;
            }
        }
    }

    private static bool IsIdent(byte b) => b is (>= (byte)'a' and <= (byte)'z') or (>= (byte)'A' and <= (byte)'Z') or (>= (byte)'0' and <= (byte)'9') or (byte)'_' or (byte)'+' or (byte)'-';
}
