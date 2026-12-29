using ModLoader.Backgrounds;
using ModLoader.Core;
using ModLoader.Library;
using ModLoader.Vpk;

namespace ModLoader.Services;

/// <summary>
/// The mods that are on and bring the same files as a part of the menu. Which of the two the game would use is not known, so
/// the player chooses: theirs or the mod's.
/// </summary>
public static class MenuRivals
{
    public static IReadOnlyList<ModRecord> Find(IEnumerable<ModRecord> mods, MenuPart part)
    {
        ArgumentNullException.ThrowIfNull(mods);
        ArgumentNullException.ThrowIfNull(part);
        return [.. mods.Where(m => m.IsActive && m.IsValid && Brings(m, part))];
    }

    private static bool Brings(ModRecord mod, MenuPart part)
    {
        try
        {
            var archive = VpkArchive.Open(mod.FullPath);
            return part.Files.Any(f => archive.Find(f) is not null);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ModLoaderException)
        {
            return false; // it can no longer be read: the library already says so
        }
    }
}
