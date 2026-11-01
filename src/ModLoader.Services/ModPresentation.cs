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
}

/// <summary>Colour family: Good green, Info blue, Warn amber, Campaign orange, Bad red.</summary>
public enum Tone
{
    Good,
    Info,
    Warn,
    Campaign,
    Bad,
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
/// Turns the engine's classification into plain-language text. It only rephrases what the classifier found in the mod's files;
/// it never decides compatibility on its own.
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

        return mod.Versus?.Verdict switch
        {
            VersusVerdict.Compatible => hasConflict || mod.Versus.Has(VersusTag.Map) ? CompatStatus.CompatibleWithWarnings : CompatStatus.Compatible,
            VersusVerdict.Unknown => CompatStatus.Unknown,
            VersusVerdict.CampaignOnly => CompatStatus.CampaignOnly,
            VersusVerdict.Incompatible => CompatStatus.Incompatible,
            _ => mod.UsesVScript ? CompatStatus.CampaignOnly : CompatStatus.NotAnalyzed,
        };
    }

    /// <summary>Same rule as <see cref="ModRecord.VersusCompatible"/>; kept here so the UI can check it per status.</summary>
    public static bool IsSelectable(CompatStatus status) =>
        status is CompatStatus.Compatible or CompatStatus.CompatibleWithWarnings or CompatStatus.Unknown or CompatStatus.NotAnalyzed;

    public static string Label(CompatStatus status) => status switch
    {
        CompatStatus.Compatible => "Compatible con Versus",
        CompatStatus.CompatibleWithWarnings => "Compatible con advertencias",
        CompatStatus.Unknown => "No se pudo determinar",
        CompatStatus.NotAnalyzed => "Sin analizar",
        CompatStatus.CampaignOnly => "Solo campaña",
        CompatStatus.Incompatible => "Incompatible con Versus",
        _ => "Archivo dañado",
    };

    public static string ShortLabel(CompatStatus status) => status switch
    {
        CompatStatus.Compatible => "Versus ✓",
        CompatStatus.CompatibleWithWarnings => "Con advertencias",
        CompatStatus.Unknown => "Desconocida",
        CompatStatus.NotAnalyzed => "Sin analizar",
        CompatStatus.CampaignOnly => "Solo campaña",
        CompatStatus.Incompatible => "Incompatible",
        _ => "Dañado",
    };

    public static Tone ToneOf(CompatStatus status) => status switch
    {
        CompatStatus.Compatible => Tone.Good,
        CompatStatus.CompatibleWithWarnings => Tone.Warn,
        CompatStatus.Unknown or CompatStatus.NotAnalyzed => Tone.Info,
        CompatStatus.CampaignOnly => Tone.Campaign,
        _ => Tone.Bad,
    };

    /// <summary>One short paragraph a first-time user can follow.</summary>
    public static string Explanation(ModRecord mod, CompatStatus status, string? conflictsWith)
    {
        ArgumentNullException.ThrowIfNull(mod);
        var reason = mod.VersusBlockReason;
        return status switch
        {
            CompatStatus.Compatible => "EITOX puede incluirlo en el paquete Versus: solo cambia contenido que el juego carga en tu equipo.",
            CompatStatus.CompatibleWithWarnings when conflictsWith is not null =>
                $"Es compatible, pero comparte archivos con {conflictsWith}. En esos archivos solo se verá uno de los dos. Puedes incluirlo; al crear el paquete eliges cuál conservar.",
            CompatStatus.CompatibleWithWarnings =>
                "Es compatible, pero es un mapa: el servidor y todos los jugadores de la partida deben tenerlo instalado.",
            CompatStatus.Unknown => "EITOX no pudo determinar si funciona en Versus. Puedes incluirlo, pero no se garantiza el resultado.",
            CompatStatus.NotAnalyzed => "Todavía no se ha analizado. Pulsa «Actualizar» para analizarlo.",
            CompatStatus.CampaignOnly =>
                $"No corresponde al paquete Versus. {reason} Fuera del paquete sigue funcionando como complemento normal en las partidas que tú alojas.",
            CompatStatus.Incompatible => $"EITOX no lo incluye en el paquete Versus. Motivo: {reason}",
            _ => "El archivo VPK está dañado o incompleto, así que no se puede usar.",
        };
    }

    /// <summary>Every finding of the classifier, coloured, with the file that proves it.</summary>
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
                VersusTag.Incompatible or VersusTag.Gameplay => Tone.Bad,
                VersusTag.CampaignOnly or VersusTag.VScript => Tone.Campaign,
                VersusTag.Conflict => Tone.Warn,
                _ => Tone.Info,
            };
            if (points.All(p => p.Text != f.Reason))
            {
                points.Add(new(tone, f.Reason, f.Evidence));
            }
        }

        if (mod.Versus?.Verdict == VersusVerdict.Compatible)
        {
            points.Add(new(Tone.Good, "Comprobado en sus archivos: no trae VScript, ni cambios de daño o habilidades, ni mapas oficiales modificados."));
        }

        if (conflictsWith is not null)
        {
            points.Add(new(Tone.Warn, $"Comparte archivos con: {conflictsWith}."));
        }

        return points;
    }

    public static string Recommendation(CompatStatus status) => status switch
    {
        CompatStatus.Compatible => "Puedes seleccionarlo y crear el paquete.",
        CompatStatus.CompatibleWithWarnings => "Puedes incluirlo. Revisa «Conflictos y orden» para elegir qué mod se ve.",
        CompatStatus.Unknown => "Pruébalo en una partida local antes de jugar en línea.",
        CompatStatus.NotAnalyzed => "Pulsa «Actualizar» para analizarlo.",
        CompatStatus.CampaignOnly => "Úsalo en campaña local; no forma parte del paquete Versus.",
        CompatStatus.Incompatible => "No lo uses en Versus.",
        _ => "Vuelve a descargarlo o suscríbete de nuevo desde el Workshop.",
    };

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

    private static string JoinEs(List<string> parts) =>
        parts.Count == 1 ? parts[0] : string.Join(", ", parts.Take(parts.Count - 1)) + " y " + parts[^1];
}
