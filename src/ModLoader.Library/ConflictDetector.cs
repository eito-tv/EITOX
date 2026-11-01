using ModLoader.Core;
using ModLoader.Vpk;

namespace ModLoader.Library;

public enum ConflictKind
{
    Model,
    Material,
    Sound,
    Script,
    Particle,
    Interface,
    Map,
    Other,
}

public sealed record FileConflict(string InternalPath, ConflictKind Kind, IReadOnlyList<string> ModIds);

public sealed record DuplicateGroup(string Sha256, long SizeBytes, IReadOnlyList<string> ModIds);

/// <summary>Finds mods that replace the same game file, and byte-identical VPKs installed twice.</summary>
public static class ConflictDetector
{
    /// <summary>Paths every addon ships or the engine merges by design; overlapping on them is not a conflict.</summary>
    public static bool IsBenign(string path) =>
        VpkMerger.IsPerAddonMetadata(path)
        || path.StartsWith("soundcache/", StringComparison.Ordinal)
        || path.StartsWith("missions/", StringComparison.Ordinal)
        || path.StartsWith("materials/vgui/maps/", StringComparison.Ordinal);

    public static IReadOnlyList<FileConflict> FindConflicts(IEnumerable<ModRecord> mods)
    {
        ArgumentNullException.ThrowIfNull(mods);
        var owners = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var mod in mods.Where(m => m.IsValid))
        {
            VpkArchive archive;
            try
            {
                archive = VpkArchive.Open(mod.FullPath);
            }
            catch (Exception ex) when (ex is ModLoaderException or IOException)
            {
                continue;
            }

            foreach (var entry in archive.Entries)
            {
                if (IsBenign(entry.Path))
                {
                    continue;
                }

                if (!owners.TryGetValue(entry.Path, out var list))
                {
                    owners[entry.Path] = list = [];
                }

                if (!list.Contains(mod.Id))
                {
                    list.Add(mod.Id);
                }
            }
        }

        return [.. owners.Where(kv => kv.Value.Count > 1)
            .Select(kv => new FileConflict(kv.Key, Classify(kv.Key), kv.Value))
            .OrderBy(c => c.Kind).ThenBy(c => c.InternalPath, StringComparer.Ordinal)];
    }

    public static ConflictKind Classify(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        var ext = Path.GetExtension(path);
        return ext switch
        {
            ".mdl" or ".vvd" or ".vtx" or ".phy" or ".ani" => ConflictKind.Model,
            ".vtf" or ".vmt" when path.StartsWith("materials/vgui/", StringComparison.Ordinal) => ConflictKind.Interface,
            ".vtf" or ".vmt" => ConflictKind.Material,
            ".wav" or ".mp3" => ConflictKind.Sound,
            ".nut" or ".nuc" => ConflictKind.Script,
            ".pcf" => ConflictKind.Particle,
            ".res" or ".ttf" => ConflictKind.Interface,
            ".bsp" or ".nav" => ConflictKind.Map,
            _ when path.StartsWith("resource/", StringComparison.Ordinal) => ConflictKind.Interface,
            _ when path.StartsWith("scripts/", StringComparison.Ordinal) => ConflictKind.Script,
            _ => ConflictKind.Other,
        };
    }

    /// <summary>Hashes only files whose size collides with another file, so large libraries stay fast.</summary>
    public static IReadOnlyList<DuplicateGroup> FindDuplicates(IEnumerable<ModRecord> mods, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(mods);
        var groups = new List<DuplicateGroup>();
        foreach (var bySize in mods.GroupBy(m => m.SizeBytes).Where(g => g.Count() > 1))
        {
            foreach (var byHash in bySize.GroupBy(m =>
                     {
                         cancellationToken.ThrowIfCancellationRequested();
                         return AtomicFile.Sha256(m.FullPath);
                     }).Where(g => g.Count() > 1))
            {
                groups.Add(new DuplicateGroup(byHash.Key, bySize.Key, [.. byHash.Select(m => m.Id)]));
            }
        }

        return groups;
    }
}
