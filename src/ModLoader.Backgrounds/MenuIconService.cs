using ModLoader.Backup;
using ModLoader.Core;
using ModLoader.Logging;
using ModLoader.Sprays;
using ModLoader.Vpk;

namespace ModLoader.Backgrounds;

/// <summary>A game mode icon of the menu: its texture name in materials/vgui and its name in Spanish.</summary>
public sealed record MenuIcon(string Id, string Name)
{
    public string TexturePath => $"materials/vgui/menu_mode_{Id}.vtf";
}

/// <summary>An icon with the game's own picture and, when the player changed it, the replacement.</summary>
public sealed record MenuIconState(MenuIcon Icon, RgbaImage? Original, VtfInfo? OriginalInfo, RgbaImage? Replacement);

/// <summary>
/// «Menú principal › Íconos»: the mode icons of the menu (the big square on the left of the match selection and the row of
/// thumbnails). They are textures inside the game's pak01_dir.vpk; the player's replacements go into one addon of EITOX's own,
/// addons\eitox_menu_iconos.vpk, enabled in addonlist.txt. Addons are mounted above the game's files (that is how the
/// community's menu mods work; loose files in left4dead2\ would not cover the icons the update folder brings). Only that
/// addon and its addonlist.txt entry are ever written, through the journal; pak01_dir.vpk is never touched. The library does
/// not list the addon (see <see cref="EitoxAddons"/>), so Versus packages never switch it off.
/// </summary>
public sealed class MenuIconService(GameInstallation game, AppDataPaths paths, TransactionJournal journal, Func<bool> isGameRunning, IOperationLog log)
{
    /// <summary>The mode icons of L4D2's menu, as in the game's VPKs (update first).</summary>
    public static IReadOnlyList<MenuIcon> Icons { get; } =
    [
        new("campaign", "Campaña"),
        new("versus", "Versus"),
        new("survival", "Supervivencia"),
        new("scavenge", "Búsqueda"),
        new("realism", "Realismo"),
        new("realismversus", "Realismo Versus"),
        new("versussurvival", "Supervivencia Versus"),
        new("mutation", "Mutaciones"),
        new("singleplayer", "Un jugador"),
        new("offline_coop", "Cooperativo sin conexión"),
    ];

    private readonly OwnAddon _addon = new(game, journal, EitoxAddons.MenuIconsFileName, "EITOX - Iconos del menu", "Iconos propios de los modos del menu, hechos con EITOX.");

    public string AddonPath => _addon.FilePath;

    private string StoreDir => Path.Combine(paths.Storage, "menu-icons");

    private string StoredReplacement(MenuIcon icon) => Path.Combine(StoreDir, $"{icon.Id}.vtf");

    /// <summary>Every icon with its original (read from the game, not copied anywhere) and the player's replacement, if any.</summary>
    public IReadOnlyList<MenuIconState> GetIcons()
    {
        var paks = GamePaks.Open(game, log);
        var result = new List<MenuIconState>();
        foreach (var icon in Icons)
        {
            RgbaImage? original = null;
            VtfInfo? info = null;
            if (paks.Read(icon.TexturePath) is { } bytes)
            {
                info = VtfFile.ReadInfo(bytes);
                original = VtfFile.ReadFrames(bytes)[0];
            }

            RgbaImage? replacement = null;
            if (File.Exists(StoredReplacement(icon)))
            {
                replacement = VtfFile.ReadFrames(File.ReadAllBytes(StoredReplacement(icon)))[0];
            }

            result.Add(new MenuIconState(icon, original, info, replacement));
        }

        return result;
    }

    /// <summary>
    /// The texture that replaces <paramref name="icon"/>: <paramref name="picture"/> filling the original's size (cropped from its
    /// centre to the same proportion), in the original's format, with mipmaps like the original.
    /// </summary>
    public static byte[] BuildTexture(RgbaImage picture, VtfInfo original)
    {
        ArgumentNullException.ThrowIfNull(picture);
        ArgumentNullException.ThrowIfNull(original);
        var fitted = ImageOps.Fit(picture, original.Width, original.Height, FitMode.Cover);
        var format = original.Format is VtfFormat.Dxt1 or VtfFormat.Dxt5 or VtfFormat.Rgba8888 or VtfFormat.Bgra8888 ? original.Format : VtfFormat.Dxt1;
        var flags = original.Flags & (VtfOptions.NoMip | VtfOptions.NoLod | VtfOptions.ClampS | VtfOptions.ClampT);
        return VtfFile.Write([fitted], format, mipmaps: original.MipCount > 1, flags);
    }

    /// <summary>Replaces one icon with <paramref name="picture"/> and rebuilds the addon. The game must be closed.</summary>
    public void SetIcon(MenuIcon icon, RgbaImage picture)
    {
        ArgumentNullException.ThrowIfNull(icon);
        EnsureGameClosed();
        var original = GetIcons().First(s => s.Icon.Id == icon.Id).OriginalInfo
            ?? throw new ModLoaderException(ErrorCode.NotFound, $"No se encontró el ícono «{icon.Name}» en los archivos del juego.");
        Directory.CreateDirectory(StoreDir);
        AtomicFile.WriteAllBytes(StoredReplacement(icon), BuildTexture(picture, original));
        RebuildAddon($"Cambiar el ícono «{icon.Name}» del menú");
    }

    /// <summary>Back to the game's own icon (the others the player changed stay).</summary>
    public void Revert(MenuIcon icon)
    {
        ArgumentNullException.ThrowIfNull(icon);
        EnsureGameClosed();
        if (File.Exists(StoredReplacement(icon)))
        {
            File.Delete(StoredReplacement(icon));
        }

        RebuildAddon($"Volver al ícono original «{icon.Name}»");
    }

    /// <summary>Every icon back to the game's own: the addon and its addonlist.txt entry go away.</summary>
    public void RevertAll()
    {
        EnsureGameClosed();
        if (Directory.Exists(StoreDir))
        {
            foreach (var f in Directory.EnumerateFiles(StoreDir, "*.vtf"))
            {
                File.Delete(f);
            }
        }

        RebuildAddon("Volver a los íconos originales del menú");
    }

    /// <summary>Writes the addon with the stored replacements or, with none left, takes it away.</summary>
    private void RebuildAddon(string label)
    {
        var replacements = Icons.Where(i => File.Exists(StoredReplacement(i))).ToList();
        _addon.Write(label, [.. replacements.Select(i => VpkSourceFile.FromBytes(i.TexturePath, File.ReadAllBytes(StoredReplacement(i))))]);
        log.Info("menu-icons", $"{label}: {replacements.Count} ícono(s) propio(s).");
    }

    public bool IsAddonActive() => _addon.IsActive();

    private void EnsureGameClosed()
    {
        if (isGameRunning())
        {
            throw new ModLoaderException(ErrorCode.GameRunning, "Cierra Left 4 Dead 2 para cambiar los íconos del menú.");
        }
    }
}
