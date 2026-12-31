using System.Text.Json;
using System.Text.Json.Serialization;
using ModLoader.Backup;
using ModLoader.Core;
using ModLoader.Logging;

namespace ModLoader.Services.OwnMods;

/// <summary>Something the player made, with everything needed to go on changing it.</summary>
public abstract record OwnDesign
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public DateTimeOffset UpdatedAt { get; init; } = DateTimeOffset.Now;

    /// <summary>What of it was last put in the game: changed and only saved, the game still has that one.</summary>
    public uint? InGame { get; init; }

    /// <summary>The names of its pictures, in its folder.</summary>
    [JsonIgnore]
    public abstract IEnumerable<string?> Files { get; }

    public static string NewId() => Guid.NewGuid().ToString("N");
}

/// <summary>
/// One folder for each design in the storage of EITOX: what it is made of, the texture for the game and its picture for the list.
/// The game never reads from here (<see cref="CompanionService"/>).
/// </summary>
/// <param name="noun">Names its files and its messages: «linterna» is kept in «linternas».</param>
/// <param name="finished">The file with the design finished, as it goes into the game or Steam.</param>
public abstract class DesignStore<T>(AppDataPaths paths, TrashBin trash, IOperationLog log, string noun, string finished = "textura.vtf")
    where T : OwnDesign
{
    private const string ThumbnailFile = "miniatura.png";

    private string TextureFile => finished;

    private string DesignFile => noun + ".json";

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        IgnoreReadOnlyProperties = true,
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>The page reads the list again when the mods change, also while one is being written: Windows does not replace a file that someone has open.</summary>
    private readonly Lock _gate = new();

    private string Root => Path.Combine(paths.Storage, noun + "s");

    private string FolderOf(T design) => Path.Combine(Root, design.Id);

    /// <summary>The last changed first. One that cannot be read is left out and said in the log, never deleted.</summary>
    public IReadOnlyList<T> List()
    {
        using var _ = _gate.EnterScope();
        if (!Directory.Exists(Root))
        {
            return [];
        }

        var found = new List<T>();
        foreach (var folder in Directory.EnumerateDirectories(Root))
        {
            var file = Path.Combine(folder, DesignFile);
            try
            {
                if (File.Exists(file) && JsonSerializer.Deserialize<T>(File.ReadAllText(file), Json) is { } design)
                {
                    found.Add(design with { Id = Path.GetFileName(folder) });
                }
            }
            catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
            {
                log.Warn(noun, $"No se pudo leer la {noun} guardada en {folder}: {ex.Message}");
            }
        }

        return [.. found.OrderByDescending(d => d.UpdatedAt)];
    }

    /// <param name="pictures">New pictures by file name; the ones it already had can be left out.</param>
    public void Save(T design, IReadOnlyDictionary<string, byte[]> pictures, byte[] texture, byte[] thumbnail)
    {
        ArgumentNullException.ThrowIfNull(design);
        ArgumentNullException.ThrowIfNull(pictures);
        using var _ = _gate.EnterScope();
        var folder = Directory.CreateDirectory(FolderOf(design)).FullName;
        foreach (var (name, bytes) in pictures)
        {
            AtomicFile.WriteAllBytes(Inside(folder, name) ?? throw new ModLoaderException(ErrorCode.InvalidPath, $"Nombre de imagen no válido: {name}"), bytes);
        }

        AtomicFile.WriteAllBytes(Path.Combine(folder, TextureFile), texture);
        AtomicFile.WriteAllBytes(Path.Combine(folder, ThumbnailFile), thumbnail);
        // From here on it is the new one; the pictures it no longer uses can go.
        AtomicFile.WriteAllText(Path.Combine(folder, DesignFile), JsonSerializer.Serialize(design, Json));
        var used = design.Files.Concat([DesignFile, TextureFile, ThumbnailFile]).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var left in Directory.EnumerateFiles(folder).Where(f => !used.Contains(Path.GetFileName(f))))
        {
            File.Delete(left);
        }
    }

    /// <summary>Writes down what the game has of it; everything else stays as it was saved.</summary>
    public T MarkUsed(T design, uint crc)
    {
        ArgumentNullException.ThrowIfNull(design);
        var used = design with { InGame = crc };
        using var _ = _gate.EnterScope();
        AtomicFile.WriteAllText(Path.Combine(FolderOf(design), DesignFile), JsonSerializer.Serialize(used, Json));
        return used;
    }

    public byte[]? Read(T design, string file)
    {
        ArgumentNullException.ThrowIfNull(design);
        using var _ = _gate.EnterScope();
        return Inside(FolderOf(design), file) is { } path && File.Exists(path) ? File.ReadAllBytes(path) : null;
    }

    /// <summary>Where the finished one is.</summary>
    public string FinishedPath(T design)
    {
        ArgumentNullException.ThrowIfNull(design);
        return Path.Combine(FolderOf(design), TextureFile);
    }

    public byte[]? Texture(T design) => Read(design, TextureFile);

    public byte[]? Thumbnail(T design) => Read(design, ThumbnailFile);

    public void Delete(T design)
    {
        ArgumentNullException.ThrowIfNull(design);
        using var _ = _gate.EnterScope();
        trash.Move(FolderOf(design), $"{noun} «{design.Name}»");
    }

    /// <summary>«Mi linterna», «Mi linterna 2»…</summary>
    public string FreeName(string wanted)
    {
        var taken = List().Select(d => d.Name).ToHashSet(StringComparer.CurrentCultureIgnoreCase);
        var name = wanted;
        for (var i = 2; taken.Contains(name); i++)
        {
            name = $"{wanted} {i}";
        }

        return name;
    }

    /// <summary>Null when the name would take it out of its folder: the file of a design can be edited by hand.</summary>
    private static string? Inside(string folder, string name) =>
        name.Length > 0 && name == Path.GetFileName(name) && name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 ? Path.Combine(folder, name) : null;
}
