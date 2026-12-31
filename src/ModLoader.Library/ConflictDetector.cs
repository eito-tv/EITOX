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

/// <summary>Mods that ship different pieces (.mdl, .vvd, .vtx…) of the same model: combined, the pieces may not match.</summary>
public sealed record ModelMix(string Model, IReadOnlyList<string> ModIds, IReadOnlyList<string> Parts);

/// <summary>
/// Every file several mods ship, split by content: <see cref="Different"/> are real conflicts (only one version survives),
/// <see cref="Identical"/> are harmless, <see cref="ModelMixes"/> are potential conflicts between pieces of one model.
/// </summary>
public sealed record SharedFiles(IReadOnlyList<FileConflict> Different, IReadOnlyList<FileConflict> Identical, IReadOnlyList<ModelMix> ModelMixes);

/// <summary>Finds mods that replace the same game file, and byte-identical VPKs installed twice.</summary>
public static class ConflictDetector
{
    /// <summary>Paths every addon ships or the engine merges by design; overlapping on them is not a conflict.</summary>
    public static bool IsBenign(string path) =>
        VpkMerger.IsPerAddonMetadata(path)
        || path.StartsWith("soundcache/", StringComparison.Ordinal)
        || path.StartsWith("missions/", StringComparison.Ordinal)
        || path.StartsWith("materials/vgui/maps/", StringComparison.Ordinal);

    /// <summary>Files shipped by several mods with different content (identical copies are not a conflict).</summary>
    public static IReadOnlyList<FileConflict> FindConflicts(IEnumerable<ModRecord> mods) => Analyze(mods).Different;

    /// <summary>Compares every shared file by CRC and size (read from the VPK directories; no file data is loaded).</summary>
    public static SharedFiles Analyze(IEnumerable<ModRecord> mods)
    {
        ArgumentNullException.ThrowIfNull(mods);
        var owners = new Dictionary<string, List<(string Mod, uint Crc, long Length)>>(StringComparer.Ordinal);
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
                // The player's crosshair is put into the file of the other mod, and the weapons of the other mod win over the ones that
                // come with the flashlight: nothing is lost.
                if (IsBenign(entry.Path) || (EitoxAddons.IsCompanion(mod.Id) && (entry.Path == HudCrosshair.LayoutPath || WeaponLight.IsHeld(entry.Path))))
                {
                    continue;
                }

                if (!owners.TryGetValue(entry.Path, out var list))
                {
                    owners[entry.Path] = list = [];
                }

                if (list.All(o => o.Mod != mod.Id))
                {
                    list.Add((mod.Id, entry.Crc, entry.TotalLength));
                }
            }
        }

        var shared = owners.Where(kv => kv.Value.Count > 1).ToList();
        var identical = shared.Where(kv => IsIdentical(kv.Value)).ToList();
        return new SharedFiles(Build(shared.Except(identical)), Build(identical), FindModelMixes(owners));
    }

    private static bool IsIdentical(List<(string Mod, uint Crc, long Length)> copies) =>
        copies.Select(o => (o.Crc, o.Length)).Distinct().Count() == 1;

    private static IReadOnlyList<FileConflict> Build(IEnumerable<KeyValuePair<string, List<(string Mod, uint Crc, long Length)>>> items) =>
        [.. items.Select(kv => new FileConflict(kv.Key, Classify(kv.Key), [.. kv.Value.Select(o => o.Mod)]))
            .OrderBy(c => c.Kind).ThenBy(c => c.InternalPath, StringComparer.Ordinal)];

    /// <summary>Extensions of the pieces that make up one compiled model; they must come from the same build.</summary>
    private static readonly string[] ModelParts = [".dx90.vtx", ".dx80.vtx", ".sw.vtx", ".vtx", ".vvd", ".phy", ".mdl"];

    public static string? ModelStem(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        var part = ModelParts.FirstOrDefault(p => path.EndsWith(p, StringComparison.Ordinal));
        return part is null || !path.StartsWith("models/", StringComparison.Ordinal) ? null : path[..^part.Length];
    }

    /// <summary>
    /// Two mods give pieces of the same model but not the same set of pieces, and nothing guarantees they come from one
    /// build (the pieces they share differ, or they share none): depending on the load order the game may combine pieces of
    /// both, which shows a broken model ("Error Vertex File").
    /// </summary>
    private static List<ModelMix> FindModelMixes(Dictionary<string, List<(string Mod, uint Crc, long Length)>> owners)
    {
        var mixes = new List<ModelMix>();
        foreach (var model in owners.Where(kv => ModelStem(kv.Key) is not null).GroupBy(kv => ModelStem(kv.Key)!, StringComparer.Ordinal))
        {
            var byMod = model.SelectMany(kv => kv.Value.Select(o => (o.Mod, Path: kv.Key))).GroupBy(x => x.Mod)
                .ToDictionary(g => g.Key, g => g.Select(x => x.Path).ToHashSet(StringComparer.Ordinal));
            if (byMod.Count < 2 || byMod.Values.All(s => s.SetEquals(byMod.Values.First())))
            {
                continue;
            }

            var sharedPieces = model.Where(kv => kv.Value.Count > 1).ToList();
            if (sharedPieces.Count == 0 || sharedPieces.Any(kv => !IsIdentical(kv.Value)))
            {
                mixes.Add(new ModelMix(model.Key + ".mdl", [.. byMod.Keys.Order(StringComparer.Ordinal)], [.. model.Select(kv => kv.Key).Order(StringComparer.Ordinal)]));
            }
        }

        return mixes;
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
