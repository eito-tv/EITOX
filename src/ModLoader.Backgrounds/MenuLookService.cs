using System.Globalization;
using System.Text;
using ModLoader.Backup;
using ModLoader.Core;
using ModLoader.Logging;
using ModLoader.Sprays;
using ModLoader.Vpk;

namespace ModLoader.Backgrounds;

/// <summary>Something of the game's menu the player can put their own in place of. Every one of its files gets the same content.</summary>
public sealed record MenuPart(string Id, string Name, IReadOnlyList<string> Files, double MaxSeconds = 0);

/// <summary>
/// «Menú del juego»: the picture the game shows while it opens, the song and the sounds of its menu. What the player puts goes
/// into one addon of EITOX's own, addons\eitox_menu.vpk (<see cref="OwnAddon"/>); the files of the game are only read. A copy of
/// each part is kept in the storage folder, so that changing one writes the others again.
/// </summary>
public sealed class MenuLookService(GameInstallation game, AppDataPaths paths, TransactionJournal journal, Func<bool> isGameRunning, IOperationLog log)
{
    private const string Wide = "_widescreen";

    private readonly OwnAddon _addon = new(game, journal, EitoxAddons.MenuLookFileName, "EITOX - Menu del juego", "Imagen al abrir, musica y sonidos propios del menu, puestos con EITOX.");

    /// <summary>The game shows one of five, each for normal and for wide screens (engine.dll: «console/background%02d%s»).</summary>
    public static MenuPart Opening { get; } = new("apertura", "Imagen al abrir",
        [.. Enumerable.Range(1, 5).SelectMany(n => new[] { Texture(n, string.Empty), Texture(n, Wide) })]);

    /// <summary>One for each campaign; the menu plays the one of the last campaign played.</summary>
    public static MenuPart Song { get; } = new("musica", "Música",
        [.. Enumerable.Range(1, 5).Select(n => string.Create(CultureInfo.InvariantCulture, $"sound/music/l4d2/l4d2_c{n}_pc.mp3"))], MaxSeconds: 600);

    public static IReadOnlyList<MenuPart> Sounds { get; } =
    [
        new("sonido-pasar", "Al pasar por una opción", ["sound/ui/menu_focus.wav", "sound/ui/buttonrollover.wav"], MaxSeconds: 1),
        new("sonido-elegir", "Al elegir", ["sound/ui/menu_accept.wav", "sound/ui/buttonclick.wav"], MaxSeconds: 3),
        new("sonido-volver", "Al volver atrás", ["sound/ui/menu_back.wav"], MaxSeconds: 3),
        new("sonido-invalido", "Cuando algo no se puede", ["sound/ui/menu_invalid.wav"], MaxSeconds: 3),
        new("sonido-cuenta", "Cuenta atrás de la partida", ["sound/ui/menu_countdown.wav"], MaxSeconds: 1),
    ];

    private static IEnumerable<MenuPart> Parts => [Opening, Song, .. Sounds];

    public string AddonPath => _addon.FilePath;

    private string StoreDir => Path.Combine(paths.Storage, "menu-look");

    public bool IsAddonActive() => _addon.IsActive();

    /// <summary>The picture the game brings for when it opens.</summary>
    public RgbaImage? OriginalOpening() => Picture(Texture(1, Wide));

    /// <summary>
    /// A still of one of the five backgrounds of the menu (0–4): the picture the game leaves on the screen when it closes, taken
    /// from the same scene as the video. The videos themselves may already be the player's.
    /// </summary>
    public RgbaImage? OriginalBackground(int index) =>
        Picture(string.Create(CultureInfo.InvariantCulture, $"materials/vgui/maps/background{index + 1:00}_exit{Wide}.vtf"));

    /// <summary>The game's own sound: they are loose files.</summary>
    public string? OriginalSound(MenuPart part)
    {
        ArgumentNullException.ThrowIfNull(part);
        var path = Path.Combine(game.Root, GameInstallation.GameFolderName, part.Files[0]);
        return File.Exists(path) ? path : null;
    }

    /// <summary>What the player called their file, or null when the part is the game's own.</summary>
    public string? NameOf(MenuPart part)
    {
        ArgumentNullException.ThrowIfNull(part);
        return File.Exists(NamePath(part)) ? File.ReadAllText(NamePath(part)) : null;
    }

    /// <summary>The player's file as the game gets it, to listen to it.</summary>
    public string? FileOf(MenuPart part)
    {
        ArgumentNullException.ThrowIfNull(part);
        return NameOf(part) is null ? null : StoredPath(part, part.Files[0]);
    }

