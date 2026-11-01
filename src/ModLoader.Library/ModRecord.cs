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
