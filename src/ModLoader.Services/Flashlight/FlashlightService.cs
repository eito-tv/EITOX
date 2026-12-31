using System.Globalization;
using System.Text;
using ModLoader.Backgrounds;
using ModLoader.Backup;
using ModLoader.Core;
using ModLoader.Install;
using ModLoader.Library;
using ModLoader.Logging;
using ModLoader.Services.OwnMods;
using ModLoader.Sprays;
using ModLoader.Vpk;

namespace ModLoader.Services.Flashlight;

/// <param name="Preview">Its picture for the library (PNG), if there is one.</param>
public sealed record FlashlightTexture(string Name, byte[] Texture, byte[]? Preview);

/// <summary>
/// The flashlight of the game is one texture (<see cref="EitoxAddons.FlashlightFileName"/>). With it go the weapons of the player's
/// game, changed so that it is upright with all of them (<see cref="WeaponLight"/>); the ones a mod brings are changed when the
/// package is made.
/// </summary>
public sealed class FlashlightService(GameInstallation game, InstallEngine engine, TransactionJournal journal, Func<Task<IReadOnlyList<ModRecord>>> scan, IOperationLog log)
    : CompanionService(EitoxAddons.FlashlightFileName, "linterna", game, engine, journal, scan, log)
{
    public const string TexturePath = "materials/effects/flashlight001.vtf";

    /// <summary>What goes with the texture: a mod with nothing but these is only a flashlight.</summary>
    private const string TextureStem = "materials/effects/flashlight001";

    private byte[]? _game;

    /// <summary>Two flashlights with the same contents are the same one.</summary>
    public static uint CrcOf(byte[] texture) => Crc32.Compute(texture);

    /// <summary>The texture of the player's own game; EITOX does not bring it.</summary>
    public byte[]? GameTexture() => _game ??= GamePaks.Open(Installation, Log).Read(TexturePath);

    public RgbaImage? GamePicture() => GameTexture() is { } bytes ? Picture(bytes, "la del juego") : null;

    public RgbaImage? PictureOf(ModPart flashlight)
    {
        ArgumentNullException.ThrowIfNull(flashlight);
        return Picture(TextureOf(flashlight), flashlight.Mod.DisplayTitle);
    }

    /// <summary>The one that is in the game now, as the player sees it; null while it is the game's own or it cannot be read.</summary>
    public RgbaImage? Worn(PartState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (state.Shown is null || state.Shown == state.Game)
        {
            return null;
        }

        if (state.Package is not null and not PartState.None && Package() is { } package && package.Find(TexturePath) is { } entry)
        {
            var picture = Picture(package.ReadEntry(entry, VpkArchive.MaxImageBytes), "tu paquete");
            return picture is null || MarkOf(package, entry) is not null ? picture : FlashlightPainter.Upright(picture);
        }

        return state.Loose.FirstOrDefault() is { } loose && PictureOf(loose) is { } seen ? FlashlightPainter.Upright(seen) : null;
    }

    /// <summary>One made here.</summary>
    public Task<PartResult> UseAsync(FlashlightTexture flashlight, IProgress<MountProgress>? progress = null)
    {
        ArgumentNullException.ThrowIfNull(flashlight);
        return PutAsync(CrcOf(flashlight.Texture), () => ContentOf(flashlight), progress);
    }

    /// <summary>The one of a mod, which stays as it is, on or off. It is drawn for the turn of most weapons: here it goes upright.</summary>
    public Task<PartResult> UseAsync(ModPart flashlight, IProgress<MountProgress>? progress = null)
    {
        ArgumentNullException.ThrowIfNull(flashlight);
        return PutAsync(flashlight.Crc, () => ContentOf(flashlight), progress);
    }

    /// <summary>The game's own again.</summary>
    public Task<PartResult> UseGameAsync(IProgress<MountProgress>? progress = null) =>
        PutAsync(GameCrc(), () => new Content("la del juego", [VpkSourceFile.FromBytes(TexturePath,
            GameTexture() ?? throw new ModLoaderException(ErrorCode.NotFound, "No pudimos leer la linterna de tu juego. Verifica sus archivos en Steam y prueba otra vez."))], null), progress);

    private Content ContentOf(FlashlightTexture flashlight) => Upright(flashlight, CrcOf(flashlight.Texture));

    private Content ContentOf(ModPart flashlight)
    {
        var (name, texture, preview) = (flashlight.Mod.DisplayTitle, TextureOf(flashlight), PreviewOf(flashlight.Mod));
        return Picture(texture, name) is { } picture
            ? Upright(new FlashlightTexture(name, FlashlightPainter.Texture(FlashlightPainter.Upright(picture)), preview), flashlight.Crc)
            : new Content(name, [VpkSourceFile.FromBytes(TexturePath, texture)], preview); // it cannot be turned: as its author left it
    }

    /// <param name="origin">Whose it is, by its contents: the texture of a mod is not the same after turning it.</param>
    private Content Upright(FlashlightTexture flashlight, uint origin) => new(flashlight.Name,
    [
        VpkSourceFile.FromBytes(TexturePath, flashlight.Texture),
        VpkSourceFile.FromBytes(WeaponLight.MarkPath, Encoding.ASCII.GetBytes($"{CrcOf(flashlight.Texture):x8} {origin:x8}")),
        .. Weapons(),
    ], flashlight.Preview);

    private IEnumerable<VpkSourceFile> Weapons()
    {
        var paks = GamePaks.Open(Installation, Log);
        foreach (var path in paks.Find(WeaponLight.IsHeld).Order(StringComparer.Ordinal))
        {
            if (paks.Read(path) is { } own && WeaponLight.Free(own) is var free && !ReferenceEquals(free, own))
            {
                yield return VpkSourceFile.FromBytes(path, free);
            }
        }
    }

    /// <summary>Steam has changed the weapons since the flashlight was put: with the old ones they would look broken.</summary>
    public bool AreWeaponsOld()
    {
        var own = Path.Combine(Installation.AddonsDir, EitoxAddons.FlashlightFileName);
        if (!File.Exists(own) || VpkArchive.Open(own) is not { } archive || archive.Find(WeaponLight.MarkPath) is null)
        {
            return false;
        }

        var paks = GamePaks.Open(Installation, Log);
        return archive.Entries.Where(e => WeaponLight.IsHeld(e.Path))
            .Any(e => paks.Read(e.Path) is { } now && WeaponLight.BuildOf(now) != WeaponLight.BuildOf(archive.ReadEntry(e, WeaponLight.LargestModel)));
    }

    protected override bool AlwaysOurs(uint? wanted) => wanted != GameCrc();

    protected override uint? GameCrc() => GameTexture() is { } own ? CrcOf(own) : null;

    protected override string OwnPlace => TexturePath;

    protected override IReadOnlyDictionary<string, uint> PlacesIn(VpkArchive archive)
    {
        ArgumentNullException.ThrowIfNull(archive);
        return archive.Find(TexturePath) is { } entry ? new Dictionary<string, uint> { [TexturePath] = MarkOf(archive, entry) ?? entry.Crc } : new Dictionary<string, uint>();
    }

    /// <summary>Whose it is, when it was put upright with its weapons.</summary>
    private static uint? MarkOf(VpkArchive archive, VpkEntry texture)
    {
        // Another mod can have put its texture over ours: then the mark does not speak of it.
        if (archive.Find(WeaponLight.MarkPath) is { TotalLength: 17 } mark && Encoding.ASCII.GetString(archive.ReadEntry(mark, VpkArchive.MaxTextBytes)).Split(' ') is [var put, var origin]
            && uint.TryParse(put, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var crc) && crc == texture.Crc
            && uint.TryParse(origin, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var from))
        {
            return from;
        }

        return null;
    }

    protected override bool IsAlone(VpkArchive archive)
    {
        ArgumentNullException.ThrowIfNull(archive);
        return archive.Entries.All(e => VpkMerger.IsPerAddonMetadata(e.Path) || e.Path.StartsWith(TextureStem, StringComparison.Ordinal));
    }

    private static byte[] TextureOf(ModPart flashlight)
    {
        var archive = VpkArchive.Open(flashlight.Mod.FullPath);
        return archive.Find(TexturePath) is { } entry ? archive.ReadEntry(entry, VpkArchive.MaxImageBytes)
            : throw new ModLoaderException(ErrorCode.NotFound, $"«{flashlight.Mod.DisplayTitle}» ya no trae linterna.");
    }

    /// <summary>What a texture shows; null when it cannot be read.</summary>
    private RgbaImage? Picture(byte[] texture, string name)
    {
        try
        {
            return VtfFile.ReadFrames(texture)[0];
        }
        catch (ModLoaderException ex)
        {
            Log.Warn("linterna", $"No se pudo ver la linterna de «{name}»: {ex.Message}");
            return null;
        }
    }
}