    /// <summary>The player's picture for when the game opens, as a wide screen shows it.</summary>
    public RgbaImage? CurrentOpening() => NameOf(Opening) is null ? null : VtfFile.ReadFrames(File.ReadAllBytes(StoredPath(Opening, Texture(1, Wide))))[0];

    public void SetOpening(RgbaImage picture, string name)
    {
        ArgumentNullException.ThrowIfNull(picture);
        var paks = GamePaks.Open(game, log);
        // Square textures the game stretches over the screen: the picture is cut to the shape of the screen and then squeezed.
        byte[] Fit(string file, double shape)
        {
            var original = paks.Read(file) is { } bytes ? VtfFile.ReadInfo(bytes)
                : throw new ModLoaderException(ErrorCode.NotFound, "Esta versión del juego no tiene la imagen que sale al abrirlo.");
            var cut = ImageOps.Fit(picture, (int)Math.Round(original.Height * shape), original.Height, FitMode.Cover);
            return MenuIconService.BuildTexture(ImageOps.Fit(cut, original.Width, original.Height, FitMode.Stretch), original);
        }

        var (normal, wide) = (Fit(Texture(1, string.Empty), 4 / 3d), Fit(Texture(1, Wide), 16 / 9d));
        Change(Opening, "Cambiar la imagen que sale al abrir el juego", name, file => file.Contains(Wide, StringComparison.Ordinal) ? wide : normal);
    }

    /// <summary>Puts a song or a sound, already in the format of the game. The game must be closed.</summary>
    public void Set(MenuPart part, byte[] content, string name)
    {
        ArgumentNullException.ThrowIfNull(part);
        ArgumentNullException.ThrowIfNull(content);
        Change(part, $"Menú del juego: cambiar «{part.Name}»", name, _ => content);
    }

    /// <summary>Back to the game's own; the other parts stay.</summary>
    public void Revert(MenuPart part)
    {
        ArgumentNullException.ThrowIfNull(part);
        Change(part, $"Menú del juego: volver al original en «{part.Name}»", name: null, contentOf: null);
    }

    private void Change(MenuPart part, string label, string? name, Func<string, byte[]>? contentOf)
    {
        if (isGameRunning())
        {
            throw new ModLoaderException(ErrorCode.GameRunning, "Cierra Left 4 Dead 2 para cambiar su menú.");
        }

        var files = new List<VpkSourceFile>();
        foreach (var other in Parts.Where(p => p.Id != part.Id && NameOf(p) is not null))
        {
            files.AddRange(other.Files.Select(f => VpkSourceFile.FromBytes(f, File.ReadAllBytes(StoredPath(other, f)))));
        }

        if (contentOf is not null)
        {
            files.AddRange(part.Files.Select(f => VpkSourceFile.FromBytes(f, contentOf(f))));
        }

        _addon.Write(label, files);
        // Only once the game has it: a failure above leaves the copy and the addon saying the same.
        if (contentOf is null)
        {
            Forget(part);
        }
        else
        {
            Directory.CreateDirectory(StoreDir);
            foreach (var stored in part.Files.GroupBy(f => StoredPath(part, f)))
            {
                AtomicFile.WriteAllBytes(stored.Key, contentOf(stored.First()));
            }

            AtomicFile.WriteAllBytes(NamePath(part), Encoding.UTF8.GetBytes(name!));
        }

        log.Info("menu", $"{label}: {files.Count} archivo(s) propios.");
    }

    private void Forget(MenuPart part)
    {
        if (!Directory.Exists(StoreDir))
        {
            return;
        }

        foreach (var file in part.Files.Select(f => StoredPath(part, f)).Append(NamePath(part)).Distinct())
        {
            File.Delete(file);
        }

        if (!Directory.EnumerateFileSystemEntries(StoreDir).Any())
        {
            Directory.Delete(StoreDir);
        }
    }

    private static string Texture(int number, string kind) => string.Create(CultureInfo.InvariantCulture, $"materials/console/background{number:00}{kind}.vtf");

    private RgbaImage? Picture(string path) => GamePaks.Open(game, log).Read(path) is { } bytes ? VtfFile.ReadFrames(bytes)[0] : null;

    private string NamePath(MenuPart part) => Path.Combine(StoreDir, part.Id + ".txt");

    /// <summary>The files of a part are equal, but for the two shapes of the opening picture: one copy of each is enough.</summary>
    private string StoredPath(MenuPart part, string file) =>
        Path.Combine(StoreDir, part.Id + (file.Contains(Wide, StringComparison.Ordinal) ? Wide : string.Empty) + Path.GetExtension(file));
}
