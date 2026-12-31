using ModLoader.Backup;
using ModLoader.Core;
using ModLoader.Logging;
using ModLoader.Services.OwnMods;

namespace ModLoader.Services.Crosshair;

/// <summary>A crosshair of «Mis miras».</summary>
public sealed record CrosshairDesign : OwnDesign
{
    public CrosshairLook Look { get; init; } = new();

    public override IEnumerable<string?> Files => Look.Pieces.Select(p => p.File);
}

public sealed class CrosshairStore(AppDataPaths paths, TrashBin trash, IOperationLog log) : DesignStore<CrosshairDesign>(paths, trash, log, "mira");
