using ModLoader.Core;
using ModLoader.Install;
using ModLoader.Library;
using ModLoader.Vpk;

namespace ModLoader.Services;

/// <summary>What the library shows for a mod. Selectable states are exactly the ones the engine accepts for the Versus package.</summary>
public enum CompatStatus
{
    Compatible,
    CompatibleWithWarnings,
    Unknown,
    NotAnalyzed,
    CampaignOnly,
    Incompatible,
    Damaged,

    /// <summary>A menu/loading mod the game already loads as a local addon; kept out of packages meanwhile.</summary>
    InstalledLocal,
}

/// <summary>Colour family: Good green, Info blue, Warn amber, Campaign orange, Bad red, Muted grey (nothing to point out).</summary>
public enum Tone
{
    Good,
    Info,
    Warn,
    Campaign,
    Bad,
    Muted,
}

public sealed record CompatPoint(Tone Tone, string Text, string? File = null);

/// <summary>Library categories shown to the user; every mod falls in exactly one.</summary>
public enum ModGroup
{
    Weapons,
    Characters,
    Infected,
    Textures,
    Models,
    Sounds,
    Interface,
    Effects,
    Maps,
    Scripts,
    Other,
}

/// <summary>
/// Turns the engine's classification into plain language for people who have never installed a mod. It only rephrases
/// what the classifier found in the mod's files; it never decides compatibility on its own.
/// </summary>
public static class ModPresentation
{
    public static CompatStatus Status(ModRecord mod, bool hasConflict)
    {
        ArgumentNullException.ThrowIfNull(mod);
        if (!mod.IsValid)
        {
            return CompatStatus.Damaged;
        }

        if (mod.InstalledAsLocal)
        {
            return CompatStatus.InstalledLocal;
        }

        // Maps are locked out of the package (see ModRecord.IsMap), even when the analysis could not tell.
        if (mod.IsMap)
        {
            return CompatStatus.CampaignOnly;
        }

        // Only what can spoil a match is flagged: host-only game values and a clash with another mod (a model with another
        // mod's textures). Other notes (silenced sounds, a different vision filter…) stay in the details, without the warning.
        return mod.Versus?.Verdict switch
        {
            VersusVerdict.Compatible => hasConflict || mod.Versus.Has(VersusTag.Gameplay) ? CompatStatus.CompatibleWithWarnings : CompatStatus.Compatible,
            VersusVerdict.Unknown => CompatStatus.Unknown,
            VersusVerdict.CampaignOnly => CompatStatus.CampaignOnly,
            VersusVerdict.Incompatible => CompatStatus.Incompatible,
            _ => mod.UsesVScript ? CompatStatus.CampaignOnly : CompatStatus.NotAnalyzed,
        };
    }

    /// <summary>
    /// The one definition of «works in Versus» for every screen (Inicio, ModLoader): compatible, with or without warnings.
    /// Mods with warnings are a subset of this count, never added to it.
    /// </summary>
    public static bool WorksInVersus(CompatStatus status) => status is CompatStatus.Compatible or CompatStatus.CompatibleWithWarnings;

    /// <summary>How many of <paramref name="mods"/> work in Versus. A conflict only moves a mod between «compatible» and
    /// «with warnings», so the count does not depend on conflicts.</summary>
    public static int CountWorksInVersus(IEnumerable<ModRecord> mods)
    {
        ArgumentNullException.ThrowIfNull(mods);
        return mods.Count(m => WorksInVersus(Status(m, hasConflict: false)));
    }

    /// <summary>Same rule as <see cref="ModRecord.VersusCompatible"/>; kept here so the UI can check it per status.</summary>
    public static bool IsSelectable(CompatStatus status) =>
        status is CompatStatus.Compatible or CompatStatus.CompatibleWithWarnings or CompatStatus.Unknown or CompatStatus.NotAnalyzed;

