using ModLoader.Backup;
using ModLoader.Core;
using ModLoader.Logging;
using ModLoader.Services.Editing;
using ModLoader.Services.OwnMods;

namespace ModLoader.Services.MenuArt;

/// <summary>What the player made for one of the pictures of the menu: there is one of each place, the last.</summary>
public sealed record MenuArtDesign : OwnDesign
{
    public int Color { get; init; }
    public int Darken { get; init; }
    public int Blur { get; init; }

    /// <summary>Bottom first.</summary>
    public IReadOnlyList<DesignLayer> Layers { get; init; } = [];

    public override IEnumerable<string?> Files => Layers.Select(l => l.File);
}

public sealed class MenuArtStore(AppDataPaths paths, TrashBin trash, IOperationLog log) : DesignStore<MenuArtDesign>(paths, trash, log, "pantalla", "imagen.png")
{
    public MenuArtDesign? Of(MenuArtPlace place) => List().FirstOrDefault(d => d.Id == place.Id);
}
