using ModLoader.Backup;
using ModLoader.Core;
using ModLoader.Logging;
using ModLoader.Vpk;

namespace ModLoader.Config;

public enum InfectedVisionState
{
    /// <summary>The four colour-correction tables are in place: the game shows the orange/blue filter.</summary>
    Original,

    /// <summary>All four are renamed out of the way: no filter.</summary>
    FilterRemoved,

    /// <summary>Some renamed, some not.</summary>
    Partial,

    /// <summary>Neither the tables nor a renamed copy exist (nothing EITOX can do).</summary>
    Missing,
}

public sealed record VisionTable(string Name, string Path, bool Present, string? RenamedPath);

public sealed record InfectedVisionStatus(InfectedVisionState State, IReadOnlyList<VisionTable> Tables, IReadOnlyList<string> ModsOverriding)
{
    public string Folder => System.IO.Path.GetDirectoryName(Tables[0].Path)!;
}

/// <summary>
/// «Visión de infectado»: the orange tint (and the blue one while a ghost) is a colour-correction lookup table loaded
/// from left4dead2/materials/correction. It is not a console setting, so it has nothing to do with the autoexec:
/// removing the filter renames the four loose files the game ships; restoring renames them back. Journaled like
/// every other change to the game folder (verified copy first, rollback on failure).
/// </summary>
public sealed class InfectedVisionManager(GameInstallation game, TransactionJournal journal, IOperationLog log)
{
    public static readonly IReadOnlyList<string> TableNames = ["infected.raw", "infected.pwl.raw", "ghost.raw", "ghost.pwl.raw"];
    public const string DisabledSuffix = ".disabled";

    private string Folder => Path.Combine(game.GameDir, "materials", "correction");

    public InfectedVisionStatus Status()
    {
        var tables = TableNames.Select(Describe).ToList();
        var present = tables.Count(t => t.Present);
        var renamed = tables.Count(t => !t.Present && t.RenamedPath is not null);
        var state = present == tables.Count ? InfectedVisionState.Original
            : renamed == tables.Count ? InfectedVisionState.FilterRemoved
            : present + renamed == 0 ? InfectedVisionState.Missing
            : InfectedVisionState.Partial;
        return new InfectedVisionStatus(state, tables, ModsOverriding());
    }

    public void RemoveFilter()
    {
        var status = Status();
        var moves = status.Tables.Where(t => t.Present).Select(t => (From: t.Path, To: FreeName(t.Path))).ToList();
        if (moves.Count == 0)
        {
            return;
        }

        using var tx = journal.Begin("Quitar filtro de visión de infectado", moves.SelectMany(m => new[] { m.From, m.To }));
        tx.Step("renombrar tablas de color", () =>
        {
            foreach (var (from, to) in moves)
            {
                tx.TrackCreated(to);
                File.Move(from, to);
            }
        });
        tx.Commit();
        log.Info("vision", $"Filtro de visión de infectado quitado ({moves.Count} archivo(s)).");
    }

    public void Restore()
    {
        var status = Status();
        var moves = status.Tables.Where(t => !t.Present && t.RenamedPath is not null).Select(t => (From: t.RenamedPath!, To: t.Path)).ToList();
        if (moves.Count == 0)
        {
            return;
        }

        using var tx = journal.Begin("Restaurar visión de infectado", moves.SelectMany(m => new[] { m.From, m.To }));
        tx.Step("devolver tablas de color", () =>
        {
            foreach (var (from, to) in moves)
            {
                tx.TrackCreated(to);
                File.Move(from, to);
            }
        });
        tx.Commit();
        log.Info("vision", $"Visión de infectado restaurada ({moves.Count} archivo(s)).");
    }

    private VisionTable Describe(string name)
    {
        var path = Path.Combine(Folder, name);
        string? renamed = null;
        if (Directory.Exists(Folder))
        {
            // Any «infected.raw<sufijo>» counts (.disabled, _VISION_OFF… from other tools); the newest is the one to bring back.
            renamed = Directory.EnumerateFiles(Folder, name + "*")
                .Where(f => !Path.GetFileName(f).Equals(name, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(File.GetLastWriteTimeUtc)
                .FirstOrDefault();
        }

        return new VisionTable(name, path, File.Exists(path), renamed);
    }

    private static string FreeName(string path)
    {
        var candidate = path + DisabledSuffix;
        var n = 2;
        while (File.Exists(candidate))
        {
            candidate = $"{path}{DisabledSuffix}{n++}";
        }

        return candidate;
    }

    /// <summary>The installed Versus package can carry its own copies of these tables, which win over the loose files.</summary>
    private IReadOnlyList<string> ModsOverriding()
    {
        var package = Path.Combine(game.Root, "mods", "pak01_dir.vpk");
        if (!File.Exists(package))
        {
            return [];
        }

        try
        {
            var archive = VpkArchive.Open(package);
            return [.. archive.Entries.Select(e => e.Path).Where(p => TableNames.Any(t => p.Equals("materials/correction/" + t, StringComparison.OrdinalIgnoreCase)))];
        }
        catch (Exception ex) when (ex is IOException or ModLoaderException or InvalidDataException)
        {
            return [];
        }
    }
}
