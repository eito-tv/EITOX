using System.Text.Json;
using ModLoader.Core;

namespace ModLoader.Install;

public sealed record OwnedItem(string Path, string? Sha256, string Kind, DateTimeOffset CreatedAt);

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

    private void Save() => AtomicFile.WriteAllText(_file, JsonSerializer.Serialize(_items.Values.ToList(), Json));
}