    public static string Label(CompatStatus status) => status switch
    {
        CompatStatus.Compatible => Lang.T("Sirve en Versus"),
        CompatStatus.CompatibleWithWarnings => Lang.T("Sirve, con un aviso"),
        CompatStatus.Unknown => Lang.T("Sin probar en Versus"),
        CompatStatus.NotAnalyzed => Lang.T("Sin revisar"),
        CompatStatus.CampaignOnly => Lang.T("Solo campaña"),
        CompatStatus.Incompatible => Lang.T("No sirve en Versus"),
        CompatStatus.InstalledLocal => Lang.T("Puesto, va suelto"),
        _ => Lang.T("Archivo dañado"),
    };

    public static string ShortLabel(CompatStatus status) => status switch
    {
        CompatStatus.Compatible => "Versus ✓",
        CompatStatus.CompatibleWithWarnings => Lang.T("Con aviso"),
        CompatStatus.Unknown => Lang.T("Sin probar en Versus"),
        CompatStatus.NotAnalyzed => Lang.T("Sin revisar"),
        CompatStatus.CampaignOnly => Lang.T("Solo campaña"),
        CompatStatus.Incompatible => Lang.T("No sirve"),
        CompatStatus.InstalledLocal => Lang.T("Suelto"),
        _ => Lang.T("Dañado"),
    };

    public static Tone ToneOf(CompatStatus status) => status switch
    {
        CompatStatus.Compatible => Tone.Good,
        CompatStatus.CompatibleWithWarnings => Tone.Warn,
        CompatStatus.Unknown or CompatStatus.NotAnalyzed or CompatStatus.InstalledLocal => Tone.Info,
        CompatStatus.CampaignOnly => Tone.Campaign,
        _ => Tone.Bad,
    };

    /// <summary>One sentence anybody understands.</summary>
    public static string Headline(CompatStatus status, bool hasConflict) => status switch
    {
        CompatStatus.Compatible => Lang.T("Funciona en Versus y en campaña."),
        CompatStatus.CompatibleWithWarnings when hasConflict => Lang.T("Funciona, pero choca con otro."),
        CompatStatus.CompatibleWithWarnings => Lang.T("Funciona, pero lee esto antes."),
        CompatStatus.Unknown => Lang.T("No sabemos si funciona en Versus."),
        CompatStatus.NotAnalyzed => Lang.T("Todavía no lo hemos revisado."),
        CompatStatus.CampaignOnly => Lang.T("Solo funciona en campaña."),
        CompatStatus.Incompatible => Lang.T("No se puede usar en Versus."),
        CompatStatus.InstalledLocal => Lang.T("Ya lo estás usando."),
        _ => Lang.T("El archivo de este mod está dañado."),
    };

    /// <summary>
    /// Can be added to the package from the library: works in Versus (so never a map) and comes from the Workshop. Local VPKs
    /// (put in addons by hand) keep loading from there and are locked here, unless a package from «Paquetes» already took them.
    /// </summary>
    public static bool CanPackage(ModRecord mod)
    {
        ArgumentNullException.ThrowIfNull(mod);
        return mod.VersusCompatible && (mod.Source != ModSource.Local || mod.Mounted);
    }

    /// <summary>Why a file cannot be added, and what to do about it; null when it can.</summary>
    public static string? WhyNot(InstallPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        var name = Lang.F($"«{Path.GetFileName(plan.SourcePath)}»");
        return !plan.Validation.IsValid ? Lang.F($"{name} está dañado. Descárgalo otra vez.")
            : plan.IdenticalToExisting ? Lang.F($"{name} ya lo tienes.")
            : plan.TargetExists ? Lang.F($"{name}: ya tienes otro mod con el mismo nombre de archivo. Bórralo primero o cambia el nombre de este.")
            : !plan.HasSpace ? Lang.F($"{name} no cabe: libera espacio en el disco del juego.")
            : null;
    }

