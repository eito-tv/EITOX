using System.Collections.Concurrent;
using System.Text.Json;
using ModLoader.Core;
using ModLoader.Logging;

namespace ModLoader.Install;

public sealed record OwnedItem(string Path, string? Sha256, string Kind, DateTimeOffset CreatedAt);

/// <summary>
/// ModLoader's own copy of the Versus package description, kept outside the game folder. It identifies the package by size
/// and write time (hashing a multi-GB pak on every check would be too slow) when the marker in the game folder is lost.
/// </summary>
public sealed record PackageRecord(string PakPath, long Length, DateTime WriteUtc, List<string> ModIds, List<string> DisabledKeys)
{
    public bool Matches(string pakPath)
    {
        if (!string.Equals(System.IO.Path.GetFullPath(pakPath), PakPath, StringComparison.OrdinalIgnoreCase) || !File.Exists(pakPath))
        {
            return false;
        }

        var fi = new FileInfo(pakPath);
        return fi.Length == Length && fi.LastWriteTimeUtc == WriteUtc;
    }
}

/// <summary>
/// A Workshop mod EITOX copied into addons/ as a local addon. <see cref="SourceWasEnabled"/> is the Workshop entry's
/// addonlist.txt state before the copy, given back when the copy is removed.
/// </summary>
public sealed record LocalCopyRecord(string SourceId, string SourceKey, string LocalPath, string LocalKey, string Sha256, bool? SourceWasEnabled, DateTimeOffset CreatedAt);

