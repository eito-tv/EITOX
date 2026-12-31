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

/// <summary>The flashlight of the game is one texture (<see cref="EitoxAddons.FlashlightFileName"/>).</summary>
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

    /// <summary>One made here.</summary>
    public Task<PartResult> UseAsync(FlashlightTexture flashlight, IProgress<MountProgress>? progress = null)
    {
        ArgumentNullException.ThrowIfNull(flashlight);
        return PutAsync(CrcOf(flashlight.Texture), () => ContentOf(flashlight), progress);
    }

    /// <summary>The one of a mod, which stays as it is, on or off.</summary>
    public Task<PartResult> UseAsync(ModPart flashlight, IProgress<MountProgress>? progress = null)
    {
        ArgumentNullException.ThrowIfNull(flashlight);
        return PutAsync(flashlight.Crc, () => ContentOf(new FlashlightTexture(flashlight.Mod.DisplayTitle, TextureOf(flashlight), PreviewOf(flashlight.Mod))), progress);
    }

    /// <summary>The game's own again.</summary>
    public Task<PartResult> UseGameAsync(IProgress<MountProgress>? progress = null) =>
        PutAsync(GameCrc(), () => ContentOf(new FlashlightTexture("la del juego",
            GameTexture() ?? throw new ModLoaderException(ErrorCode.NotFound, "No pudimos leer la linterna de tu juego. Verifica sus archivos en Steam y prueba otra vez."), null)), progress);

    private static Content ContentOf(FlashlightTexture flashlight) => new(flashlight.Name, [VpkSourceFile.FromBytes(TexturePath, flashlight.Texture)], flashlight.Preview);

    protected override uint? GameCrc() => GameTexture() is { } own ? CrcOf(own) : null;

    protected override string OwnPlace => TexturePath;

    protected override IReadOnlyDictionary<string, uint> PlacesIn(VpkArchive archive)
    {
        ArgumentNullException.ThrowIfNull(archive);
        return archive.Find(TexturePath) is { } entry ? new Dictionary<string, uint> { [TexturePath] = entry.Crc } : new Dictionary<string, uint>();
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
    public RgbaImage? PictureOf(byte[] texture, string name) => Picture(texture, name);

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
