using ModLoader.Library;

namespace ModLoader.Services.OwnMods;

/// <summary>An installed mod that brings one (a flashlight, a crosshair).</summary>
/// <param name="Crc">What it is, by its contents; <see cref="PartState.None"/> when it brings the file with nothing in it.</param>
/// <param name="Places">The same for each file it can be in: two mods with it in different ones are seen at once.</param>
/// <param name="IsAlone">It brings nothing else: when it is not used it can be switched off whole.</param>
public sealed record ModPart(ModRecord Mod, uint Crc, bool IsAlone, IReadOnlyDictionary<string, uint> Places)
{
    /// <summary>On, without package.</summary>
    public bool IsLoose => Mod is { Mounted: false, IsActive: true };
}

/// <param name="Game">The game's own; null when it could not be read.</param>
/// <param name="Package">The one of the package; null when it brings none.</param>
/// <param name="IsOurs">What the package has was put here.</param>
/// <param name="Mods">The ones of every mod, in the package or not; first the ones in use.</param>
/// <param name="InPackage">The mods the ones of the package come from, when it was not put here.</param>
public sealed record PartState(uint? Game, uint? Package, bool IsOurs, IReadOnlyList<ModPart> Mods, IReadOnlyList<ModPart> InPackage)
{
    public const uint None = 0;

    /// <summary>Mods on their own, without package: in campaign they are also seen.</summary>
    public IEnumerable<ModPart> Loose => Mods.Where(m => m.Crc != None && m.IsLoose);

    /// <summary>The mods that are seen now.</summary>
    public IEnumerable<ModPart> Seen => Loose.Concat(InPackage);

    /// <summary>The one the game shows, by its contents: that is how it is known which of the list is in use.</summary>
    public uint? Shown => Package is not (null or None) ? Package : Loose.FirstOrDefault()?.Crc ?? Package ?? Game;
}

/// <summary>What is going to happen, to tell the player before.</summary>
/// <param name="Replaces">Mods that are seen now and will stop being seen. Empty: there is nothing to ask.</param>
/// <param name="Leaving">Mods of the package that are no longer here (or can no longer be in it) and would go out of it.</param>
public sealed record PartPlan(IReadOnlyList<ModRecord> Replaces, int Leaving);

/// <param name="Mods">In the package, with this one.</param>
/// <param name="StillCover">Loose mods that cannot go into a package (a map) and put their own over it in campaign.</param>
public sealed record PartResult(bool CreatedPackage, int Mods, IReadOnlyList<ModRecord> StillCover)
{
    /// <summary>It is in the game, but something around it could not be done; for the player.</summary>
    public string? Problem { get; init; }
}
