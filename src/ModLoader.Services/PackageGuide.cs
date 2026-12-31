using ModLoader.Core;
using ModLoader.Install;
using ModLoader.Library;

namespace ModLoader.Services;

/// <summary>Result of «Seleccionar todos los compatibles»: what is ticked at once and what needs the user's OK first.</summary>
public sealed record SelectAllResult(IReadOnlyList<ModRecord> Automatic, IReadOnlyList<ModRecord> NeedConfirmation, int Blocked);

/// <summary>One line of the summary shown before the package is written.</summary>
public sealed record SummaryItem(Tone Tone, string Title, string Detail);

/// <summary>Everything the user should know before the package is written, in plain words.</summary>
public sealed record PackageSummary(
    int ModCount,
    long TotalBytes,
    IReadOnlyList<SummaryItem> Added,
    IReadOnlyList<SummaryItem> Removed,
    IReadOnlyList<SummaryItem> Warnings,
    IReadOnlyList<SummaryItem> Conflicts,
    IReadOnlyList<SummaryItem> Excluded,
    IReadOnlyList<SummaryItem> LocalChanges,
    string? Blocker)
{
    public bool CanCreate => Blocker is null;
    public bool HasWarnings => Warnings.Count > 0 || Conflicts.Any(c => c.Tone != Tone.Info);
}

/// <summary>
/// How full the package would be: fine (up to 2 GB), large (written with a warning) or too large (over 4 GB, not written).
/// The thresholds are <see cref="VersusPlan.WarnPackageBytes"/> and <see cref="VersusPlan.MaxPackageBytes"/>.
/// </summary>
public enum CapacityLevel
{
    Ok,
    Large,
    TooLarge,
}

/// <summary>Rules the library applies on top of the engine's plan; pure functions so they can be tested without the UI.</summary>
public static class PackageGuide
{
    /// <summary>
    /// The ticks of the library after the mods are read again: what is in the game now and what the player had ticked to add. A
    /// tick that was only there because the mod was in the game leaves with it, or another package would drag the last one back in.
    /// </summary>
    public static IReadOnlyCollection<string> Ticks(IEnumerable<string> ticked, IReadOnlySet<string> inGameBefore, IEnumerable<ModRecord> mods)
    {
        var usable = mods.Where(ModPresentation.CanPackage).ToDictionary(m => m.Id, StringComparer.Ordinal);
        return [.. ticked.Where(id => usable.ContainsKey(id) && !inGameBefore.Contains(id)).Union(usable.Values.Where(m => m.Mounted).Select(m => m.Id), StringComparer.Ordinal)];
    }

    public static string LimitInfo => Lang.T(
        "Hasta 2 GB todo va bien. Con más, el sonido del juego puede fallar. " +
        "El máximo que aguanta el juego son 4 GB.");

    public static CapacityLevel Capacity(long bytes) =>
        bytes > VersusPlan.MaxPackageBytes ? CapacityLevel.TooLarge
        : bytes > VersusPlan.WarnPackageBytes ? CapacityLevel.Large
        : CapacityLevel.Ok;

    /// <summary>Text for the capacity bar (null when the size is fine).</summary>
    public static string? CapacityWarning(long bytes) => Lang.Show(VersusPlan.SizeWarning(bytes));

    /// <summary>
    /// Plain compatible mods are ticked straight away. Mods with warnings, conflicts or an unknown result are only ticked after
    /// the user agrees; campaign-only, incompatible and damaged mods are never ticked.
    /// </summary>
    public static SelectAllResult SelectAllCompatible(IEnumerable<ModRecord> mods, IReadOnlySet<string> conflicted)
    {
        ArgumentNullException.ThrowIfNull(mods);
        ArgumentNullException.ThrowIfNull(conflicted);
        var automatic = new List<ModRecord>();
        var confirm = new List<ModRecord>();
        var blocked = 0;
        foreach (var m in mods)
        {
            switch (ModPresentation.Status(m, conflicted.Contains(m.Id)))
            {
                case CompatStatus.Compatible:
                    automatic.Add(m);
                    break;
                case CompatStatus.CompatibleWithWarnings or CompatStatus.Unknown or CompatStatus.NotAnalyzed:
                    confirm.Add(m);
                    break;
                default:
                    blocked++;
                    break;
            }
        }

        return new SelectAllResult(automatic, confirm, blocked);
    }

    /// <summary>
    /// Mod id → note about another copy of the same mod: byte-identical files (any origin) and Workshop and local files
    /// with the same Workshop number but different content (usually an old copy installed by hand).
    /// </summary>
    public static IReadOnlyDictionary<string, string> DescribeDuplicates(IReadOnlyList<ModRecord> mods, IReadOnlyList<DuplicateGroup> identical)
    {
        ArgumentNullException.ThrowIfNull(mods);
        ArgumentNullException.ThrowIfNull(identical);
        var byId = mods.ToDictionary(m => m.Id);
        var notes = new Dictionary<string, string>(StringComparer.Ordinal);
        string Where(ModRecord m) => m.Source == ModSource.Workshop ? "Workshop" : Lang.F($"carpeta addons ({m.FileName})");

        foreach (var g in identical)
        {
            foreach (var id in g.ModIds.Where(byId.ContainsKey))
            {
                var others = g.ModIds.Where(o => o != id && byId.ContainsKey(o)).Select(o => Where(byId[o]));
                notes[id] = Lang.F($"Lo tienes dos veces (la otra copia: {string.Join(", ", others)}). Solo se usa una.");
            }
        }

        foreach (var g in mods.Where(m => m.WorkshopId is not null).GroupBy(m => m.WorkshopId).Where(g => g.Count() > 1))
        {
            foreach (var m in g.Where(m => !notes.ContainsKey(m.Id)))
            {
                var others = g.Where(o => o.Id != m.Id).Select(Where);
                notes[m.Id] = Lang.F($"Tienes otra versión con el mismo número de Workshop ({string.Join(", ", others)}), quizá más vieja. Usa solo una.");
            }
        }

        // A local copy installed by EITOX is not a stray duplicate: the Workshop entry is switched off while it exists.
        foreach (var m in mods.Where(m => m.LocalCopyOf is not null || m.LocalCopyPath is not null))
        {
            notes.Remove(m.Id);
        }

        return notes;
    }