    /// <summary>Why the mod is locked in the library, in casual words (null when it can be added to the package).</summary>
    public static string? LockReason(ModRecord mod)
    {
        ArgumentNullException.ThrowIfNull(mod);
        if (CanPackage(mod))
        {
            return null;
        }

        if (!mod.IsValid)
        {
            return Lang.T("Está dañado. Vuelve a descargarlo.");
        }

        if (mod.InstalledAsLocal)
        {
            return Lang.T("Ya lo estás usando suelto: no hace falta ponerlo otra vez.");
        }

        if (mod.VersusCompatible)
        {
            return Lang.T("Es un mod suelto: está en la carpeta del juego y se carga desde ahí.");
        }

        var v = mod.Versus;
        return mod.IsMap ? Lang.T("Es un mapa. Ya funciona en las partidas que creas tú.")
            : mod.UsesVScript || v?.Verdict == VersusVerdict.CampaignOnly ? Lang.T("Es solo para campaña: en Versus no funciona.")
            : Lang.F($"No funciona en Versus. {Lang.Show(mod.VersusBlockReason)}");
    }

    /// <summary>The headline plus why, in a short paragraph (the reasons come from the files the classifier read).</summary>
    public static string Explanation(ModRecord mod, CompatStatus status, string? conflictsWith)
    {
        ArgumentNullException.ThrowIfNull(mod);
        var head = Headline(status, conflictsWith is not null);
        var reason = Lang.Show(mod.VersusBlockReason);
        var unknown = Lang.Show(mod.Versus?.Findings.FirstOrDefault(f => f.Tag == VersusTag.Unknown)?.Reason);
        return status switch
        {
            CompatStatus.Compatible => Lang.F($"{head} Solo cambia lo que ves y oyes tú."),
            CompatStatus.CompatibleWithWarnings => string.Join(" ", new[]
            {
                head,
                conflictsWith is null ? null : Lang.F($"Cambia lo mismo que {conflictsWith}: elige cuál se ve."),
            }.Concat(Warnings(mod)).OfType<string>()),
            CompatStatus.Unknown => Lang.F($"{head} {unknown} Pruébalo antes de jugar en línea."),
            CompatStatus.NotAnalyzed => Lang.F($"{head} Pulsa «Más» y luego «Buscar mods de nuevo»."),
            CompatStatus.CampaignOnly => Lang.F($"{head} {reason} Sigue funcionando en las partidas que creas tú."),
            CompatStatus.Incompatible => $"{head} {reason}",
            CompatStatus.InstalledLocal => Lang.F($"{head} Va suelto, sin paquete, y también se ve en el menú."),
            _ => Lang.F($"{head} Vuelve a descargarlo."),
        };
    }

    /// <summary>Warnings the classifier attached to a usable mod, already written in plain words.</summary>
    public static IReadOnlyList<string> Warnings(ModRecord mod)
    {
        ArgumentNullException.ThrowIfNull(mod);
        return [.. (mod.Versus?.Findings ?? []).Where(f => f.Tag == VersusTag.Warning).Select(f => Lang.Show(f.Reason)).Distinct()];
    }

    /// <summary>"What problems can it cause?": each warning, conflict or duplicate, in plain words.</summary>
    public static IReadOnlyList<CompatPoint> Problems(ModRecord mod, string? conflictsWith, string? duplicateOf = null)
    {
        ArgumentNullException.ThrowIfNull(mod);
        var list = new List<CompatPoint>();
        if (!mod.IsValid)
        {
            list.Add(new(Tone.Bad, Lang.T("Está dañado o incompleto: el juego no podría leerlo.")));
            return list;
        }

        list.AddRange(Warnings(mod).Select(w => new CompatPoint(Tone.Warn, w)));
        if (conflictsWith is not null)
        {
            list.Add(new(Tone.Warn, Lang.F($"Cambia lo mismo que {conflictsWith}. Al ponerlo eliges cuál se ve.")));
        }

        if (duplicateOf is not null)
        {
            list.Add(new(Tone.Info, duplicateOf));
        }

        if (mod.Versus?.Verdict is VersusVerdict.CampaignOnly or VersusVerdict.Incompatible && mod.VersusBlockReason is { } block)
        {
            list.Add(new(mod.Versus.Verdict == VersusVerdict.Incompatible ? Tone.Bad : Tone.Campaign, Lang.Show(block)));
        }

        return list;
    }

