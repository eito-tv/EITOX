using System.Text;
using System.Text.RegularExpressions;
using ModLoader.Backgrounds;
using ModLoader.Backup;
using ModLoader.Config.Autoexec;
using ModLoader.Core;
using ModLoader.Install;
using ModLoader.Library;
using ModLoader.Logging;
using ModLoader.Services.OwnMods;
using ModLoader.Sprays;
using ModLoader.Vpk;

namespace ModLoader.Services.Crosshair;

/// <summary>A crosshair ready for the game (<see cref="CrosshairPainter.ForGame"/>).</summary>
/// <param name="Side">What it takes, in units of the interface.</param>
/// <param name="Preview">Its picture for the library (PNG), if there is one.</param>
public sealed record CrosshairTexture(string Name, int Side, byte[] Texture, byte[]? Preview);

/// <param name="Name">Of the one made here or the one of a mod; null while it is the game's own.</param>
/// <param name="Picture">Without the empty part around it; null when it cannot be known.</param>
/// <param name="Size">Of that picture, from end to end, in pixels of the screen (<see cref="CrosshairPainter.ScreenLines"/>).</param>
/// <param name="IsMissing">
/// Neither one: the player's went out with the package and the game's own was still off. It is not said to who plays without
/// crosshair because they want to: they never put one here.
/// </param>
public sealed record CrosshairNow(string? Name, RgbaImage? Picture, double Size, bool IsMissing)
{
    public static readonly CrosshairNow TheGames = new(null, null, 0, false);
}