    /// <summary>Summary of a <see cref="VersusPlan"/> for the confirmation shown before writing anything.</summary>
    public static PackageSummary Summarize(VersusPlan plan, IReadOnlyCollection<string> mountedIds)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(mountedIds);
        var mounted = mountedIds.ToHashSet(StringComparer.Ordinal);
        var conflicted = plan.Conflicts.SelectMany(c => c.Mods).Select(m => m.Id).ToHashSet(StringComparer.Ordinal);

        var added = plan.Included.Where(m => !mounted.Contains(m.Id))
            .Select(m => new SummaryItem(ModPresentation.ToneOf(ModPresentation.Status(m, conflicted.Contains(m.Id))), m.DisplayTitle, ModPresentation.WhatItDoes(m.Info?.Content ?? Vpk.AddonContent.None)))
            .ToList();
        var includedIds = plan.Included.Select(m => m.Id).ToHashSet(StringComparer.Ordinal);
        var removed = mountedIds.Where(id => !includedIds.Contains(id))
            .Select(id => plan.Disable.Concat(plan.Released).Concat(plan.Excluded.Select(e => e.Mod)).FirstOrDefault(m => m.Id == id))
            .OfType<ModRecord>()
            .Select(m => new SummaryItem(Tone.Info, m.DisplayTitle, plan.Released.Any(r => r.Id == m.Id)
                ? Lang.T("Sale del paquete y vuelve a ir suelto.")
                : Lang.T("Sale del paquete.")))
            .ToList();

        var warnings = plan.Included
            .SelectMany(m => ModPresentation.Warnings(m).Select(w => new SummaryItem(Tone.Warn, m.DisplayTitle, w)))
            .ToList();
        if (plan.IsLarge)
        {
            warnings.Insert(0, new SummaryItem(Tone.Warn, Lang.F($"Paquete de {plan.TotalBytes / 1024d / 1024 / 1024:0.00} GB"), Lang.Show(VersusPlan.SizeWarning(plan.TotalBytes)!)));
        }

        var conflicts = plan.Conflicts
            .Select(c => new SummaryItem(Tone.Warn, string.Join(" ↔ ", c.Mods.Select(m => m.DisplayTitle)),
                Lang.F($"Cambian lo mismo ({c.Files.Count} archivo(s) distintos): se verá «{c.Winner.DisplayTitle}».")))
            .Concat(plan.ModelMixes.Select(x => new SummaryItem(Tone.Warn, Path.GetFileName(x.Model),
                Lang.F($"Piezas mezcladas de {string.Join(Lang.T(" y "), x.ModIds.Select(id => Title(plan, id)))}. Si se ve mal, cambia el orden en «Ver choques»."))))
            .Concat(plan.Leftovers.Select(kv => new SummaryItem(Tone.Info, Title(plan, kv.Key),
                Lang.F($"Se apartan {kv.Value.Count} archivo(s) suyos que no se verían, para que no se mezclen con el que elegiste."))))
            .ToList();
        if (plan.IdenticalFiles.Count > 0)
        {
            conflicts.Add(new(Tone.Info, Lang.F($"{plan.IdenticalFiles.Count} archivo(s) idénticos"), Lang.T("Varios mods traen lo mismo: no pasa nada.")));
        }

        var excluded = plan.Excluded
            .Select(e => new SummaryItem(e.Mod.VersusCompatible ? Tone.Info : Tone.Bad, e.Mod.DisplayTitle, Lang.Show(e.Reason)))
            .ToList();

        var local = plan.TakenOverFromAddons
            .Select(m => new SummaryItem(Tone.Info, m.DisplayTitle,
                Lang.T("Ahora irá en el paquete, para que no se use dos veces. El archivo no se mueve.")))
            .ToList();

        var blocker = plan.TooLarge
            ? Lang.F($"Pesaría {plan.TotalBytes / 1024d / 1024 / 1024:0.00} GB. {Lang.Show(VersusPlan.SizeWarning(plan.TotalBytes))}")
            : plan.Included.FirstOrDefault(m => !m.VersusCompatible) is { } bad
                ? Lang.F($"«{bad.DisplayTitle}» no se puede usar en Versus: {Lang.Show(bad.VersusBlockReason)}")
                : null;

        return new PackageSummary(plan.Included.Count, plan.TotalBytes, added, removed, warnings, conflicts, excluded, local, blocker);
    }

    private static string Title(VersusPlan plan, string id) =>
        plan.Included.FirstOrDefault(m => m.Id == id)?.DisplayTitle ?? id;
}
