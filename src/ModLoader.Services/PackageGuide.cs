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

/// <summary>How full the package would be: fine, close to the recommended 2.5 GB, or over it (a warning, never a block).</summary>
public enum CapacityLevel
{
    Ok,
    Large,
    TooLarge,
}

/// <summary>Rules the library applies on top of the engine's plan; pure functions so they can be tested without the UI.</summary>
public static class PackageGuide
{
    /// <summary>From here the bar turns orange: the package is getting close to the recommended maximum.</summary>
    public const long LargePackageBytes = 2L * 1024 * 1024 * 1024;

    /// <summary>
    /// Recommended maximum (2.5 GB): bigger packages can make L4D2 run out of memory (sound failures, crashes). Only a warning;
    /// the hard limit is the VPK format's 4 GB (<see cref="VersusPlan.MaxPackageBytes"/>), which the engine enforces.
    /// </summary>
    public const long MaxRecommendedBytes = 5L * 512 * 1024 * 1024;

    public const string LimitInfo = "Recomendado: 2.5 GB. Superar esto puede causar fallos de sonido y crasheos.";

    public static CapacityLevel Capacity(long bytes) =>
        bytes > MaxRecommendedBytes ? CapacityLevel.TooLarge : bytes > LargePackageBytes ? CapacityLevel.Large : CapacityLevel.Ok;

    /// <summary>Text for the capacity bar (null when the size is fine).</summary>
    public static string? CapacityWarning(long bytes) => Capacity(bytes) switch
    {
        CapacityLevel.Large => "Cerca de los 2.5 GB recomendados",
        CapacityLevel.TooLarge => "Supera los 2.5 GB recomendados: puede fallar el sonido o el juego",
        _ => null,
    };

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
        string Where(ModRecord m) => m.Source == ModSource.Workshop ? "Workshop" : $"carpeta addons ({m.FileName})";

        foreach (var g in identical)
        {
            foreach (var id in g.ModIds.Where(byId.ContainsKey))
            {
                var others = g.ModIds.Where(o => o != id && byId.ContainsKey(o)).Select(o => Where(byId[o]));
                notes[id] = $"Este mod está instalado dos veces (la otra copia está en: {string.Join(", ", others)}). En el paquete solo se incluye una.";
            }
        }

        foreach (var g in mods.Where(m => m.WorkshopId is not null).GroupBy(m => m.WorkshopId).Where(g => g.Count() > 1))
        {
            foreach (var m in g.Where(m => !notes.ContainsKey(m.Id)))
            {
                var others = g.Where(o => o.Id != m.Id).Select(Where);
                notes[m.Id] = $"Hay otra versión con el mismo número de Workshop ({string.Join(", ", others)}) pero con contenido distinto; puede ser una copia antigua. Usa solo una.";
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
                ? "Sale del paquete y vuelve a cargarse por separado, como antes."
                : "Sale del paquete."))
            .ToList();

        var warnings = plan.Included
            .SelectMany(m => ModPresentation.Warnings(m).Select(w => new SummaryItem(Tone.Warn, m.DisplayTitle, w)))
            .ToList();
        if (Capacity(plan.TotalBytes) == CapacityLevel.TooLarge && !plan.TooLarge)
        {
            warnings.Insert(0, new SummaryItem(Tone.Warn, $"Paquete de {plan.TotalBytes / 1024d / 1024 / 1024:0.00} GB", LimitInfo));
        }

        var conflicts = plan.Conflicts
            .Select(c => new SummaryItem(Tone.Warn, string.Join(" ↔ ", c.Mods.Select(m => m.DisplayTitle)),
                $"Comparten {c.Files.Count} archivo(s) distintos: se conserva la versión de «{c.Winner.DisplayTitle}»."))
            .Concat(plan.ModelMixes.Select(x => new SummaryItem(Tone.Warn, Path.GetFileName(x.Model),
                $"Posible conflicto: piezas del mismo modelo vienen de mods distintos ({string.Join(", ", x.ModIds.Select(id => Title(plan, id)))}). Si se mezclan, el modelo puede verse roto; si pasa, cambia el orden de carga.")))
            .Concat(plan.Leftovers.Select(kv => new SummaryItem(Tone.Info, Title(plan, kv.Key),
                $"Se quitan {kv.Value.Count} archivo(s) suyos de lo que no se verá (texturas y piezas del mismo objeto), para que no se mezclen con el mod elegido.")))
            .ToList();
        if (plan.IdenticalFiles.Count > 0)
        {
            conflicts.Add(new(Tone.Info, $"{plan.IdenticalFiles.Count} archivo(s) idénticos", "Varios mods traen exactamente el mismo archivo: no es un problema."));
        }

        var excluded = plan.Excluded
            .Select(e => new SummaryItem(e.Mod.VersusCompatible ? Tone.Info : Tone.Bad, e.Mod.DisplayTitle, e.Reason))
            .ToList();

        var local = plan.TakenOverFromAddons
            .Select(m => new SummaryItem(Tone.Info, m.DisplayTitle,
                "Se cargaba por separado: al añadirlo al paquete se desactiva esa carga para que no se cargue dos veces. El archivo no se mueve ni se borra, y puedes devolverlo como estaba."))
            .ToList();

        var blocker = plan.TooLarge
            ? $"El paquete ocuparía {plan.TotalBytes / 1024d / 1024 / 1024:0.00} GB y el formato VPK admite como máximo 4 GB. Quita algunos mods."
            : plan.Included.FirstOrDefault(m => !m.VersusCompatible) is { } bad
                ? $"«{bad.DisplayTitle}» no se puede usar en Versus: {bad.VersusBlockReason}"
                : null;

        return new PackageSummary(plan.Included.Count, plan.TotalBytes, added, removed, warnings, conflicts, excluded, local, blocker);
    }

    private static string Title(VersusPlan plan, string id) =>
        plan.Included.FirstOrDefault(m => m.Id == id)?.DisplayTitle ?? id;
}
