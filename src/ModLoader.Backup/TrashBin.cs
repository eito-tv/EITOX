using System.Globalization;
using System.Text.Json;
using ModLoader.Core;
using ModLoader.Logging;

namespace ModLoader.Backup;

public sealed record TrashItem(string Id, string OriginalPath, string Reason, DateTimeOffset DeletedAt, bool IsDirectory);

/// <summary>ModLoader never deletes permanently on its own: removed files go here and can be put back.</summary>
public sealed class TrashBin
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    private readonly string _root;
    private readonly IOperationLog _log;

    public TrashBin(AppDataPaths paths, IOperationLog log)
    {
        ArgumentNullException.ThrowIfNull(paths);
        _root = paths.Trash;
        _log = log;
    }

    public TrashItem Move(string path, string reason)
    {
        var full = Path.GetFullPath(path);
        var isDir = Directory.Exists(full);
        if (!isDir && !File.Exists(full))
        {
            throw new ModLoaderException(ErrorCode.NotFound, $"No existe '{full}'.");
        }

        var id = $"{DateTimeOffset.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)}-{Guid.NewGuid().ToString("N")[..8]}";
        var slot = Path.Combine(_root, id);
        Directory.CreateDirectory(slot);
        var target = Path.Combine(slot, Path.GetFileName(full));
        MoveAcrossVolumes(full, target, isDir);

        var item = new TrashItem(id, full, reason, DateTimeOffset.Now, isDir);
        AtomicFile.WriteAllText(Path.Combine(slot, "item.json"), JsonSerializer.Serialize(item, Json));
        _log.Info("trash", $"Movido a la papelera: {full}", new Dictionary<string, string> { ["reason"] = reason, ["id"] = id });
        return item;
    }

    public IReadOnlyList<TrashItem> List() =>
        [.. Directory.EnumerateFiles(_root, "item.json", SearchOption.AllDirectories)
            .Select(f => JsonSerializer.Deserialize<TrashItem>(File.ReadAllText(f), Json))
            .OfType<TrashItem>()
            .OrderByDescending(i => i.DeletedAt)];

    /// <summary>Puts an item back. Refuses to overwrite something that now occupies the original path.</summary>
    public void RestoreItem(TrashItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (File.Exists(item.OriginalPath) || Directory.Exists(item.OriginalPath))
        {
            throw new ModLoaderException(ErrorCode.Conflict, $"Ya existe '{item.OriginalPath}'; no se sobrescribe.");
        }

        var slot = Path.Combine(_root, item.Id);
        Directory.CreateDirectory(Path.GetDirectoryName(item.OriginalPath)!);
        MoveAcrossVolumes(Path.Combine(slot, Path.GetFileName(item.OriginalPath)), item.OriginalPath, item.IsDirectory);
        Directory.Delete(slot, recursive: true);
        _log.Info("trash", $"Restaurado desde la papelera: {item.OriginalPath}");
    }

    /// <summary>Permanent deletion. Only callable after explicit user confirmation in the UI/CLI.</summary>
    public void PurgeItem(TrashItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        Directory.Delete(Path.Combine(_root, item.Id), recursive: true);
        _log.Warn("trash", $"Eliminado definitivamente: {item.OriginalPath}");
    }

    private static void MoveAcrossVolumes(string source, string target, bool isDir)
    {
        if (isDir)
        {
            if (string.Equals(Path.GetPathRoot(source), Path.GetPathRoot(target), StringComparison.OrdinalIgnoreCase))
            {
                Directory.Move(source, target);
            }
            else
            {
                CopyDirectory(source, target);
                Directory.Delete(source, recursive: true);
            }
        }
        else
        {
            AtomicFile.ClearReadOnly(source);
            File.Move(source, target);
        }
    }

    private static void CopyDirectory(string source, string target)
    {
        Directory.CreateDirectory(target);
        foreach (var file in Directory.EnumerateFiles(source))
        {
            File.Copy(file, Path.Combine(target, Path.GetFileName(file)));
        }

        foreach (var dir in Directory.EnumerateDirectories(source))
        {
            CopyDirectory(dir, Path.Combine(target, Path.GetFileName(dir)));
        }
    }
}
