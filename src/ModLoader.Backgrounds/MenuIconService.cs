using System.Text;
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

    /// <summary>The game's folders with a pak01_dir.vpk, highest priority first (the order of gameinfo.txt).</summary>
    private static readonly string[] GameFolders = ["update", "left4dead2_dlc3", "left4dead2_dlc2", "left4dead2_dlc1", GameInstallation.GameFolderName];

    public string AddonPath => Path.Combine(game.AddonsDir, EitoxAddons.MenuIconsFileName);

    private string StoreDir => Path.Combine(paths.Storage, "menu-icons");

    private string StoredReplacement(MenuIcon icon) => Path.Combine(StoreDir, $"{icon.Id}.vtf");

    /// <summary>Every icon with its original (read from the game, not copied anywhere) and the player's replacement, if any.</summary>
    public IReadOnlyList<MenuIconState> GetIcons()
    {
        var archives = OpenGameArchives();
        var result = new List<MenuIconState>();
        foreach (var icon in Icons)
        {
            RgbaImage? original = null;
            VtfInfo? info = null;
            foreach (var vpk in archives)
            {
                if (vpk.Find(icon.TexturePath) is { } entry)
                {
                    var bytes = vpk.ReadEntry(entry, VpkArchive.MaxImageBytes);
                    info = VtfFile.ReadInfo(bytes);
                    original = VtfFile.ReadFrames(bytes)[0];
                    break;
                }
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

    /// <summary>
    /// Writes the addon with the stored replacements and switches it on in addonlist.txt, or, with none left, removes both.
    /// One transaction: a failure puts the addon and addonlist.txt back as they were.
    /// </summary>
    private void RebuildAddon(string label)
    {
        var replacements = Icons.Where(i => File.Exists(StoredReplacement(i))).ToList();
        var key = AddonListFile.KeyFor(EitoxAddons.MenuIconsFileName);
        var addonExisted = File.Exists(AddonPath);
        using var tx = journal.Begin(label, [AddonPath, game.AddonListPath]);
        if (replacements.Count == 0)
        {
            tx.Step("quitar el addon de íconos", () =>
            {
                if (File.Exists(AddonPath))
                {
                    File.Delete(AddonPath);
                }
            });
            tx.Step("quitar su entrada de addonlist.txt", () => EditAddonList(list => list.Remove(key)));
        }
        else
        {
            if (!addonExisted)
            {
                tx.TrackCreated(AddonPath);
            }

            tx.Step("escribir el addon de íconos", () =>
            {
                var files = new List<VpkSourceFile>
                {
                    VpkSourceFile.FromBytes("addoninfo.txt", Encoding.UTF8.GetBytes(AddonInfo)),
                };
                files.AddRange(replacements.Select(i => VpkSourceFile.FromBytes(i.TexturePath, File.ReadAllBytes(StoredReplacement(i)))));
                Directory.CreateDirectory(game.AddonsDir);
                AtomicFile.Write(AddonPath, output => VpkWriter.Write(output, files));
            });
            tx.Step("activarlo en addonlist.txt", () => EditAddonList(list => list.Set(key, true)));
        }

        tx.Commit();
        log.Info("menu-icons", $"{label}: {replacements.Count} ícono(s) propio(s).");
    }

    /// <summary>Whether the addon is in place and switched on (a package or another tool could have changed addonlist.txt).</summary>
    public bool IsAddonActive() =>
        File.Exists(AddonPath) && File.Exists(game.AddonListPath)
        && AddonListFile.Load(game.AddonListPath).Get(AddonListFile.KeyFor(EitoxAddons.MenuIconsFileName)) == true;

    private void EditAddonList(Action<AddonListFile> change)
    {
        var list = AddonListFile.Load(game.AddonListPath);
        change(list);
        list.Save(game.AddonListPath);
    }

    private const string AddonInfo = """
        "AddonInfo"
        {
            addonSteamAppID     550
            addontitle          "EITOX - Iconos del menu"
            addonversion        1
            addonauthor         "EITOX"
            addonDescription    "Iconos propios de los modos del menu, hechos con EITOX."
            addonContent_Campaign 0
        }
        """;

    private List<VpkArchive> OpenGameArchives()
    {
        var archives = new List<VpkArchive>();
        foreach (var folder in GameFolders)
        {
            var pak = Path.Combine(game.Root, folder, "pak01_dir.vpk");
            if (File.Exists(pak))
            {
                try
                {
                    archives.Add(VpkArchive.Open(pak));
                }
                catch (ModLoaderException ex)
                {
                    log.Warn("menu-icons", $"No se pudo leer {pak}: {ex.Message}");
                }
            }
        }

        return archives;
    }

    private void EnsureGameClosed()
    {
        if (isGameRunning())
        {
            throw new ModLoaderException(ErrorCode.GameRunning, "Cierra Left 4 Dead 2 para cambiar los íconos del menú.");
        }
    }
}
