namespace ModLoader.Core;

/// <summary>
/// Addons EITOX itself writes into the game's addons folder. They are not mods of the player's library: the library never
/// lists them, so creating, switching or emptying a Versus package never turns them off in addonlist.txt.
/// </summary>
public static class EitoxAddons
{
    /// <summary>The player's own icons for the game modes in the menu («Menú principal › Íconos»).</summary>
    public const string MenuIconsFileName = "eitox_menu_iconos.vpk";

    public static bool IsOwn(string path) =>
        string.Equals(Path.GetFileName(path), MenuIconsFileName, StringComparison.OrdinalIgnoreCase);
}
