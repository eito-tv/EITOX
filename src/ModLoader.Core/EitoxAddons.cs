namespace ModLoader.Core;

/// <summary>
/// Addons EITOX itself writes into the game's addons folder. They are not mods of the player's library: the library never
/// lists them, so creating, switching or emptying a Versus package never turns them off in addonlist.txt.
/// </summary>
public static class EitoxAddons
{
    /// <summary>The player's own icons for the game modes in the menu («Menú principal › Íconos»).</summary>
    public const string MenuIconsFileName = "eitox_menu_iconos.vpk";

    /// <summary>The player's own song and sounds for the menu («Menú del juego»).</summary>
    public const string MenuLookFileName = "eitox_menu.vpk";

    /// <summary>
    /// The flashlight in use («Linterna»). A mod like the others, seen in the library and put into the package, because only the
    /// package loads in every mode; see <see cref="IsCompanion"/>.
    /// </summary>
    public const string FlashlightFileName = "eitox_linterna.vpk";

    /// <summary>The crosshair in use («Mira»), like <see cref="FlashlightFileName"/>.</summary>
    public const string CrosshairFileName = "eitox_mira.vpk";

    /// <summary>The picture of when the game opens («Menú del juego › Al abrir»), like <see cref="FlashlightFileName"/>.</summary>
    public const string OpeningFileName = "eitox_apertura.vpk";

    /// <summary>
    /// Made by the player in EITOX and theirs whatever package they use: it goes along when they change to another one, and it is
    /// not part of the packages they save.
    /// </summary>
    /// <param name="fileOrId">A file name, a path or the id of a mod.</param>
    public static bool IsCompanion(string fileOrId) =>
        Path.GetFileName(fileOrId) is var name
        && (name.Equals(FlashlightFileName, StringComparison.OrdinalIgnoreCase) || name.Equals(CrosshairFileName, StringComparison.OrdinalIgnoreCase)
            || name.Equals(OpeningFileName, StringComparison.OrdinalIgnoreCase));

    public static bool IsOwn(string path) =>
        Path.GetFileName(path) is var name
        && (name.Equals(MenuIconsFileName, StringComparison.OrdinalIgnoreCase) || name.Equals(MenuLookFileName, StringComparison.OrdinalIgnoreCase));
}