/// <summary>Every file or folder ModLoader creates inside the game is recorded here. Nothing else may be removed by ModLoader without explicit confirmation.</summary>
public sealed class OwnershipRegistry
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    private readonly string _file;
    private readonly Dictionary<string, OwnedItem> _items;
    private readonly IOperationLog? _log;

    public OwnershipRegistry(AppDataPaths paths, IOperationLog? log = null)
    {
        _log = log;
        ArgumentNullException.ThrowIfNull(paths);
        _file = System.IO.Path.Combine(paths.Config, "ownership.json");
        _items = (Read<List<OwnedItem>>(_file) ?? []).ToDictionary(i => i.Path, StringComparer.OrdinalIgnoreCase);
        _ = Package; // the side files are checked now too, so startup and Diagnostics know before any operation
        _ = LocalCopies;
    }

    public IReadOnlyCollection<OwnedItem> Items => _items.Values;

    /// <summary>Damaged record files (full path → the copy kept aside). While any, nothing here is written (#26).</summary>
    public IReadOnlyDictionary<string, string> Damaged => _damaged;

    private readonly ConcurrentDictionary<string, string> _damaged = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Throws while a record file is damaged: it is never treated as empty nor overwritten (#26).</summary>
    public void EnsureWritable()
    {
        if (!_damaged.IsEmpty)
        {
            throw new ModLoaderException(ErrorCode.InvalidFormat,
                $"El registro de EITOX está dañado ({string.Join(", ", _damaged.Keys.Select(System.IO.Path.GetFileName))}). Hasta resolverlo no se instala, desinstala, monta ni desmonta nada. " +
                $"Se guardó una copia en {string.Join(", ", _damaged.Values)}. Abre Diagnóstico para reconstruirlo.");
        }
    }

    /// <summary>
    /// Diagnostics repair (user-confirmed): starts the damaged files again, empty. Their copies stay aside. Safe because this
    /// registry only allows EITOX to remove what it created: with less in it, EITOX removes less, never more.
    /// </summary>
    public void ResetDamaged()
    {
        foreach (var file in _damaged.Keys.ToList())
        {
            if (file.Equals(PackageFile, StringComparison.OrdinalIgnoreCase))
            {
                File.Delete(file);
            }
            else
            {
                if (file.Equals(_file, StringComparison.OrdinalIgnoreCase))
                {
                    _items.Clear();
                }

                AtomicFile.WriteAllText(file, "[]");
            }

            _damaged.TryRemove(file, out _);
            _log?.Warn("ownership", $"Registro reiniciado: {file}.");
        }
    }

    private T? Read<T>(string file)
        where T : class => Parse<T>(file, ReadText(file));

    private static string? ReadText(string file) => File.Exists(file) ? File.ReadAllText(file) : null;

    private T? Parse<T>(string file, string? text)
        where T : class
    {
        if (text is null)
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<T>(text, Json);
        }
        catch (JsonException ex)
        {
            _damaged.GetOrAdd(file, f =>
            {
                var copy = AtomicFile.KeepDamagedCopy(f);
                _log?.Error("ownership", $"Registro de EITOX dañado: {f}. Copia en {copy}.", ex);
                return copy;
            });
            return null;
        }
    }

    public void Register(string path, string kind)
    {
        var full = System.IO.Path.GetFullPath(path);
        var hash = File.Exists(full) ? AtomicFile.Sha256(full) : null;
        _items[full] = new OwnedItem(full, hash, kind, DateTimeOffset.Now);
        Save();
    }

    public void Unregister(string path)
    {
        if (_items.Remove(System.IO.Path.GetFullPath(path)))
        {
            Save();
        }
    }

    /// <summary>True when ModLoader created the item and (for files) it is still byte-identical to what was written.</summary>
    public bool IsOwnedUnchanged(string path)
    {
        var full = System.IO.Path.GetFullPath(path);
        if (!_items.TryGetValue(full, out var item))
        {
            return false;
        }

        return item.Sha256 is null ? Directory.Exists(full) : File.Exists(full) && AtomicFile.Sha256(full) == item.Sha256;
    }

    public bool IsOwned(string path) => _items.ContainsKey(System.IO.Path.GetFullPath(path));

    // The two side records are read many times per action (every mount-state query); each is parsed again only when its
    // text changed, so a CLI or a shortcut writing it from another process is still seen. The key is the content, not the
    // write time and length (P-7): FAT keeps the time in 2 s steps, so a same-length rewrite within 2 s looked unchanged.
    // These files are a few KB: reading them is cheap, parsing them is what the cache saves.
    private (string? Text, PackageRecord? Value)? _package;
    private (string? Text, IReadOnlyList<LocalCopyRecord> Value)? _localCopies;

    public PackageRecord? Package
    {
        get
        {
            var text = ReadText(PackageFile);
            if (_package is { } cached && cached.Text == text)
            {
                return cached.Value;
            }

            var value = Parse<PackageRecord>(PackageFile, text);
            _package = (text, value);
            return value;
        }
    }

    public void SetPackage(PackageRecord? record)
    {
        EnsureWritable();
        if (record is null)
        {
            if (File.Exists(PackageFile))
            {
                File.Delete(PackageFile);
            }

            return;
        }

        AtomicFile.WriteAllText(PackageFile, JsonSerializer.Serialize(record with { PakPath = System.IO.Path.GetFullPath(record.PakPath) }, Json));
    }

    public IReadOnlyList<LocalCopyRecord> LocalCopies
    {
        get
        {
            var text = ReadText(LocalCopiesFile);
            if (_localCopies is { } cached && cached.Text == text)
            {
                return cached.Value;
            }

            IReadOnlyList<LocalCopyRecord> value = Parse<List<LocalCopyRecord>>(LocalCopiesFile, text) ?? [];
            _localCopies = (text, value);
            return value;
        }
    }

    public void AddLocalCopy(LocalCopyRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        SaveLocalCopies([.. LocalCopies.Where(r => r.SourceId != record.SourceId), record with { LocalPath = System.IO.Path.GetFullPath(record.LocalPath) }]);
    }

    public void RemoveLocalCopy(string sourceId) => SaveLocalCopies([.. LocalCopies.Where(r => r.SourceId != sourceId)]);

    private void SaveLocalCopies(List<LocalCopyRecord> records)
    {
        EnsureWritable();
        AtomicFile.WriteAllText(LocalCopiesFile, JsonSerializer.Serialize(records, Json));
    }

    private string LocalCopiesFile => System.IO.Path.Combine(System.IO.Path.GetDirectoryName(_file)!, "local-copies.json");

    private string PackageFile => System.IO.Path.Combine(System.IO.Path.GetDirectoryName(_file)!, "versus-package.json");

    private void Save()
    {
        EnsureWritable();
        AtomicFile.WriteAllText(_file, JsonSerializer.Serialize(_items.Values.ToList(), Json));
    }
}
