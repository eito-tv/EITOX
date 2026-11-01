using System.Text.Json;
using ModLoader.Core;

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

    public OwnershipRegistry(AppDataPaths paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        _file = System.IO.Path.Combine(paths.Config, "ownership.json");
        var list = File.Exists(_file) ? JsonSerializer.Deserialize<List<OwnedItem>>(File.ReadAllText(_file), Json) ?? [] : [];
        _items = list.ToDictionary(i => i.Path, StringComparer.OrdinalIgnoreCase);
    }

    public IReadOnlyCollection<OwnedItem> Items => _items.Values;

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

    public PackageRecord? Package
    {
        get
        {
            try
            {
                return File.Exists(PackageFile) ? JsonSerializer.Deserialize<PackageRecord>(File.ReadAllText(PackageFile), Json) : null;
            }
            catch (JsonException)
            {
                return null;
            }
        }
    }

    public void SetPackage(PackageRecord? record)
    {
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
            try
            {
                return File.Exists(LocalCopiesFile) ? JsonSerializer.Deserialize<List<LocalCopyRecord>>(File.ReadAllText(LocalCopiesFile), Json) ?? [] : [];
            }
            catch (JsonException)
            {
                return [];
            }
        }
    }

    public void AddLocalCopy(LocalCopyRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        SaveLocalCopies([.. LocalCopies.Where(r => r.SourceId != record.SourceId), record with { LocalPath = System.IO.Path.GetFullPath(record.LocalPath) }]);
    }

    public void RemoveLocalCopy(string sourceId) => SaveLocalCopies([.. LocalCopies.Where(r => r.SourceId != sourceId)]);

    private void SaveLocalCopies(List<LocalCopyRecord> records) => AtomicFile.WriteAllText(LocalCopiesFile, JsonSerializer.Serialize(records, Json));

    private string LocalCopiesFile => System.IO.Path.Combine(System.IO.Path.GetDirectoryName(_file)!, "local-copies.json");

    private string PackageFile => System.IO.Path.Combine(System.IO.Path.GetDirectoryName(_file)!, "versus-package.json");

    private void Save() => AtomicFile.WriteAllText(_file, JsonSerializer.Serialize(_items.Values.ToList(), Json));
}
