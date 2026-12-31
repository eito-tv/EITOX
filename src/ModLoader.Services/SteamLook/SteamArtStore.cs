using ModLoader.Backup;
using ModLoader.Core;
using ModLoader.Logging;
using ModLoader.Services.Editing;
using ModLoader.Services.OwnMods;
using ModLoader.Steam;

namespace ModLoader.Services.SteamLook;

/// <summary>What the player made for one of the pictures of Steam: there is one of each kind, the last.</summary>
public sealed record SteamArtDesign : OwnDesign
{
    public int Color { get; init; }

    /// <summary>Bottom first.</summary>
    public IReadOnlyList<DesignLayer> Layers { get; init; } = [];

    public override IEnumerable<string?> Files => Layers.Select(l => l.File);
}

public sealed class SteamArtStore(AppDataPaths paths, TrashBin trash, IOperationLog log) : DesignStore<SteamArtDesign>(paths, trash, log, "portada", "portada.png")
{
    public static string IdOf(SteamArtKind kind) => kind.ToString();

    public SteamArtDesign? Of(SteamArtKind kind) => List().FirstOrDefault(d => d.Id == IdOf(kind));
}
