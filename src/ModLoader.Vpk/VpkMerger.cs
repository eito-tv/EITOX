using ModLoader.Core;

namespace ModLoader.Vpk;

public sealed record VpkCollision(string Path, string Winner, IReadOnlyList<string> Overridden);

public sealed record VpkMergeResult(int FileCount, long TotalBytes, IReadOnlyList<VpkCollision> Collisions);

/// <summary>An input that has its say in some files of the ones under it: what reaches the merged VPK is made of both.</summary>
/// <param name="FileName">The input, without its folder.</param>
/// <param name="IsShared">The paths it works on; small files.</param>
/// <param name="Combine">Its contents (null when it does not bring that file) and the ones of the next input that does, in this order.</param>
public sealed record VpkBlend(string FileName, Func<string, bool> IsShared, Func<byte[]?, byte[], byte[]> Combine)
{
    /// <summary>Also in the files of the inputs over it, and its own never win: they are only for when no other brings them.</summary>
    public bool IsEverywhere { get; init; }

    /// <summary>It only works when it brings this file.</summary>
    public string? OnlyWith { get; init; }

    /// <summary>The files over this size are left as they are.</summary>
    public int Largest { get; init; } = VpkArchive.MaxTextBytes;
}

/// <summary>
/// Merges several addon VPKs into one. Priority is explicit: the first input that contains a path wins,
/// and every collision is reported so the UI can show it before anything is written.
/// </summary>
public static class VpkMerger
{
    /// <param name="leftOut">Input VPK path → internal paths of that input that must not reach the merged VPK.</param>
    public static VpkMergeResult Plan(IReadOnlyList<string> inputsByPriority, IReadOnlyDictionary<string, IReadOnlySet<string>>? leftOut = null, IReadOnlyList<VpkBlend>? blends = null) =>
        Build(inputsByPriority, leftOut, blends, out _);

    /// <param name="leftOut">Input VPK path → internal paths of that input that must not reach the merged VPK.</param>
    /// <param name="progress">Bytes written so far, out of <see cref="VpkMergeResult.TotalBytes"/>.</param>
    public static VpkMergeResult Merge(IReadOnlyList<string> inputsByPriority, string outputPath, IReadOnlyDictionary<string, IReadOnlySet<string>>? leftOut = null, IProgress<long>? progress = null, IReadOnlyList<VpkBlend>? blends = null)
    {
        var result = Build(inputsByPriority, leftOut, blends, out var sources);
        VpkWriter.Write(outputPath, sources, progress);
        return result;
    }

    private static VpkMergeResult Build(IReadOnlyList<string> inputs, IReadOnlyDictionary<string, IReadOnlySet<string>>? leftOut, IReadOnlyList<VpkBlend>? blends, out List<VpkSourceFile> sources)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        if (inputs.Count == 0)
        {
            throw new ModLoaderException(ErrorCode.NotFound, "No hay VPK para combinar.");
        }

        var winners = new Dictionary<string, (string Owner, int At, VpkArchive Archive, VpkEntry Entry)>(StringComparer.OrdinalIgnoreCase);
        var losers = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        var blended = new Dictionary<string, VpkSourceFile>(StringComparer.OrdinalIgnoreCase);
        // Each one with its place.
        var active = (blends ?? []).Select(b => (Blend: b, At: inputs.ToList().FindIndex(i => Path.GetFileName(i).Equals(b.FileName, StringComparison.OrdinalIgnoreCase))))
            .Where(b => b.At >= 0 && (b.Blend.OnlyWith is not { } needed || VpkArchive.Open(inputs[b.At]).Find(needed) is not null)).ToList();
        for (var i = 0; i < inputs.Count; i++)
        {
            var input = inputs[i];
            var archive = VpkArchive.Open(input);
            var owner = Path.GetFileName(input);
            var skip = leftOut?.GetValueOrDefault(input);
            foreach (var entry in archive.Entries)
            {
                if (IsPerAddonMetadata(entry.Path) || skip?.Contains(entry.Path) == true)
                {
                    continue;
                }

                var (blend, at) = active.FirstOrDefault(b => (b.Blend.IsEverywhere || i >= b.At) && b.Blend.IsShared(entry.Path) && entry.TotalLength <= b.Blend.Largest);
                if (winners.TryGetValue(entry.Path, out var winner))
                {
                    if (blend is not null && i != at && winner.At == at && winner.Entry.TotalLength <= blend.Largest && !blended.ContainsKey(entry.Path))
                    {
                        Blend(blend, winner.Archive.ReadEntry(winner.Entry, blend.Largest), entry, archive);
                        continue;
                    }

                    if (blend is { IsEverywhere: true } && i == at)
                    {
                        continue; // nothing of a mod is lost
                    }

                    if (!losers.TryGetValue(entry.Path, out var list))
                    {
                        losers[entry.Path] = list = [];
                    }

                    list.Add(owner);
                }
                else
                {
                    winners[entry.Path] = (owner, i, archive, entry);
                    if (blend is not null && i != at)
                    {
                        Blend(blend, null, entry, archive);
                    }
                }
            }
        }

        void Blend(VpkBlend blend, byte[]? first, VpkEntry entry, VpkArchive archive) =>
            blended[entry.Path] = VpkSourceFile.FromBytes(entry.Path, blend.Combine(first, archive.ReadEntry(entry, blend.Largest)));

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
