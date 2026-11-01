using ModLoader.Core;

namespace ModLoader.Vpk;

public sealed record VpkCollision(string Path, string Winner, IReadOnlyList<string> Overridden);

public sealed record VpkMergeResult(int FileCount, long TotalBytes, IReadOnlyList<VpkCollision> Collisions);

/// <summary>
/// Merges several addon VPKs into one. Priority is explicit: the first input that contains a path wins,
/// and every collision is reported so the UI can show it before anything is written.
/// </summary>
public static class VpkMerger
{
    public static VpkMergeResult Plan(IReadOnlyList<string> inputsByPriority) => Build(inputsByPriority, out _);

    public static VpkMergeResult Merge(IReadOnlyList<string> inputsByPriority, string outputPath)
    {
        var result = Build(inputsByPriority, out var sources);
        VpkWriter.Write(outputPath, sources);
        return result;
    }

    private static VpkMergeResult Build(IReadOnlyList<string> inputs, out List<VpkSourceFile> sources)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        if (inputs.Count == 0)
        {
            throw new ModLoaderException(ErrorCode.NotFound, "No hay VPK para combinar.");
        }

        var winners = new Dictionary<string, (string Owner, VpkArchive Archive, VpkEntry Entry)>(StringComparer.OrdinalIgnoreCase);
        var losers = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var input in inputs)
        {
            var archive = VpkArchive.Open(input);
            var owner = Path.GetFileName(input);
            foreach (var entry in archive.Entries)
            {
                if (IsPerAddonMetadata(entry.Path))
                {
                    continue;
                }

                if (winners.ContainsKey(entry.Path))
                {
                    if (!losers.TryGetValue(entry.Path, out var list))
                    {
                        losers[entry.Path] = list = [];
                    }

                    list.Add(owner);
                }
                else
                {
                    winners[entry.Path] = (owner, archive, entry);
                }
            }
        }

        sources = [.. winners.Values.Select(w => VpkSourceFile.FromArchive(w.Archive, w.Entry))];
        var collisions = losers
            .Select(kv => new VpkCollision(kv.Key, winners[kv.Key].Owner, kv.Value))
            .OrderBy(c => c.Path, StringComparer.Ordinal)
            .ToList();
        return new VpkMergeResult(sources.Count, sources.Sum(s => s.Length), collisions);
    }

    /// <summary>Each addon's own addoninfo/addonimage are meaningless once merged and would only collide.</summary>
    public static bool IsPerAddonMetadata(string path) =>
        path is "addoninfo.txt" or "addonimage.jpg" or "addonimage.vtf" or "addonimage.png";
}