    /// <summary>Every finding of the classifier, coloured, with the file that proves it («Detalles del análisis»).</summary>
    public static IReadOnlyList<CompatPoint> Points(ModRecord mod, string? conflictsWith)
    {
        ArgumentNullException.ThrowIfNull(mod);
        var points = new List<CompatPoint>();
        if (!mod.IsValid)
        {
            points.Add(new(Tone.Bad, Lang.T("El VPK está dañado o incompleto.")));
            points.AddRange(mod.Errors.Select(e => new CompatPoint(Tone.Bad, Lang.Show(e))));
            return points;
        }

        foreach (var f in mod.Versus?.Findings ?? [])
        {
            var tone = f.Tag switch
            {
                VersusTag.Compatible => Tone.Good,
                VersusTag.Incompatible => Tone.Bad,
                VersusTag.CampaignOnly => Tone.Campaign,
                VersusTag.Warning or VersusTag.Conflict or VersusTag.Gameplay or VersusTag.Silence => Tone.Warn,
                _ => Tone.Info,
            };
            var reason = Lang.Show(f.Reason);
            if (points.All(p => p.Text != reason))
            {
                points.Add(new(tone, reason, f.Evidence));
            }
        }

        if (mod.Versus?.Verdict == VersusVerdict.Compatible && !mod.Versus.Has(VersusTag.Warning))
        {
            points.Add(new(Tone.Good, Lang.T("Comprobado en sus archivos: no trae VScript, ni cambios de valores de juego, ni mapas oficiales modificados.")));
        }

        if (conflictsWith is not null)
        {
            points.Add(new(Tone.Warn, Lang.F($"Comparte archivos con contenido distinto con: {conflictsWith}.")));
        }

        return points;
    }

    public static string Recommendation(CompatStatus status) => status switch
    {
        CompatStatus.Compatible => Lang.T("Márcalo y pulsa «Poner en el juego»."),
        CompatStatus.CompatibleWithWarnings => Lang.T("Puedes ponerlo. Lee el aviso y, si choca con otro, elige cuál se ve."),
        CompatStatus.Unknown => Lang.T("Pruébalo tú solo antes de jugar en línea."),
        CompatStatus.NotAnalyzed => Lang.T("Pulsa «Más» y luego «Buscar mods de nuevo»."),
        CompatStatus.CampaignOnly => Lang.T("Úsalo en campaña."),
        CompatStatus.Incompatible => Lang.T("No se puede poner en Versus."),
        CompatStatus.InstalledLocal => Lang.T("No tienes que hacer nada."),
        _ => Lang.T("Descárgalo otra vez o vuelve a suscribirte en Steam."),
    };

    /// <summary>Where the mod is loaded from today, in plain words.</summary>
    public static string InstallState(ModRecord mod)
    {
        ArgumentNullException.ThrowIfNull(mod);
        return mod.Mounted ? Lang.T("Ya está puesto en el juego.")
            : mod.LocalCopyPath is not null ? Lang.F($"Puesto y suelto ({Path.GetFileName(mod.LocalCopyPath)}). Tu suscripción de Steam no cambia.")
            : mod.LocalCopyOf is not null ? Lang.T("Copia de un mod de Steam que puso EITOX.")
            : mod.EnabledInAddonList == true && mod.Source == ModSource.Local ? Lang.T("Este mod ya está instalado en tu carpeta del juego y va suelto.")
            : mod.EnabledInAddonList == true ? Lang.T("Puesto, va suelto.")
            : mod.Source == ModSource.Local ? Lang.T("Está en la carpeta del juego, pero apagado.")
            : Lang.T("Descargado, pero no se está usando.");
    }

