using ModLoader.Core;
using ModLoader.Library;
using ModLoader.Vpk;

namespace ModLoader.Install;

public sealed record ExcludedMod(ModRecord Mod, string Reason);

/// <summary>Mods that ship the same game files. <see cref="Winner"/> is the one whose files end up in the package.</summary>
public sealed record ConflictGroup(IReadOnlyList<ModRecord> Mods, IReadOnlyList<FileConflict> Files, ModRecord Winner)
{
    public IReadOnlyList<ConflictKind> Kinds => [.. Files.Select(f => f.Kind).Distinct().Order()];

    /// <summary>Plain-language consequence of the overlap, by the kind of files involved.</summary>
    public string Consequence
    {
        get
        {
            var losers = string.Join(", ", Mods.Where(m => m.Id != Winner.Id).Select(m => m.DisplayTitle));
            var parts = new List<string> { $"Se usará la versión de «{Winner.DisplayTitle}»; de «{losers}» se pierden esos {Files.Count} archivo(s)." };
            if (Kinds.Contains(ConflictKind.Model) && Kinds.Contains(ConflictKind.Material))
            {
                parts.Add("Mezclar el modelo de uno con las texturas de otro puede verse mal (texturas moradas, negras o desplazadas).");
            }
            else if (Kinds.Contains(ConflictKind.Model))
            {
                parts.Add("Solo se verá uno de los modelos; animaciones o texturas pensadas para el otro pueden no encajar.");
            }

            if (Kinds.Contains(ConflictKind.Sound))
            {
                parts.Add("Sonará la versión del mod ganador.");
            }

            if (Kinds.Contains(ConflictKind.Interface) || Kinds.Contains(ConflictKind.Script))
            {
                parts.Add("Si son archivos de interfaz o scripts, mezclarlos puede descolocar o romper el HUD o los menús.");
            }

            return string.Join(" ", parts);
        }
    }
}

/// <summary>
/// Everything that will happen to the Versus package, computed before writing anything: what goes in and in which priority
/// (first wins every shared file), what is left out and why, and every file overlap with its winner.
/// </summary>
public sealed record VersusPlan(
    IReadOnlyList<ModRecord> Included,
    IReadOnlyList<ExcludedMod> Excluded,
    IReadOnlyList<ConflictGroup> Conflicts,
    IReadOnlyList<ModRecord> Disable,
    long TotalBytes)
{
    // The two package size thresholds live only here (N-1, #11); the interface, the desktop shortcut and the CLI read them
    // from this record. Decided by Eito on 2026-11-26: warn from 2 GB, block only above the format's limit.

    /// <summary>VPK v1 single-file offsets are 32-bit: the merged data cannot exceed 4 GiB. Above it nothing is written.</summary>
    public const long MaxPackageBytes = uint.MaxValue;

    /// <summary>
    /// From 2 GB the package is still written, with a warning: L4D2 may have sound problems. There is no evidence of a lower
    /// hard limit, so it never blocks; a manual test with about 3 GB is in #35.
    /// </summary>
    public const long WarnPackageBytes = 2L * 1024 * 1024 * 1024;

    public bool TooLarge => TotalBytes > MaxPackageBytes;

    /// <summary>Over <see cref="WarnPackageBytes"/> but still within the format: written, with <see cref="SizeWarning(long)"/>.</summary>
    public bool IsLarge => TotalBytes > WarnPackageBytes && !TooLarge;

    /// <summary>What to tell the user about a package of this size; null when there is nothing to say.</summary>
    public static string? SizeWarning(long bytes) =>
        bytes > MaxPackageBytes ? "Más de 4 GB: el juego no admite un paquete tan grande. Quita algunos mods."
        : bytes > WarnPackageBytes ? "Más de 2 GB: el paquete funciona, pero puede fallar el sonido en el juego."
        : null;

    /// <summary>Files several included mods ship with exactly the same content: harmless, reported only as information.</summary>
    public IReadOnlyList<FileConflict> IdenticalFiles { get; init; } = [];

    /// <summary>Potential conflicts: pieces of one model coming from different mods.</summary>
    public IReadOnlyList<ModelMix> ModelMixes { get; init; } = [];

    /// <summary>Mods leaving the package that go back to loading on their own (their addonlist.txt state is restored).</summary>
    public IReadOnlyList<ModRecord> Released { get; init; } = [];

    /// <summary>Included mods that were loading on their own (addonlist.txt on): packaging switches that off, file untouched.</summary>
    public IReadOnlyList<ModRecord> TakenOverFromAddons => [.. Included.Where(m => m.EnabledInAddonList == true && !m.Mounted)];

    /// <summary>
    /// Mod id → files of a mod that loses a conflict, left out of the package because they belong to the item it lost (see
    /// <see cref="VersusPlanner.FindLeftovers"/>): otherwise the game would show them mixed with the winner's files.
    /// </summary>
    public IReadOnlyDictionary<string, IReadOnlySet<string>> Leftovers { get; init; } = new Dictionary<string, IReadOnlySet<string>>();
}