/// <summary>
/// The crosshair of the player is a picture always in the middle of the screen (<see cref="HudCrosshair"/>), and the game's own is
/// switched off meanwhile: if not, both would be seen. With the game's own it is the other way round.
/// </summary>
public sealed partial class CrosshairService(
    GameInstallation game, InstallEngine engine, TransactionJournal journal, Func<Task<IReadOnlyList<ModRecord>>> scan, AutoexecService autoexec, IOperationLog log)
    : CompanionService(EitoxAddons.CrosshairFileName, "mira", game, engine, journal, scan, log)
{
    private const string Image = "eitox/mira", Images = "materials/vgui/", Cvar = "crosshair";

    private byte[]? _layout;
    private GamePaks? _paks;

    private GamePaks Paks => _paks ??= GamePaks.Open(Installation, Log);

    /// <summary>One made here.</summary>
    public Task<PartResult> UseAsync(CrosshairTexture crosshair, IProgress<MountProgress>? progress = null)
    {
        ArgumentNullException.ThrowIfNull(crosshair);
        return UseAsync(CrcOf(crosshair), () => ContentOf(crosshair), progress);
    }

    /// <summary>The one of a mod, which stays as it is, on or off.</summary>
    public Task<PartResult> UseAsync(ModPart crosshair, IProgress<MountProgress>? progress = null)
    {
        ArgumentNullException.ThrowIfNull(crosshair);
        return UseAsync(crosshair.Crc, () => ContentOf(crosshair.Mod), progress);
    }

    /// <summary>The game's own again: it opens when shooting and its colour is chosen in «Autoexec».</summary>
    public Task<PartResult> UseGameAsync(IProgress<MountProgress>? progress = null) =>
        UseAsync(PartState.None, () => new Content("la del juego", [VpkSourceFile.FromBytes(HudCrosshair.LayoutPath, GameLayout())], null), progress);

    private async Task<PartResult> UseAsync(uint wanted, Func<Content> content, IProgress<MountProgress>? progress)
    {
        var result = await PutAsync(wanted, content, progress).ConfigureAwait(false);
        var on = wanted == PartState.None;
        try
        {
            await Task.Run(() => ShowTheGames(on)).ConfigureAwait(false);
            return result;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ModLoaderException)
        {
            Log.Error("mira", "No se pudo cambiar «crosshair» en el autoexec.", ex);
            return result with
            {
                Problem = on ? "No pudimos encender la mira del juego: hazlo en «Autoexec», en «Mira del juego»."
                    : "No pudimos apagar la mira del juego y verás las dos: apágala en «Autoexec», en «Mira del juego».",
            };
        }
    }

    /// <summary>Is the game's own on? What the game remembers counts too: it saves it when it closes.</summary>
    public bool IsTheGamesOn()
    {
        var now = autoexec.Read();
        return (now.Document.GetEffective(Cvar) ?? now.Remembered.GetValueOrDefault(Cvar))?.Trim() is not ("0" or "0.0");
    }

    private void ShowTheGames(bool on)
    {
        if (IsTheGamesOn() != on)
        {
            autoexec.ApplyModule("crosshair", new Dictionary<string, string> { [Cvar] = on ? "1" : "0" });
        }
    }

    /// <summary>Which one is seen in the game, for the home page.</summary>
    public CrosshairNow Now(IReadOnlyList<ModRecord> mods)
    {
        ArgumentNullException.ThrowIfNull(mods);
        var state = Read(mods);
        var made = mods.FirstOrDefault(m => m.Source is ModSource.Local && m.FileName.Equals(EitoxAddons.CrosshairFileName, StringComparison.OrdinalIgnoreCase));
        if (state.Shown is null or PartState.None)
        {
            return new CrosshairNow(null, null, 0, made is { Mounted: false, IsActive: false } && !IsTheGamesOn());
        }

        var (mod, isOurs) = state.IsOurs || state.Seen.FirstOrDefault() is not { } other ? (made, true) : (other.Mod, false);
        if (mod is null)
        {
            return CrosshairNow.TheGames;
        }

        var name = isOurs && mod.DisplayTitle.StartsWith("Mira: ", StringComparison.Ordinal) ? mod.DisplayTitle["Mira: ".Length..] : mod.DisplayTitle;
        if (PictureOf(mod) is not { } picture)
        {
            return new CrosshairNow(name, null, 0, false);
        }

        var drawing = ImageOps.TrimTransparent([picture.Image])[0];
        return new CrosshairNow(name, drawing, Math.Max(drawing.Width * picture.Width / picture.Image.Width, drawing.Height * picture.Height / picture.Image.Height), false);
    }

    // ---------- What it looks like ----------

    /// <summary>As it is on the screen, with what it takes of it in pixels (<see cref="CrosshairPainter.ScreenLines"/>); null when it cannot be known.</summary>
    public (RgbaImage Image, double Width, double Height)? PictureOf(ModRecord mod)
    {
        ArgumentNullException.ThrowIfNull(mod);
        try
        {
            var archive = VpkArchive.Open(mod.FullPath);
            if (PanelsIn(archive) is not [var panel, ..] || TextureOf(panel, archive) is not { } path || (Find(archive, path, VpkArchive.MaxImageBytes) ?? Paks.Read(path)) is not { } texture)
            {
                return null; // a letter
            }

            return (VtfFile.ReadFrames(texture)[0], CrosshairPainter.SpanOf(panel.Wide), CrosshairPainter.SpanOf(panel.Tall));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ModLoaderException)
        {
            Log.Warn("mira", $"No se pudo ver la mira de «{mod.DisplayTitle}»: {ex.Message}");
            return null;
        }
    }

    // ---------- What identifies it ----------

    /// <summary>Two crosshairs in the same place with the same picture are the same one.</summary>
    public static uint CrcOf(CrosshairTexture crosshair)
    {
        ArgumentNullException.ThrowIfNull(crosshair);
        var side = crosshair.Side;
        return Identity([new HudPanel(string.Empty, Image, $"c-{side / 2}", $"c-{side / 2}", side, side)], path =>
            path.EndsWith(".vtf", StringComparison.Ordinal) ? Crc32.Compute(crosshair.Texture) : null, _ => Material);
    }

    /// <summary>One whose picture is nowhere does not count: there are mods of the interface with a place for the one of another mod.</summary>
    private static uint Identity(IReadOnlyList<HudPanel> panels, Func<string, uint?> crc, Func<string, string?> text)
    {
        var seen = panels.Select(p => (Panel: p, Picture: p.Image is { } image && TextureOf(text(MaterialPath(image))) is { } texture ? crc(texture) : null)).Where(p => p.Panel.Image is null || p.Picture is not null).ToList();
        return seen.Count == 0 ? PartState.None : Crc32.Compute(Encoding.UTF8.GetBytes(string.Join('\n', seen.Select(p =>
            $"{p.Panel.X} {p.Panel.Y} {p.Panel.Wide} {p.Panel.Tall} {p.Panel.Image} {p.Picture}"))));
    }

    /// <summary>The crosshairs of each file of the interface; none where there is not any, or it is not understood.</summary>
    private static IEnumerable<(string Path, IReadOnlyList<HudPanel> Panels)> LayoutsIn(VpkArchive archive) => archive.Entries.Where(e => HudCrosshair.IsLayout(e.Path)).OrderBy(e => e.Path, StringComparer.Ordinal)
        .Select(e => (e.Path, e.TotalLength <= VpkArchive.MaxTextBytes ? HudCrosshair.Read(archive.ReadEntry(e, VpkArchive.MaxTextBytes)) ?? [] : []));

    private static IReadOnlyList<HudPanel> PanelsIn(VpkArchive archive) => [.. LayoutsIn(archive).SelectMany(l => l.Panels)];

    /// <summary>The files of the pictures of these crosshairs.</summary>
    private IEnumerable<string> FilesOf(IEnumerable<HudPanel> panels, VpkArchive archive) =>
        panels.SelectMany(p => new[] { p.Image is { } image ? MaterialPath(image) : null, TextureOf(p, archive) }).OfType<string>().Distinct(StringComparer.Ordinal);

    private static string MaterialPath(string image) => $"{Images}{image.ToLowerInvariant()}.vmt";

    private static byte[]? Find(VpkArchive archive, string path, int most) => archive.Find(path) is { } entry && entry.TotalLength <= most ? archive.ReadEntry(entry, most) : null;

    /// <summary>Of the mod or, when it does not bring it, of the game.</summary>
    private string? TextIn(VpkArchive archive, string path) => (Find(archive, path, VpkArchive.MaxTextBytes) ?? Paks.Read(path)) is { } text ? Encoding.UTF8.GetString(text) : null;

    private uint? CrcIn(VpkArchive archive, string path) => archive.Find(path)?.Crc ?? (Paks.Read(path) is { } own ? Crc32.Compute(own) : null);

    private string? TextureOf(HudPanel panel, VpkArchive archive) => panel.Image is { } image ? TextureOf(TextIn(archive, MaterialPath(image))) : null;

    private static string? TextureOf(string? material) =>
        material is not null && !NotDrawn().IsMatch(material) && BaseTexture().Match(material) is { Success: true } m ? $"materials/{m.Groups[1].Value.Replace('\\', '/').Trim('/').ToLowerInvariant()}.vtf" : null;

    [GeneratedRegex("""^[^/\r\n]*?"?\$basetexture"?\s+"?([^"\s]+)""", RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex BaseTexture();

    /// <summary>As the one of the game with the name these mods use.</summary>
    [GeneratedRegex("""^\s*"?\$no_draw"?\s+"?1""", RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex NotDrawn();

    protected override uint? GameCrc() => PartState.None;

    protected override string OwnPlace => HudCrosshair.LayoutPath;

    protected override IReadOnlyDictionary<string, uint> PlacesIn(VpkArchive archive)
    {
        ArgumentNullException.ThrowIfNull(archive);
        return LayoutsIn(archive).ToDictionary(l => l.Path, l => Identity(l.Panels, p => CrcIn(archive, p), p => TextIn(archive, p)), StringComparer.Ordinal);
    }

    protected override bool IsAlone(VpkArchive archive)
    {
        ArgumentNullException.ThrowIfNull(archive);
        var panels = PanelsIn(archive);
        var files = FilesOf(panels, archive).ToHashSet(StringComparer.Ordinal);
        return panels.Count > 0 && archive.Entries.All(e =>
            e.Path == HudCrosshair.LayoutPath || files.Contains(e.Path) || e.Path.Contains("crosshair", StringComparison.Ordinal)
            || VpkMerger.IsPerAddonMetadata(e.Path.Split('/')[^1])); // some are packed with their information in a folder without name
    }

    // ---------- Its mod ----------

    /// <summary>Drawn as it is, over everything, without the light of the place.</summary>
    private const string Material = """
        "UnlitGeneric"
        {
        	"$basetexture" "vgui/eitox/mira"
        	"$translucent" "1"
        	"$vertexcolor" "1"
        	"$vertexalpha" "1"
        	"$ignorez" "1"
        }
        """;

    private Content ContentOf(CrosshairTexture crosshair) => new(crosshair.Name,
    [
        VpkSourceFile.FromBytes(HudCrosshair.LayoutPath, WithCrosshair(HudCrosshair.Block(Image, crosshair.Side))),
        VpkSourceFile.FromBytes($"{Images}{Image}.vmt", Encoding.ASCII.GetBytes(Material)),
        VpkSourceFile.FromBytes($"{Images}{Image}.vtf", crosshair.Texture),
    ], crosshair.Preview);

    private Content ContentOf(ModRecord mod)
    {
        var archive = VpkArchive.Open(mod.FullPath);
        var panels = PanelsIn(archive);
        if (panels.Count == 0)
        {
            throw new ModLoaderException(ErrorCode.NotFound, $"«{mod.DisplayTitle}» ya no trae mira.");
        }

        var files = FilesOf(panels, archive).Select(archive.Find).OfType<VpkEntry>().Select(e => VpkSourceFile.FromBytes(e.Path, archive.ReadEntry(e, VpkArchive.MaxImageBytes)));
        return new Content(mod.DisplayTitle, [VpkSourceFile.FromBytes(HudCrosshair.LayoutPath, WithCrosshair([.. panels.Select(p => p.Text)])), .. files], PreviewOf(mod));
    }

    /// <summary>Over the file of the game: when another mod brings its own, the package joins them (<see cref="HudCrosshair.Combine"/>).</summary>
    private byte[] WithCrosshair(params string[] blocks) => HudCrosshair.With(GameLayout(), blocks) ?? throw NotRead();

    private byte[] GameLayout() => _layout ??= Paks.Read(HudCrosshair.LayoutPath) is { } own && HudCrosshair.Read(own) is not null ? own : throw NotRead();

    private static ModLoaderException NotRead() => new(ErrorCode.NotFound, "No pudimos leer un archivo de tu juego que la mira necesita. Verifica sus archivos en Steam y prueba otra vez.");
}