    /// <summary>"Modifica modelos y texturas de armas." — derived from the folders inside the VPK.</summary>
    public static string WhatItDoes(AddonContent content)
    {
        if (content.HasFlag(AddonContent.Map) || content.HasFlag(AddonContent.Campaign))
        {
            return content.HasFlag(AddonContent.Campaign) ? Lang.T("Añade una campaña o mapas propios.") : Lang.T("Incluye mapas.");
        }

        var kinds = new List<string>();
        Add(kinds, content, AddonContent.Model, Lang.T("modelos"));
        Add(kinds, content, AddonContent.Material, Lang.T("texturas"));
        Add(kinds, content, AddonContent.Sound, Lang.T("sonidos"));
        Add(kinds, content, AddonContent.Particle, Lang.T("efectos"));
        Add(kinds, content, AddonContent.Script, Lang.T("scripts"));

        var subjects = new List<string>();
        Add(subjects, content, AddonContent.Weapon, Lang.T("armas"));
        Add(subjects, content, AddonContent.Survivor, Lang.T("supervivientes"));
        Add(subjects, content, AddonContent.Infected, Lang.T("infectados"));
        Add(subjects, content, AddonContent.Interface, Lang.T("el HUD y los menús"));

        if (kinds.Count == 0 && subjects.Count == 0)
        {
            return Lang.T("No sabemos qué cambia.");
        }

        var what = kinds.Count == 0 ? Lang.T("archivos") : JoinEs(kinds);
        return subjects.Count == 0 ? Lang.F($"Cambia {what}.") : Lang.F($"Cambia {what} de {JoinEs(subjects)}.");
    }

    /// <summary>Folder prefixes of the game and what they mean to a player (most specific first).</summary>
    private static readonly (string Prefix, string Area, ModGroup Group)[] Areas =
    [
        ("models/weapons/arms/", "los brazos de los personajes", ModGroup.Characters),
        ("models/v_models/", "las armas que ves en primera persona", ModGroup.Weapons),
        ("models/w_models/", "las armas que ven los demás", ModGroup.Weapons),
        ("models/weapons/melee/", "las armas cuerpo a cuerpo", ModGroup.Weapons),
        ("models/survivors/", "los supervivientes", ModGroup.Characters),
        ("models/infected/", "los infectados", ModGroup.Infected),
        ("models/props", "objetos del escenario", ModGroup.Models),
        ("materials/models/weapons/", "las texturas de las armas", ModGroup.Weapons),
        ("materials/models/survivors/", "las texturas de los supervivientes", ModGroup.Characters),
        ("materials/models/infected/", "las texturas de los infectados", ModGroup.Infected),
        ("materials/correction/", "los filtros de color de la pantalla", ModGroup.Effects),
        ("materials/vgui/", "imágenes del HUD y los menús", ModGroup.Interface),
        ("materials/particle", "texturas de efectos", ModGroup.Effects),
        ("materials/", "otras texturas", ModGroup.Textures),
        ("sound/player/survivor/voice/", "las voces de los supervivientes", ModGroup.Sounds),
        ("sound/weapons/", "los sonidos de las armas", ModGroup.Sounds),
        ("sound/music/", "la música", ModGroup.Sounds),
        ("sound/", "otros sonidos", ModGroup.Sounds),
        ("particles/", "los efectos visuales", ModGroup.Effects),
        ("resource/", "el HUD y los menús", ModGroup.Interface),
        ("scripts/hud", "el HUD", ModGroup.Interface),
        ("scripts/vscripts/", "scripts del juego", ModGroup.Scripts),
        ("scripts/", "scripts del juego", ModGroup.Scripts),
        ("maps/", "mapas", ModGroup.Maps),
        ("missions/", "campañas", ModGroup.Maps),
        ("models/", "otros modelos", ModGroup.Models),
        ("cfg/", "ajustes del juego", ModGroup.Scripts),
    ];

