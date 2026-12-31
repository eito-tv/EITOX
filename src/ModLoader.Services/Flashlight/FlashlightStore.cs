using ModLoader.Backup;
using ModLoader.Core;
using ModLoader.Logging;
using ModLoader.Services.Editing;
using ModLoader.Services.OwnMods;

namespace ModLoader.Services.Flashlight;

/// <summary>A flashlight of «Mis linternas».</summary>
public sealed record FlashlightDesign : OwnDesign
{
    public FlashlightLook Look { get; init; } = new();

    /// <summary>The picture of <see cref="LightKind.Picture"/>: the game's own light or the one of a mod, copied.</summary>
    public string? LightFile { get; init; }

    /// <summary>Bottom first.</summary>
    public IReadOnlyList<DesignLayer> Layers { get; init; } = [];

    public override IEnumerable<string?> Files => Layers.Select(l => l.File).Append(LightFile);
}

public sealed class FlashlightStore(AppDataPaths paths, TrashBin trash, IOperationLog log) : DesignStore<FlashlightDesign>(paths, trash, log, "linterna");
