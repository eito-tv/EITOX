using System.IO;
using ModLoader.Core;
using ModLoader.Library;

namespace ModLoader.App.Infrastructure;

/// <summary>The photo of a mod for the lists. The flashlight made here is a mod too: it has none while the flashlights are covered.</summary>
public static class ModPhoto
{
    /// <summary>Kept by <see cref="ViewModels.AppState"/> from the setting.</summary>
    public static bool CoversFlashlight { get; set; }

    public static string? Of(ModRecord? mod) => mod is null || (CoversFlashlight && IsFlashlight(mod)) ? null : mod.PreviewPath;

    public static bool IsFlashlight(ModRecord mod)
    {
        ArgumentNullException.ThrowIfNull(mod);
        return Path.GetFileName(mod.FileName).Equals(EitoxAddons.FlashlightFileName, StringComparison.OrdinalIgnoreCase);
    }
}
