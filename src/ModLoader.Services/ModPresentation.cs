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
        CompatStatus.Compatible => "Compatible con Versus",
        CompatStatus.CompatibleWithWarnings => "Compatible con advertencias",
        CompatStatus.Unknown => "No determinado",
        CompatStatus.NotAnalyzed => "Sin analizar",
        CompatStatus.CampaignOnly => "Solo campaña",
        CompatStatus.Incompatible => "Incompatible con Versus",
        CompatStatus.InstalledLocal => "Instalado como local",
        _ => "Archivo dañado",
    };

    public static string ShortLabel(CompatStatus status) => status switch
    {
        CompatStatus.Compatible => "Versus ✓",
        CompatStatus.CompatibleWithWarnings => "Con advertencias",
        CompatStatus.Unknown => "No determinado",
        CompatStatus.NotAnalyzed => "Sin analizar",
        CompatStatus.CampaignOnly => "Solo campaña",
        CompatStatus.Incompatible => "Incompatible",
        CompatStatus.InstalledLocal => "Local",
        _ => "Dañado",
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
        CompatStatus.Compatible => "Este mod funciona en Versus.",
        CompatStatus.CompatibleWithWarnings when hasConflict => "Este mod funciona, pero puede tener problemas con otro.",
        CompatStatus.CompatibleWithWarnings => "Este mod funciona en Versus, con algo que debes saber.",
        CompatStatus.Unknown => "No podemos determinar si funciona.",
        CompatStatus.NotAnalyzed => "Todavía no se ha analizado.",
        CompatStatus.CampaignOnly => "Este mod es para campaña.",
        CompatStatus.Incompatible => "No se puede usar en el paquete Versus.",
        CompatStatus.InstalledLocal => "Ya funciona como mod local.",
        _ => "El archivo de este mod está dañado.",
    };

    /// <summary>
    /// Can be added to the package from the library: works in Versus (so never a map) and comes from the Workshop. Local VPKs
    /// (put in addons by hand) keep loading from there and are locked here.
    /// </summary>
    public static bool CanPackage(ModRecord mod)
    {
        ArgumentNullException.ThrowIfNull(mod);
        return mod.VersusCompatible && mod.Source != ModSource.Local;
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
            return "Este archivo está dañado: vuelve a descargarlo para poder usarlo.";
        }

        if (mod.InstalledAsLocal)
        {
            return "Ya lo tienes instalado como local y el juego lo carga solo: no hace falta meterlo al paquete.";
        }

        if (mod.VersusCompatible)
        {
            return "Es un mod local (está en tu carpeta addons): se carga desde ahí, no va en el paquete.";
        }

        var v = mod.Versus;
        return mod.IsMap ? "Es un mapa: los mapas no van en el paquete Versus. Siguen funcionando en las partidas que alojas tú."
            : mod.UsesVScript || v?.Verdict == VersusVerdict.CampaignOnly ? "Es solo para campaña o modos de zombis: en Versus no funcionaría."
            : $"No funciona en Versus. {mod.VersusBlockReason}";
    }

    /// <summary>The headline plus why, in a short paragraph (the reasons come from the files the classifier read).</summary>
    public static string Explanation(ModRecord mod, CompatStatus status, string? conflictsWith)
    {
        ArgumentNullException.ThrowIfNull(mod);
        var head = Headline(status, conflictsWith is not null);
        var reason = mod.VersusBlockReason;
        var unknown = mod.Versus?.Findings.FirstOrDefault(f => f.Tag == VersusTag.Unknown)?.Reason;
        return status switch
        {
            CompatStatus.Compatible => $"{head} Solo cambia contenido que el juego carga en tu equipo, así que puedes añadirlo al paquete.",
            CompatStatus.CompatibleWithWarnings => string.Join(" ", new[]
            {
                head,
                conflictsWith is null ? null : $"Modifica archivos que también utiliza {conflictsWith}: solo se verá una versión. Puedes usarlo, pero debes elegir cuál conservar.",
            }.Concat(Warnings(mod)).OfType<string>()),
            CompatStatus.Unknown => $"{head} {unknown} Puedes añadirlo al paquete, pero conviene probarlo antes de jugar en línea.",
            CompatStatus.NotAnalyzed => $"{head} Pulsa «Volver a analizar» en Más acciones.",
            CompatStatus.CampaignOnly => $"{head} {reason} Fuera del paquete sigue funcionando por separado en las partidas que tú alojas.",
            CompatStatus.Incompatible => $"{head} {reason}",
            CompatStatus.InstalledLocal => $"{head} El juego lo carga desde tu carpeta addons, también en el menú. Mientras esté así no se añade a ningún paquete, para que no se cargue dos veces.",
            _ => $"{head} No se puede usar; vuelve a descargarlo.",
        };
    }

    /// <summary>Warnings the classifier attached to a usable mod, already written in plain words.</summary>
    public static IReadOnlyList<string> Warnings(ModRecord mod)
    {
        ArgumentNullException.ThrowIfNull(mod);
        return [.. (mod.Versus?.Findings ?? []).Where(f => f.Tag == VersusTag.Warning).Select(f => f.Reason).Distinct()];
    }

    /// <summary>"What problems can it cause?": each warning, conflict or duplicate, in plain words.</summary>
    public static IReadOnlyList<CompatPoint> Problems(ModRecord mod, string? conflictsWith, string? duplicateOf = null)
    {
        ArgumentNullException.ThrowIfNull(mod);
        var list = new List<CompatPoint>();
        if (!mod.IsValid)
        {
            list.Add(new(Tone.Bad, "El archivo está dañado o incompleto: el juego no podría leerlo."));
            return list;
        }

        list.AddRange(Warnings(mod).Select(w => new CompatPoint(Tone.Warn, w)));
        if (conflictsWith is not null)
        {
            list.Add(new(Tone.Warn, $"Este mod modifica archivos que también utiliza {conflictsWith}. Al crear el paquete eliges qué versión se conserva."));
        }

        if (duplicateOf is not null)
        {
            list.Add(new(Tone.Info, duplicateOf));
        }

        if (mod.Versus?.Verdict is VersusVerdict.CampaignOnly or VersusVerdict.Incompatible && mod.VersusBlockReason is { } block)
        {
            list.Add(new(mod.Versus.Verdict == VersusVerdict.Incompatible ? Tone.Bad : Tone.Campaign, block));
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
            points.Add(new(Tone.Bad, "El VPK está dañado o incompleto."));
            points.AddRange(mod.Errors.Select(e => new CompatPoint(Tone.Bad, e)));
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
            if (points.All(p => p.Text != f.Reason))
            {
                points.Add(new(tone, f.Reason, f.Evidence));
            }
        }

        if (mod.Versus?.Verdict == VersusVerdict.Compatible && !mod.Versus.Has(VersusTag.Warning))
        {
            points.Add(new(Tone.Good, "Comprobado en sus archivos: no trae VScript, ni cambios de valores de juego, ni mapas oficiales modificados."));
        }

        if (conflictsWith is not null)
        {
            points.Add(new(Tone.Warn, $"Comparte archivos con contenido distinto con: {conflictsWith}."));
        }

        return points;
    }

    public static string Recommendation(CompatStatus status) => status switch
    {
        CompatStatus.Compatible => "Márcalo y pulsa «Crear e instalar paquete».",
        CompatStatus.CompatibleWithWarnings => "Puedes añadirlo. Lee la advertencia y, si hay conflicto, elige qué versión conservar.",
        CompatStatus.Unknown => "Pruébalo en una partida local antes de jugar en línea.",
        CompatStatus.NotAnalyzed => "Pulsa «Volver a analizar» en Más acciones.",
        CompatStatus.CampaignOnly => "Úsalo en campaña; no se añade al paquete Versus.",
        CompatStatus.Incompatible => "No se puede añadir al paquete Versus.",
        CompatStatus.InstalledLocal => "No tienes que hacer nada. Si prefieres meterlo en un paquete, pulsa «Quitar instalación local».",
        _ => "Vuelve a descargarlo o suscríbete de nuevo desde el Workshop.",
    };

    /// <summary>Where the mod is loaded from today, in plain words.</summary>
    public static string InstallState(ModRecord mod)
    {
        ArgumentNullException.ThrowIfNull(mod);
        return mod.Mounted ? "Ya está en tu paquete Versus."
            : mod.LocalCopyPath is not null ? $"Instalado como local: EITOX lo copió a addons ({Path.GetFileName(mod.LocalCopyPath)}). La copia del Workshop queda desactivada; tu suscripción no cambia."
            : mod.LocalCopyOf is not null ? "Copia local de un mod del Workshop, instalada por EITOX."
            : mod.EnabledInAddonList == true && mod.Source == ModSource.Local ? "Este mod ya está instalado en tu carpeta del juego y se carga por separado."
            : mod.EnabledInAddonList == true ? "Activado como complemento del juego (se carga por separado)."
            : mod.Source == ModSource.Local ? "Está en tu carpeta addons, pero desactivado."
            : "Descargado, pero no se está usando.";
    }

    /// <summary>"Modifica modelos y texturas de armas." — derived from the folders inside the VPK.</summary>
    public static string WhatItDoes(AddonContent content)
    {
        if (content.HasFlag(AddonContent.Map) || content.HasFlag(AddonContent.Campaign))
        {
            return content.HasFlag(AddonContent.Campaign) ? "Añade una campaña o mapas propios." : "Incluye mapas.";
        }

        var kinds = new List<string>();
        Add(kinds, content, AddonContent.Model, "modelos");
        Add(kinds, content, AddonContent.Material, "texturas");
        Add(kinds, content, AddonContent.Sound, "sonidos");
        Add(kinds, content, AddonContent.Particle, "efectos");
        Add(kinds, content, AddonContent.Script, "VScript");

        var subjects = new List<string>();
        Add(subjects, content, AddonContent.Weapon, "armas");
        Add(subjects, content, AddonContent.Survivor, "supervivientes");
        Add(subjects, content, AddonContent.Infected, "infectados");
        Add(subjects, content, AddonContent.Interface, "la interfaz");

        if (kinds.Count == 0 && subjects.Count == 0)
        {
            return "No se pudo identificar qué modifica.";
        }

        var what = kinds.Count == 0 ? "archivos" : JoinEs(kinds);
        return subjects.Count == 0 ? $"Modifica {what}." : $"Modifica {what} de {JoinEs(subjects)}.";
    }

    /// <summary>Folder prefixes of the game and what they mean to a player (most specific first).</summary>
    private static readonly (string Prefix, string Area)[] Areas =
    [
        ("models/weapons/arms/", "los brazos de los personajes"),
        ("models/v_models/", "las armas que ves en primera persona"),
        ("models/w_models/", "las armas que ven los demás"),
        ("models/weapons/melee/", "las armas cuerpo a cuerpo"),
        ("models/survivors/", "los supervivientes"),
        ("models/infected/", "los infectados"),
        ("models/props", "objetos del escenario"),
        ("materials/models/weapons/", "las texturas de las armas"),
        ("materials/models/survivors/", "las texturas de los supervivientes"),
        ("materials/models/infected/", "las texturas de los infectados"),
        ("materials/correction/", "los filtros de color de la pantalla"),
        ("materials/vgui/", "imágenes de la interfaz y los menús"),
        ("materials/particle", "texturas de efectos"),
        ("materials/", "otras texturas"),
        ("sound/player/survivor/voice/", "las voces de los supervivientes"),
        ("sound/weapons/", "los sonidos de las armas"),
        ("sound/music/", "la música"),
        ("sound/", "otros sonidos"),
        ("particles/", "los efectos visuales"),
        ("resource/", "la interfaz (HUD y menús)"),
        ("scripts/hud", "la interfaz (HUD)"),
        ("scripts/vscripts/", "VScript (lógica del juego)"),
        ("scripts/", "scripts del juego"),
        ("maps/", "mapas"),
        ("missions/", "campañas"),
        ("models/", "otros modelos"),
        ("cfg/", "configuración"),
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
        ModGroup.Weapons => "Armas",
        ModGroup.Characters => "Personajes",
        ModGroup.Infected => "Infectados",
        ModGroup.Textures => "Texturas",
        ModGroup.Models => "Modelos",
        ModGroup.Sounds => "Sonidos",
        ModGroup.Interface => "HUD e interfaz",
        ModGroup.Effects => "Efectos",
        ModGroup.Maps => "Mapas",
        ModGroup.Scripts => "Scripts y VScript",
        _ => "Otros",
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

        var text = JoinEs([.. kinds.Select(LocalResourceClassifier.Label)]);
        return char.ToUpperInvariant(text[0]) + text[1..];
    }

    public static string JoinEs(IReadOnlyList<string> parts)
    {
        ArgumentNullException.ThrowIfNull(parts);
        return parts.Count switch
        {
            0 => string.Empty,
            1 => parts[0],
            _ => string.Join(", ", parts.Take(parts.Count - 1)) + " y " + parts[^1],
        };
    }
}
