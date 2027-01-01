using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using ModLoader.Core;
using ModLoader.Logging;

namespace ModLoader.Backup;

public sealed record BackupEntry(string OriginalPath, bool Existed, string? Sha256, string? StoredName);

/// <summary>The mods that were in the game, and those that had been switched off in addonlist.txt because the package already carried them.</summary>
public sealed record PackageNote(IReadOnlyList<string> ModIds, IReadOnlyList<string> SwitchedOff);

public sealed record BackupSet(string Id, string Label, DateTimeOffset CreatedAt, bool IsBaseline, List<BackupEntry> Entries)
{
    internal const string Before = "Antes de: ";

    /// <summary>What was in the game then. The package is too big to be copied: with this it is made again. Null when it was not noted.</summary>
    public PackageNote? Package { get; init; }

    /// <summary>The change this copy was made before: «Poner mods en el juego».</summary>
    [JsonIgnore]
    public string Change => Label.StartsWith(Before, StringComparison.Ordinal) ? Label[Before.Length..] : Label;
}

/// <summary>
/// Content-verified file snapshots. Every snapshot stores the exact bytes and SHA-256 of each file
/// (or the fact it did not exist), so a restore returns the previous state and proves it by hash.
/// </summary>
public sealed class BackupStore
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    /// <summary>What the changes were called up to EITOX 0.6.0, and how the player knows them now. Those copies are still on their disk.</summary>
    private static readonly (string Old, string Plain)[] Renamed =
    [
        ("Montar ruta de carga", "Poner mods en el juego"),
        ("Desmontar ruta de carga", "Quitar los mods del juego"),
        ("Configurar spray", "Usar un spray"),
        ("Instalar spray ", "Guardar spray "),
        ("Instalar como local ", "Poner suelto "),
        ("Quitar copia local ", "Quitar suelto "),
        ("Desinstalar ", "Borrar "),
        ("Restaurar originales", "Volver al juego original"),
        ("Empezar de cero", "Volver al juego original"),
        ("Restaurar respaldo ", "Volver a la copia "),
        ("Restaurar marcas del paquete Versus", "Arreglar el paquete"),
        ("Limpiar restos de versiones anteriores de ModLoader", "Limpiar restos de una versión anterior"),
    ];

    private readonly string _root;
    private readonly IOperationLog _log;
    private readonly TrashBin _trash;

    public BackupStore(AppDataPaths paths, IOperationLog log, TrashBin trash)
    {
        ArgumentNullException.ThrowIfNull(paths);
        _root = paths.Backups;
        _log = log;
        _trash = trash;
    }

    public BackupSet Snapshot(string label, IEnumerable<string> files, bool isBaseline = false, PackageNote? package = null)
    {
        ArgumentNullException.ThrowIfNull(files);
        var id = $"{DateTimeOffset.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)}-{Guid.NewGuid().ToString("N")[..8]}";
        var dir = Path.Combine(_root, id);
        Directory.CreateDirectory(dir);
        var entries = new List<BackupEntry>();
        var index = 0;
        foreach (var file in files.Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (File.Exists(file))
            {
                var stored = $"{index++:D4}_{Path.GetFileName(file)}";
                File.Copy(file, Path.Combine(dir, stored));
                var hash = AtomicFile.Sha256(file);
                if (AtomicFile.Sha256(Path.Combine(dir, stored)) != hash)
                {
                    throw new ModLoaderException(ErrorCode.IntegrityMismatch, $"La copia de seguridad de '{file}' no coincide con el original.");
                }

                entries.Add(new BackupEntry(file, true, hash, stored));
            }
            else
            {
                entries.Add(new BackupEntry(file, false, null, null));
            }
        }

        var set = new BackupSet(id, label, DateTimeOffset.Now, isBaseline, entries) { Package = package };
        AtomicFile.WriteAllText(Path.Combine(dir, "manifest.json"), JsonSerializer.Serialize(set, Json));
        _log.Info("backup", $"Respaldo '{label}' creado ({entries.Count} archivo(s)).", new Dictionary<string, string> { ["id"] = id });
        return set;
    }

    /// <summary>Keeps one pristine copy of game files the first time ModLoader ever touches them.</summary>
    public void EnsureBaseline(IEnumerable<string> files)
    {
        ArgumentNullException.ThrowIfNull(files);
        var covered = List().Where(s => s.IsBaseline).SelectMany(s => s.Entries).Select(e => e.OriginalPath).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var missing = files.Select(Path.GetFullPath).Where(f => !covered.Contains(f)).ToList();
        if (missing.Count > 0)
        {
            Snapshot("Estado original", missing, isBaseline: true);
        }
    }

    public IReadOnlyList<BackupSet> List()
    {
        var result = new List<BackupSet>();
        foreach (var manifest in Directory.EnumerateFiles(_root, "manifest.json", SearchOption.AllDirectories))
        {
            try
            {
                if (JsonSerializer.Deserialize<BackupSet>(File.ReadAllText(manifest), Json) is { } set)
                {
                    result.Add(set with { Label = PlainName(set.Label) });
                }
            }
            catch (JsonException ex)
            {
                _log.Error("backup", $"Manifiesto ilegible: {manifest}", ex);
            }
        }

        return [.. result.OrderByDescending(s => s.CreatedAt)];
    }

    public BackupSet? Find(string id) => List().FirstOrDefault(s => s.Id == id);

    private static string PlainName(string label)
    {
        var start = label.StartsWith(BackupSet.Before, StringComparison.Ordinal) ? BackupSet.Before.Length : 0;
        foreach (var (old, plain) in Renamed)
        {
            if (label.AsSpan(start).StartsWith(old, StringComparison.Ordinal))
            {
                return label[..start] + plain + label[(start + old.Length)..];
            }
        }

        return label;
    }

    /// <summary>Returns every file in the set to its recorded state. Files that did not exist are moved to the trash.</summary>
    public void Restore(BackupSet set, Func<string, bool>? filter = null)
    {
        ArgumentNullException.ThrowIfNull(set);
        var dir = Path.Combine(_root, set.Id);
        foreach (var entry in set.Entries.Where(e => filter?.Invoke(e.OriginalPath) ?? true))
        {
            if (entry.Existed)
            {
                var stored = Path.Combine(dir, entry.StoredName!);
                if (AtomicFile.Sha256(stored) != entry.Sha256)
                {
                    throw new ModLoaderException(ErrorCode.IntegrityMismatch, $"La copia de «{entry.OriginalPath}» está dañada: no la usamos.");
                }

                AtomicFile.WriteAllBytes(entry.OriginalPath, File.ReadAllBytes(stored));
                if (AtomicFile.Sha256(entry.OriginalPath) != entry.Sha256)
                {
                    throw new ModLoaderException(ErrorCode.IntegrityMismatch, $"La restauración de '{entry.OriginalPath}' no se pudo verificar.");
                }
            }
            else if (File.Exists(entry.OriginalPath))
            {
                _trash.Move(entry.OriginalPath, $"restauración {set.Label}");
            }
        }

        _log.Info("backup", $"Respaldo '{set.Label}' restaurado.", new Dictionary<string, string> { ["id"] = set.Id });
    }

    /// <summary>
    /// Removes old non-baseline sets beyond <paramref name="keep"/>. Baselines and the sets listed in
    /// <paramref name="protectedIds"/> (backups of pending transactions) are never pruned.
    /// </summary>
    public int Prune(int keep, IReadOnlySet<string>? protectedIds = null)
    {
        var old = List().Where(s => !s.IsBaseline).Skip(keep).Where(s => protectedIds?.Contains(s.Id) != true).ToList();
        foreach (var s in old)
        {
            Directory.Delete(Path.Combine(_root, s.Id), recursive: true);
        }

        return old.Count;
    }
}