/// <summary>Pure planning logic for the Versus package; no file is written here, so it is cheap to re-run while the user decides.</summary>
public static class VersusPlanner
{
    /// <param name="mountedIds">Mods currently in the package, in their current priority.</param>
    /// <param name="priority">Explicit order chosen by the user (ids); mods not listed keep their relative order after it.</param>
    /// <param name="removed">Mods the user chose to leave out while resolving conflicts.</param>
    /// <param name="release">Mods taken out of the package that must load on their own again, as before they were packaged.</param>
    /// <param name="cleanInstall">
    /// Build the package from <paramref name="enable"/> alone: the mods in <paramref name="mountedIds"/> are not carried over and
    /// the ones not chosen again leave the package (back to how they loaded before, see <see cref="VersusPlan.Released"/>).
    /// </param>
    public static VersusPlan Plan(
        IReadOnlyList<string> mountedIds,
        IReadOnlyCollection<ModRecord> enable,
        IReadOnlyCollection<ModRecord> disable,
        IReadOnlyList<ModRecord> library,
        IReadOnlyList<string>? priority = null,
        IReadOnlySet<string>? removed = null,
        IReadOnlyCollection<ModRecord>? release = null,
        bool cleanInstall = false)
    {
        ArgumentNullException.ThrowIfNull(mountedIds);
        ArgumentNullException.ThrowIfNull(enable);
        ArgumentNullException.ThrowIfNull(disable);
        ArgumentNullException.ThrowIfNull(library);
        var byId = library.GroupBy(m => m.Id).ToDictionary(g => g.Key, g => g.First());
        var dropIds = disable.Concat(release ?? []).Select(m => m.Id).ToHashSet();
        var candidates = new List<ModRecord>();
        var excluded = new List<ExcludedMod>();
        var disableList = disable.ToList();

        void Consider(ModRecord m)
        {
            if (dropIds.Contains(m.Id) || candidates.Any(c => c.Id == m.Id) || excluded.Any(e => e.Mod.Id == m.Id))
            {
                return;
            }

            if (removed?.Contains(m.Id) == true)
            {
                excluded.Add(new ExcludedMod(m, "Quitado al resolver un conflicto."));
                if (disableList.All(d => d.Id != m.Id))
                {
                    disableList.Add(m);
                }
            }
            else if (!m.VersusCompatible)
            {
                excluded.Add(new ExcludedMod(m, m.VersusBlockReason ?? "No es compatible con Versus."));
            }
            else
            {
                candidates.Add(m);
            }
        }

        // Mods whose VPK disappeared since the last mount simply drop out of the package.
        IReadOnlyList<string> carried = cleanInstall ? [] : mountedIds;
        foreach (var id in carried)
        {
            if (byId.TryGetValue(id, out var m))
            {
                Consider(m);
            }
        }

        foreach (var m in enable)
        {
            Consider(byId.GetValueOrDefault(m.Id, m));
        }

        var ordered = Order(candidates, priority);

        // Byte-identical copies (same addon installed twice) would only collide with themselves.
        foreach (var dup in ConflictDetector.FindDuplicates(ordered))
        {
            foreach (var extra in ordered.Where(m => dup.ModIds.Contains(m.Id)).Skip(1).ToList())
            {
                var keeper = ordered.First(m => dup.ModIds.Contains(m.Id));
                ordered.Remove(extra);
                excluded.Add(new ExcludedMod(extra, $"Copia idéntica de «{keeper.DisplayTitle}»."));
            }
        }

        var rank = ordered.Select((m, i) => (m.Id, i)).ToDictionary(x => x.Id, x => x.i);
        var shared = ConflictDetector.Analyze(ordered);
        var groups = shared.Different
            .GroupBy(c => string.Join("|", c.ModIds.OrderBy(id => rank[id])))
            .Select(g =>
            {
                var mods = g.First().ModIds.OrderBy(id => rank[id]).Select(id => ordered[rank[id]]).ToList();
                return new ConflictGroup(mods, [.. g], mods[0]);
            })
            .OrderByDescending(g => g.Files.Count)
            .ToList();

        IEnumerable<ModRecord> leaving = cleanInstall
            ? mountedIds.Where(id => !rank.ContainsKey(id) && !dropIds.Contains(id) && excluded.All(e => e.Mod.Id != id)).Select(byId.GetValueOrDefault).OfType<ModRecord>()
            : [];
        return new VersusPlan(ordered, excluded, groups, disableList, ordered.Sum(m => m.SizeBytes))
        {
            IdenticalFiles = shared.Identical,
            ModelMixes = shared.ModelMixes,
            Released = [.. (release ?? []).Where(m => mountedIds.Contains(m.Id)), .. leaving],
            Leftovers = FindLeftovers(groups),
        };
    }