    /// <summary>Plain list of the parts of the game a mod touches, from its file paths ("los brazos de los personajes").</summary>
    public static IReadOnlyList<string> DescribeFiles(IEnumerable<string> paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        return [.. paths.Where(p => !VpkMerger.IsPerAddonMetadata(p))
            .Select(p => Areas.FirstOrDefault(a => p.StartsWith(a.Prefix, StringComparison.Ordinal)).Area)
            .OfType<string>()
            .GroupBy(a => a)
            .OrderByDescending(g => g.Count())
            .Select(g => Lang.T(g.Key))];
    }

    /// <summary>The same, in as few words as there can be: what kinds of things change, the ones with most files first.</summary>
    public static IReadOnlyList<ModGroup> GroupsOf(IEnumerable<string> paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        return [.. paths.Where(p => !VpkMerger.IsPerAddonMetadata(p))
            .Select(p => Areas.FirstOrDefault(a => p.StartsWith(a.Prefix, StringComparison.Ordinal)))
            .Where(a => a.Area is not null)
            .GroupBy(a => a.Group)
            .OrderByDescending(g => g.Count())
            .Select(g => g.Key)];
    }

    /// <summary>The engine's category (or the user's override) refined for visual mods by what they contain.</summary>
    public static ModGroup Group(ModCategory category, AddonContent content) => category switch
    {
        ModCategory.Weapon => ModGroup.Weapons,
        ModCategory.Survivor => ModGroup.Characters,
        ModCategory.Infected => ModGroup.Infected,
        ModCategory.Sound => ModGroup.Sounds,
        ModCategory.Interface => ModGroup.Interface,
        ModCategory.Script => ModGroup.Scripts,
        ModCategory.Map or ModCategory.Campaign => ModGroup.Maps,
        ModCategory.Visual when content.HasFlag(AddonContent.Model) => ModGroup.Models,
        ModCategory.Visual when content.HasFlag(AddonContent.Particle) => ModGroup.Effects,
        ModCategory.Visual when content.HasFlag(AddonContent.Material) => ModGroup.Textures,
        _ => ModGroup.Other,
    };

    public static string GroupLabel(ModGroup group) => group switch
    {
        ModGroup.Weapons => Lang.T("Armas"),
        ModGroup.Characters => Lang.T("Personajes"),
        ModGroup.Infected => Lang.T("Infectados"),
        ModGroup.Textures => Lang.T("Aspecto"),
        ModGroup.Models => Lang.T("Objetos"),
        ModGroup.Sounds => Lang.T("Sonidos"),
        ModGroup.Interface => Lang.T("Pantalla y menús"),
        ModGroup.Effects => Lang.T("Efectos"),
        ModGroup.Maps => Lang.T("Mapas"),
        ModGroup.Scripts => Lang.T("Reglas del juego"),
        _ => Lang.T("Otros"),
    };

    private static void Add(List<string> list, AddonContent content, AddonContent flag, string text)
    {
        if (content.HasFlag(flag))
        {
            list.Add(text);
        }
    }

    /// <summary>"Pantallas de carga y música del menú": what makes a mod installable as local, from its files.</summary>
    public static string LocalResourcesText(ModRecord mod)
    {
        ArgumentNullException.ThrowIfNull(mod);
        var kinds = mod.LocalResources?.Kinds ?? [];
        if (kinds.Count == 0)
        {
            return string.Empty;
        }

        var text = JoinEs([.. kinds.Select(k => Lang.T(LocalResourceClassifier.Label(k)))]);
        return char.ToUpperInvariant(text[0]) + text[1..];
    }

    public static string JoinEs(IReadOnlyList<string> parts)
    {
        ArgumentNullException.ThrowIfNull(parts);
        return parts.Count switch
        {
            0 => string.Empty,
            1 => parts[0],
            _ => string.Join(", ", parts.Take(parts.Count - 1)) + Lang.T(" y ") + parts[^1],
        };
    }
}
