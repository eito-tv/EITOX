using System.Globalization;
using ModLoader.Backgrounds;
using ModLoader.Backup;
using ModLoader.Core;
using ModLoader.Install;
using ModLoader.Library;
using ModLoader.Logging;
using ModLoader.Services.OwnMods;
using ModLoader.Sprays;
using ModLoader.Vpk;

namespace ModLoader.Services.Opening;

/// <summary>
/// «Menú del juego › Al abrir»: the picture the game shows while it opens. The game reads it before it loads the loose mods, so
/// only the package has it in time (<see cref="EitoxAddons.OpeningFileName"/>; H31 of docs/hallazgos.md).
/// </summary>
public sealed class OpeningService(GameInstallation game, InstallEngine engine, TransactionJournal journal, Func<Task<IReadOnlyList<ModRecord>>> scan, IOperationLog log)
    : CompanionService(EitoxAddons.OpeningFileName, "imagen al abrir", game, engine, journal, scan, log)
{
    private const string Stem = "materials/console/background", Wide = "_widescreen";

    /// <summary>The game shows one of five, each for normal and for wide screens (engine.dll: «console/background%02d%s»).</summary>
    public static MenuPart Part { get; } = new("apertura", "Imagen al abrir",
        [.. Enumerable.Range(1, 5).SelectMany(n => new[] { Texture(n, string.Empty), Texture(n, Wide) })]);

    private uint? _game;

    protected override bool SeesLoose => false;

    protected override string OwnPlace => Part.Files[0];

    /// <summary>What the game shows now on a wide screen: the picture of the package or its own.</summary>
    public RgbaImage? Shown()
    {
        var package = Path.Combine(Installation.Root, InstallEngine.MountFolderName, InstallEngine.PakName);
        if (File.Exists(package) && VpkArchive.Open(package) is var pak && pak.Find(Texture(1, Wide)) is { } entry)
        {
            return VtfFile.ReadFrames(pak.ReadEntry(entry, VpkArchive.MaxImageBytes))[0];
        }

        return GamePaks.Open(Installation, Log).Read(Texture(1, Wide)) is { } own ? VtfFile.ReadFrames(own)[0] : null;
    }

    /// <summary>What the player called the one they put here.</summary>
    public string? NameIn(IReadOnlyList<ModRecord> mods)
    {
        ArgumentNullException.ThrowIfNull(mods);
        return mods.FirstOrDefault(IsOurs)?.DisplayTitle is { } title ? title[(title.IndexOf(": ", StringComparison.Ordinal) is var at and >= 0 ? at + 2 : 0)..] : null;
    }

    /// <param name="preview">Its picture for the library (PNG).</param>
    public Task<PartResult> UseAsync(RgbaImage picture, string name, byte[]? preview = null, IProgress<MountProgress>? progress = null) => Task.Run(() =>
    {
        ArgumentNullException.ThrowIfNull(picture);
        var paks = GamePaks.Open(Installation, Log);
        // Square textures the game stretches over the screen: the picture is cut to the shape of the screen and then squeezed.
        byte[] Fit(string file, double shape)
        {
            var original = VtfFile.ReadInfo(paks.Read(file) ?? throw Missing());
            var cut = ImageOps.Fit(picture, (int)Math.Round(original.Height * shape), original.Height, FitMode.Cover);
            return MenuIconService.BuildTexture(ImageOps.Fit(cut, original.Width, original.Height, FitMode.Stretch), original);
        }

        var (normal, wide) = (Fit(Texture(1, string.Empty), 4 / 3d), Fit(Texture(1, Wide), 16 / 9d));
        var files = Part.Files.ToDictionary(f => f, f => f.Contains(Wide, StringComparison.Ordinal) ? wide : normal);
        return PutAsync(CrcOf(files), () => new Content(name, [.. files.Select(f => VpkSourceFile.FromBytes(f.Key, f.Value))], preview), progress);
    });

    /// <summary>The game's own again.</summary>
    public Task<PartResult> UseGameAsync(IProgress<MountProgress>? progress = null) =>
        PutAsync(GameCrc(), () => new Content("la del juego", [.. (Own() ?? throw Missing()).Select(f => VpkSourceFile.FromBytes(f.Key, f.Value))], null), progress);

    protected override uint? GameCrc() => _game ??= Own() is { } own ? CrcOf(own) : null;

    protected override IReadOnlyDictionary<string, uint> PlacesIn(VpkArchive archive)
    {
        ArgumentNullException.ThrowIfNull(archive);
        return Part.Files.Select(archive.Find).OfType<VpkEntry>().ToDictionary(e => e.Path, e => e.Crc);
    }

    protected override bool IsAlone(VpkArchive archive)
    {
        ArgumentNullException.ThrowIfNull(archive);
        return archive.Entries.All(e => VpkMerger.IsPerAddonMetadata(e.Path) || e.Path.StartsWith(Stem, StringComparison.Ordinal));
    }

    /// <summary>The ones of the player's own game, all of them; EITOX does not bring them.</summary>
    private Dictionary<string, byte[]>? Own()
    {
        var paks = GamePaks.Open(Installation, Log);
        var own = Part.Files.ToDictionary(f => f, paks.Read);
        return own.Values.Any(v => v is null) ? null : own.ToDictionary(f => f.Key, f => f.Value!);
    }

    private static uint? CrcOf(Dictionary<string, byte[]> files) => Whole(files.ToDictionary(f => f.Key, f => Crc32.Compute(f.Value)));

    private static ModLoaderException Missing() =>
        new(ErrorCode.NotFound, "No pudimos leer la imagen de tu juego. Verifica sus archivos en Steam y prueba otra vez.");

    private static string Texture(int number, string kind) => string.Create(CultureInfo.InvariantCulture, $"{Stem}{number:00}{kind}.vtf");
}
