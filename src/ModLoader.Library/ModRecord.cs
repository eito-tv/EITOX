using ModLoader.Vpk;

namespace ModLoader.Library;

public enum ModSource
{
    Local,
    Workshop,
}

public enum ModCategory
{
    Other,
    Campaign,
    Map,
    Survivor,
    Infected,
    Weapon,
    Sound,
    Interface,
    Script,
    Visual,
}

/// <summary>One installed addon as seen by the library. Immutable snapshot; rescans produce new records.</summary>
public sealed record ModRecord
{
    public required string Id { get; init; }
    public required string FileName { get; init; }
    public required string FullPath { get; init; }
    public required ModSource Source { get; init; }
    public ulong? WorkshopId { get; init; }
    public required long SizeBytes { get; init; }
    public required DateTime ModifiedUtc { get; init; }
    public bool? EnabledInAddonList { get; init; }
    public bool Subscribed { get; init; }
    public AddonInfo? Info { get; init; }
    public bool IsValid { get; init; } = true;
    public IReadOnlyList<string> Errors { get; init; } = [];
    public string? PreviewPath { get; init; }
    public WorkshopDetails? Workshop { get; init; }

    /// <summary>Served by ModLoader's Versus load path (mods/pak01_dir.vpk + "Game mods" in gameinfo.txt).</summary>
    public bool Mounted { get; init; }

    /// <summary>Loaded by the game in some way: through the Versus load path or the official addons system.</summary>
    public bool IsActive => Mounted || EnabledInAddonList == true;

    /// <summary>Versus classification from the files inside the VPK (see <see cref="VersusClassifier"/>).</summary>
    public VersusAssessment? Versus { get; init; }

    /// <summary>
    /// Ships VScripts (scripts/vscripts/*.nut|.nuc). VScripts only run on the server that hosts the match, so in Versus
    /// (dedicated or official servers) they never run for the player: these mods only work in a local campaign.
    /// </summary>
    public bool UsesVScript => Versus?.Has(VersusTag.VScript) ?? Info?.Content.HasFlag(AddonContent.Script) == true;

    /// <summary>Menu/loading resources only (see <see cref="LocalResourceClassifier"/>); null until analysed.</summary>
    public LocalResourceAssessment? LocalResources { get; init; }

    /// <summary>Made only of menu and loading resources: it can be installed as a local addon instead of being packaged.</summary>
    public bool CanInstallLocally => IsValid && LocalResources?.Eligible == true;

    /// <summary>For a Workshop mod: the local copy EITOX installed in addons/ (null when there is none).</summary>
    public string? LocalCopyPath { get; init; }

    /// <summary>For a local addon: the Workshop mod it is EITOX's local copy of (its id).</summary>
    public string? LocalCopyOf { get; init; }

    /// <summary>
    /// A menu/loading mod that the game already loads as a local addon (it is in addons/ and switched on, or it has a local
    /// copy). It is kept out of packages while it stays installed that way, so it never loads twice.
    /// </summary>
    public bool InstalledAsLocal => CanInstallLocally && ((Source == ModSource.Local && EnabledInAddonList == true) || LocalCopyPath is not null);

    /// <summary>
    /// Ships a map (a .bsp under maps/), a campaign (missions/) or replaces an official map. Maps never go into the Versus
    /// package, whatever the analysis says: they keep loading from addons in the matches the player hosts.
    /// </summary>
    public bool IsMap => (Info?.Content ?? AddonContent.None).HasFlag(AddonContent.Map)
        || (Info?.Content ?? AddonContent.None).HasFlag(AddonContent.Campaign)
        || Versus?.Has(VersusTag.Map) == true;

    /// <summary>May go into the Versus package: valid, not a map, not installed as local, and classified compatible (or unknown, with a warning).</summary>
    public bool VersusCompatible => IsValid && !IsMap && !InstalledAsLocal && (Versus?.Selectable ?? !UsesVScript);

    public string VersusLabel => !IsValid ? "Dañado" : IsMap ? "Mapa" : InstalledAsLocal ? "Instalado como local" : Versus?.Label ?? (UsesVScript ? "Exclusivo de campaña" : "Compatible con Versus");

    /// <summary>Why the mod cannot go into the Versus package (null when it can).</summary>
    public string? VersusBlockReason => !IsValid ? "VPK dañado o incompleto."
        : IsMap ? "Es un mapa: los mapas no van en el paquete Versus. Siguen funcionando desde addons en las partidas que alojas tú."
        : InstalledAsLocal ? "Está instalado como local: el juego ya lo carga desde addons, así que no hace falta en el paquete. Quita la instalación local si prefieres añadirlo."
        : VersusCompatible ? null
        : Versus?.Findings.FirstOrDefault(f => f.Tag is VersusTag.Incompatible or VersusTag.CampaignOnly)?.Reason
          ?? (Versus is { Findings.Count: > 0 } v ? v.Findings[^1].Reason : null) ?? "Usa VScript: solo funciona en campaña local.";

    /// <summary>Key used in addonlist.txt (relative to addons/).</summary>
    public string AddonListKey => Source == ModSource.Workshop ? $"workshop\\{FileName}" : FileName;

    public string DisplayTitle =>
        Workshop?.Title ?? Info?.Title ?? (WorkshopId is { } id ? $"Workshop {id}" : Path.GetFileNameWithoutExtension(FileName));

    public ModCategory Category => Categorize(Info?.Content ?? AddonContent.None);

    public static ModCategory Categorize(AddonContent c) => c switch
    {
        _ when c.HasFlag(AddonContent.Campaign) => ModCategory.Campaign,
        _ when c.HasFlag(AddonContent.Map) => ModCategory.Map,
        _ when c.HasFlag(AddonContent.Survivor) => ModCategory.Survivor,
        _ when c.HasFlag(AddonContent.Infected) => ModCategory.Infected,
        _ when c.HasFlag(AddonContent.Weapon) => ModCategory.Weapon,
        _ when c.HasFlag(AddonContent.Script) => ModCategory.Script,
        _ when c.HasFlag(AddonContent.Interface) => ModCategory.Interface,
        _ when c.HasFlag(AddonContent.Sound) && (c & ~AddonContent.Sound) == 0 => ModCategory.Sound,
        _ when c.HasFlag(AddonContent.Material) || c.HasFlag(AddonContent.Model) || c.HasFlag(AddonContent.Particle) => ModCategory.Visual,
        _ when c.HasFlag(AddonContent.Sound) => ModCategory.Sound,
        _ => ModCategory.Other,
    };
}

/// <summary>Public metadata returned by the official Steam Web API (ISteamRemoteStorage/GetPublishedFileDetails).</summary>
public sealed record WorkshopDetails(
    ulong Id,
    string? Title,
    string? Description,
    string? PreviewUrl,
    string? FileUrl,
    long? FileSize,
    DateTimeOffset? TimeUpdated,
    IReadOnlyList<string> Tags);