    /// <summary>
    /// For every mod that loses a conflict, its other files of the same item, so nothing of it mixes with the winner: every
    /// piece and the animation of a lost model (knife.mdl → knife.vvd, knife.dx90.vtx, knife.ani), and the textures named like a
    /// lost texture in its folder (knife.vtf → knife.vmt, knife_normal.vtf). Narrow on purpose: other items of the same mod in
    /// that folder (v_smg_mp5 next to v_smg), and files the mod wins or shares in any conflict, are kept.
    /// </summary>
    public static IReadOnlyDictionary<string, IReadOnlySet<string>> FindLeftovers(IReadOnlyList<ConflictGroup> groups)
    {
        ArgumentNullException.ThrowIfNull(groups);
        var result = new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal);
        var conflicting = groups.SelectMany(g => g.Files).Select(f => f.InternalPath).ToHashSet(StringComparer.Ordinal);
        foreach (var loser in groups.SelectMany(g => g.Mods.Skip(1)).DistinctBy(m => m.Id))
        {
            var lost = groups.Where(g => g.Mods.Skip(1).Any(m => m.Id == loser.Id)).SelectMany(g => g.Files).Select(f => f.InternalPath).ToList();
            var drop = VpkArchive.Open(loser.FullPath).Entries.Select(e => e.Path)
                .Where(p => !conflicting.Contains(p) && lost.Any(l => SameItem(p, l)))
                .ToHashSet(StringComparer.Ordinal);
            if (drop.Count > 0)
            {
                result[loser.Id] = drop;
            }
        }

        return result;
    }

    private static bool SameItem(string path, string lost)
    {
        if (ConflictDetector.ModelStem(lost) is not null || lost.EndsWith(".ani", StringComparison.Ordinal))
        {
            return Stem(path) == Stem(lost);
        }

        return ConflictDetector.Classify(lost) == ConflictKind.Material
            && (Stem(path) == Stem(lost) || Stem(path).StartsWith(Stem(lost) + "_", StringComparison.Ordinal));
    }

    /// <summary>Path without its extension; a model piece without its part suffix (knife.dx90.vtx → knife).</summary>
    private static string Stem(string path) => ConflictDetector.ModelStem(path) ?? path[..^Path.GetExtension(path).Length];

    /// <summary>
    /// Whole package order after reordering only some of its mods (the ones in a conflict): those mods take, in their new
    /// order, the places they already had; every other mod keeps its own place.
    /// </summary>
    public static IReadOnlyList<string> MergePriority(IReadOnlyList<string> fullOrder, IReadOnlyList<string> reordered)
    {
        ArgumentNullException.ThrowIfNull(fullOrder);
        ArgumentNullException.ThrowIfNull(reordered);
        var moving = reordered.ToHashSet(StringComparer.Ordinal);
        using var next = reordered.Where(fullOrder.Contains).GetEnumerator();
        return [.. fullOrder.Select(id => moving.Contains(id) && next.MoveNext() ? next.Current : id)];
    }

    private static List<ModRecord> Order(List<ModRecord> mods, IReadOnlyList<string>? priority)
    {
        if (priority is null || priority.Count == 0)
        {
            return [.. mods];
        }

        var index = priority.Select((id, i) => (id, i)).GroupBy(x => x.id).ToDictionary(g => g.Key, g => g.First().i);
        return [.. mods.Select((m, i) => (m, i)).OrderBy(x => index.TryGetValue(x.m.Id, out var p) ? p : priority.Count + x.i).Select(x => x.m)];
    }
}
