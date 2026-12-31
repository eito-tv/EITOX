using ModLoader.Core;

namespace ModLoader.Vpk;

public sealed record VpkCollision(string Path, string Winner, IReadOnlyList<string> Overridden);

public sealed record VpkMergeResult(int FileCount, long TotalBytes, IReadOnlyList<VpkCollision> Collisions);

/// <summary>An input that has its say in some files of the ones under it: what reaches the merged VPK is made of both.</summary>
/// <param name="FileName">The input, without its folder.</param>
/// <param name="IsShared">The paths it works on; small files.</param>
/// <param name="Combine">Its contents (null when it does not bring that file) and the ones of the next input that does, in this order.</param>
public sealed record VpkBlend(string FileName, Func<string, bool> IsShared, Func<byte[]?, byte[], byte[]> Combine);

/// <summary>
/// Merges several addon VPKs into one. Priority is explicit: the first input that contains a path wins,
/// and every collision is reported so the UI can show it before anything is written.
/// </summary>
public static class VpkMerger
{
    /// <param name="leftOut">Input VPK path → internal paths of that input that must not reach the merged VPK.</param>
    public static VpkMergeResult Plan(IReadOnlyList<string> inputsByPriority, IReadOnlyDictionary<string, IReadOnlySet<string>>? leftOut = null, VpkBlend? blend = null) =>
        Build(inputsByPriority, leftOut, blend, out _);

    /// <param name="leftOut">Input VPK path → internal paths of that input that must not reach the merged VPK.</param>
    /// <param name="progress">Bytes written so far, out of <see cref="VpkMergeResult.TotalBytes"/>.</param>
    public static VpkMergeResult Merge(IReadOnlyList<string> inputsByPriority, string outputPath, IReadOnlyDictionary<string, IReadOnlySet<string>>? leftOut = null, IProgress<long>? progress = null, VpkBlend? blend = null)
    {
        var result = Build(inputsByPriority, leftOut, blend, out var sources);
        VpkWriter.Write(outputPath, sources, progress);
        return result;
    }

    private static VpkMergeResult Build(IReadOnlyList<string> inputs, IReadOnlyDictionary<string, IReadOnlySet<string>>? leftOut, VpkBlend? blend, out List<VpkSourceFile> sources)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        if (inputs.Count == 0)
        {
            throw new ModLoaderException(ErrorCode.NotFound, "No hay VPK para combinar.");
        }

        var winners = new Dictionary<string, (string Owner, VpkArchive Archive, VpkEntry Entry)>(StringComparer.OrdinalIgnoreCase);
        var losers = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        var blended = new Dictionary<string, VpkSourceFile>(StringComparer.OrdinalIgnoreCase);
        var isUnder = false; // the one that blends is already in
        foreach (var input in inputs)
        {
            var archive = VpkArchive.Open(input);
            var owner = Path.GetFileName(input);
            var skip = leftOut?.GetValueOrDefault(input);
            foreach (var entry in archive.Entries)
            {
                if (IsPerAddonMetadata(entry.Path) || skip?.Contains(entry.Path) == true)
                {
                    continue;
                }

                if (winners.TryGetValue(entry.Path, out var winner))
                {
                    if (IsShared(entry) && IsTheBlender(winner.Owner) && winner.Entry.TotalLength <= VpkArchive.MaxTextBytes && !blended.ContainsKey(entry.Path))
                    {
                        Blend(winner.Archive.ReadEntry(winner.Entry, VpkArchive.MaxTextBytes), entry, archive);
                        continue;
                    }

                    if (!losers.TryGetValue(entry.Path, out var list))
                    {
                        losers[entry.Path] = list = [];
                    }

                    list.Add(owner);
                }
                else
                {
                    winners[entry.Path] = (owner, archive, entry);
                    if (IsShared(entry))
                    {
                        Blend(null, entry, archive);
                    }
                }
            }

            isUnder |= IsTheBlender(owner);
        }

        bool IsTheBlender(string owner) => owner.Equals(blend?.FileName, StringComparison.OrdinalIgnoreCase);
        bool IsShared(VpkEntry entry) => isUnder && blend!.IsShared(entry.Path) && entry.TotalLength <= VpkArchive.MaxTextBytes;
        void Blend(byte[]? first, VpkEntry entry, VpkArchive archive) =>
            blended[entry.Path] = VpkSourceFile.FromBytes(entry.Path, blend!.Combine(first, archive.ReadEntry(entry, VpkArchive.MaxTextBytes)));

        sources = [.. winners.Values.Select(w => blended.GetValueOrDefault(w.Entry.Path) ?? VpkSourceFile.FromArchive(w.Archive, w.Entry))];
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
