namespace ModLoader.Services.Flashlight;

/// <summary>What lights behind the pictures.</summary>
public enum LightKind
{
    /// <summary>Only what the pictures light.</summary>
    None,

    /// <summary>A smooth round light.</summary>
    Smooth,

    /// <summary>A picture of a light: the game's own flashlight or the one of a mod, to change it.</summary>
    Picture,
}

public enum RingKind
{
    None,
    Rainbow,
    Color,
}

/// <summary>
/// The game turns the light a quarter to the right with some weapons and leaves it upright with others (docs/hallazgos.md):
/// a drawing can only be upright with one of the two groups.
/// </summary>
public enum WeaponGroup
{
    /// <summary>Most of them: submachine guns, M16, AK, every shotgun, M60, grenade launcher, military sniper and Magnum.</summary>
    Rifles,

    /// <summary>Pistol, MP5, hunting rifle, AWP, melee and what is carried in the hand.</summary>
    Pistols,
}

/// <summary>Everything of a flashlight but its pictures.</summary>
public sealed record FlashlightLook
{
    /// <summary>To start from another light: as it is, until the player changes something.</summary>
    public static FlashlightLook Copy { get; } = new() { Light = LightKind.Picture, Softness = 0 };

    public LightKind Light { get; init; } = LightKind.Smooth;

    /// <summary>0xRRGGBB; white leaves the light behind as it is.</summary>
    public int LightColor { get; init; } = 0xFFFFFF;

    /// <summary>How strong the smooth light behind is, 0–100.</summary>
    public int LightLevel { get; init; } = 40;

    /// <summary>The whole flashlight, −100 (almost off) to 100 (four times the light).</summary>
    public int Brightness { get; init; }

    /// <summary>How big everything is, in percent of the texture (<see cref="FlashlightPainter.MostSize"/>).</summary>
    public int Size { get; init; } = 100;

    /// <summary>0, a clean edge; 100, it fades from the middle.</summary>
    public int Softness { get; init; } = 30;

    public RingKind Ring { get; init; }

    public int RingColor { get; init; } = 0x00E5FF;

    public WeaponGroup Upright { get; init; }
}
