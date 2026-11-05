using System.Globalization;
using System.Text.RegularExpressions;
using ModLoader.Core;

namespace ModLoader.Sprays;

public sealed record SprayOptions
{
    /// <summary>Square canvas edge (power of two). 256 is the common spray size.</summary>
    public int Size { get; init; } = 256;
    public FitMode Fit { get; init; } = FitMode.Contain;
    public bool Mipmaps { get; init; } = true;

    /// <summary>Animated sprays: frames per second written to the VMT proxy.</summary>
    public int FramesPerSecond { get; init; } = 10;

    /// <summary>Size above which the game does not show the spray (see <see cref="SprayBuilder.GameLimitBytes"/>); exceeding it warns.</summary>
    public long WarnAboveBytes { get; init; } = SprayBuilder.SafeLimitBytes;

    public int MaxFrames { get; init; } = 64;
}

/// <param name="Vmt">Material next to the texture (<c>materials/vgui/logos/custom/</c>).</param>
/// <param name="UiVmt">Material of the game's spray menu (<c>materials/vgui/logos/UI/</c>).</param>
public sealed record SprayResult(string Name, byte[] Vtf, string Vmt, string UiVmt, VtfInfo Info, IReadOnlyList<string> Warnings);

/// <summary>Turns decoded images into a spray VTF + VMT pair. Format choice: DXT1 when fully opaque, DXT5 when anything is transparent.</summary>
public static partial class SprayBuilder
{
    /// <summary>
    /// Largest spray file the game shows: 512 KB. Sprays of up to 524 240 bytes made by other tools work on a real
    /// install, so the limit is taken as 512 × 1024 bytes.
    /// </summary>
    public const long GameLimitBytes = 512 * 1024;

    /// <summary>
    /// Ceiling for sprays made by EITOX: 511 KB (523 264 bytes), one kilobyte under <see cref="GameLimitBytes"/>, so a file
    /// is never rejected for being a few bytes over.
    /// </summary>
    public const long SafeLimitBytes = 511 * 1024;

    /// <summary>Edge of the editing canvas in the UI; placements are given in these units.</summary>
    public const int CanvasSize = 256;

    /// <summary>Largest spray EITOX writes; frames are rendered at this size and reduced only when the file would not fit.</summary>
    public const int MaxSize = 512;

    /// <summary>Animated sprays play at 5 frames per second in the game, whatever the file says.</summary>
    public const int AnimationFps = 5;

    /// <summary>
    /// Builds a spray from square frames laid out on the canvas (any power-of-two size up to <see cref="MaxSize"/>), choosing
    /// the largest size that keeps the file within <see cref="SafeLimitBytes"/>: from the frames' own size down to 128, each
    /// with mipmaps first and then without. If an animation still does not fit, as many evenly spaced frames as fit are kept
    /// at 128 and the frame rate drops in proportion so it lasts the same.
    /// </summary>
    public static SprayResult BuildForGame(string name, IReadOnlyList<RgbaImage> canvasFrames, int framesPerSecond)
    {
        ArgumentNullException.ThrowIfNull(canvasFrames);
        if (canvasFrames.Count == 0)
        {
            throw new ModLoaderException(ErrorCode.InvalidFormat, "No hay imágenes para convertir.");
        }

        var format = ChooseFormat(canvasFrames);
        for (var size = Math.Min(MaxSize, canvasFrames[0].Width); size >= 128; size /= 2)
        {
            foreach (var mips in new[] { true, false })
            {
                if (EstimateBytes(size, mips, canvasFrames.Count, format) <= SafeLimitBytes)
                {
                    return Build(name, canvasFrames, new SprayOptions { Size = size, Mipmaps = mips, FramesPerSecond = framesPerSecond, MaxFrames = canvasFrames.Count });
                }
            }
        }

        var fits = (int)((SafeLimitBytes - VtfFile.HeaderBytes) / VtfFile.ImageSize(128, 128, format));
        var kept = Enumerable.Range(0, fits).Select(i => canvasFrames[(int)((long)i * canvasFrames.Count / fits)]).ToList();
        var fps = Math.Max(1, (int)Math.Round(framesPerSecond * (double)fits / canvasFrames.Count));
        var result = Build(name, kept, new SprayOptions { Size = 128, Mipmaps = false, FramesPerSecond = fps, MaxFrames = kept.Count });
        return result with { Warnings = [$"Se usaron {kept.Count} de {canvasFrames.Count} fotogramas para no pasar de 511 KB.", .. result.Warnings] };
    }

    /// <summary>
    /// Lenticular spray: <paramref name="levels"/> are the images seen up close, at medium distance (optional) and far away,
    /// each half the size of the previous one (512, 256, 128). The game picks the mipmap by distance, so each image appears
    /// at its range. At 512 even DXT5 stays well under <see cref="SafeLimitBytes"/>.
    /// </summary>
    public static SprayResult BuildLenticular(string name, IReadOnlyList<RgbaImage> levels)
    {
        ArgumentNullException.ThrowIfNull(levels);
        var safeName = SanitizeName(name);
        var format = ChooseFormat(levels);
        var vtf = VtfFile.WriteMipLevels(levels, format);
        if (vtf.Length > SafeLimitBytes)
        {
            throw new ModLoaderException(ErrorCode.InvalidFormat, "El spray lenticular no cabe en 511 KB.");
        }

        return new SprayResult(safeName, vtf, BuildVmt(safeName, levels[0].Width, null), BuildUiVmt(safeName, null), VtfFile.ReadInfo(vtf), []);
    }

    /// <summary>Exact size of the VTF that <see cref="VtfFile.Write"/> produces.</summary>
    public static long EstimateBytes(int size, bool mipmaps, int frames, VtfFormat format)
    {
        long bytes = VtfFile.HeaderBytes;
        var mipCount = mipmaps ? 1 + (int)Math.Log2(size) : 1;
        for (var m = 0; m < mipCount; m++)
        {
            bytes += (long)VtfFile.ImageSize(Math.Max(1, size >> m), Math.Max(1, size >> m), format) * frames;
        }

        return bytes;
    }

    public static SprayResult Build(string name, IReadOnlyList<RgbaImage> sourceFrames, SprayOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(sourceFrames);
        options ??= new SprayOptions();
        var safeName = SanitizeName(name);
        if (!ImageOps.IsPowerOfTwo(options.Size) || options.Size is < 16 or > 1024)
        {
            throw new ModLoaderException(ErrorCode.InvalidFormat, "El tamaño del spray debe ser una potencia de dos entre 16 y 1024.");
        }

        if (sourceFrames.Count == 0)
        {
            throw new ModLoaderException(ErrorCode.InvalidFormat, "No hay imágenes para convertir.");
        }

        var warnings = new List<string>();
        var frames = sourceFrames.Take(options.MaxFrames).Select(f => ImageOps.Fit(f, options.Size, options.Size, options.Fit)).ToList();
        if (sourceFrames.Count > options.MaxFrames)
        {
            warnings.Add($"Se usaron solo los primeros {options.MaxFrames} fotogramas.");
        }

        var format = ChooseFormat(frames);
        var vtf = VtfFile.Write(frames, format, options.Mipmaps);
        if (vtf.Length > options.WarnAboveBytes)
        {
            warnings.Add($"El VTF ocupa {vtf.Length / 1024} KB, por encima del límite orientativo de {options.WarnAboveBytes / 1024} KB; el juego podría rechazarlo.");
        }

        int? fps = frames.Count > 1 ? options.FramesPerSecond : null;
        return new SprayResult(safeName, vtf, BuildVmt(safeName, options.Size, fps), BuildUiVmt(safeName, fps), VtfFile.ReadInfo(vtf), warnings);
    }

    /// <summary>
    /// Reads a spray back as lenticular levels when its mipmaps are not plain reductions of the image above them
    /// (a different picture seen from further away). Returns up to three levels (close, medium, far), or null for an ordinary spray.
    /// </summary>
    public static IReadOnlyList<RgbaImage>? ReadLenticularLevels(ReadOnlySpan<byte> vtf)
    {
        var info = VtfFile.ReadInfo(vtf);
        if (info.Frames != 1 || info.MipCount < 2 || info.Width != info.Height)
        {
            return null;
        }

        var levels = new List<RgbaImage> { VtfFile.ReadFrames(vtf, 0)[0] };
        for (var mip = 1; mip < Math.Min(3, info.MipCount); mip++)
        {
            var level = VtfFile.ReadFrames(vtf, mip)[0];
            if (Difference(ImageOps.HalfSize(levels[^1]), level) < 12)
            {
                break;
            }

            levels.Add(level);
        }

        return levels.Count > 1 ? levels : null;
    }

    /// <summary>Mean absolute difference per channel (0–255) between two images of the same size.</summary>
    private static double Difference(RgbaImage a, RgbaImage b)
    {
        long sum = 0;
        for (var i = 0; i < a.Pixels.Length; i++)
        {
            sum += Math.Abs(a.Pixels[i] - b.Pixels[i]);
        }

        return (double)sum / a.Pixels.Length;
    }

    /// <summary>DXT1 for fully opaque images; any pixel with alpha below 255 needs DXT5.</summary>
    public static VtfFormat ChooseFormat(IEnumerable<RgbaImage> frames)
    {
        ArgumentNullException.ThrowIfNull(frames);
        return frames.Any(f => f.HasTransparency()) ? VtfFormat.Dxt5 : VtfFormat.Dxt1;
    }

    /// <summary>
    /// Decal material next to the texture, as the game's own spray import writes it (<c>LightmappedGeneric</c>,
    /// <c>$decalscale</c> = 256 / size so every spray covers the same area on the wall).
    /// </summary>
    public static string BuildVmt(string name, int size, int? framesPerSecond) =>
        Material("LightmappedGeneric", name, framesPerSecond,
            "\t\"$translucent\"\t\"1\"",
            "\t\"$decal\"\t\"1\"",
            $"\t\"$decalscale\"\t\"{(256.0 / size).ToString("0.000", CultureInfo.InvariantCulture)}\"");

    /// <summary>Material that the game's spray menu (Opciones → Multijugador) uses for the preview.</summary>
    public static string BuildUiVmt(string name, int? framesPerSecond) =>
        Material("UnlitGeneric", name, framesPerSecond,
            "\t\"$translucent\"\t\"1\"",
            "\t\"$vertexcolor\"\t\"1\"",
            "\t\"$vertexalpha\"\t\"1\"",
            "\t\"$no_fullbright\"\t\"1\"",
            "\t\"$ignorez\"\t\"1\"");

    private static string Material(string shader, string name, int? framesPerSecond, params string[] parameters)
    {
        var lines = new List<string>
        {
            $"\"{shader}\"",
            "{",
            $"\t\"$basetexture\"\t\"vgui/logos/custom/{name}\"",
        };
        lines.AddRange(parameters);
        if (framesPerSecond is { } fps)
        {
            lines.Add("\t\"Proxies\"");
            lines.Add("\t{");
            lines.Add("\t\t\"AnimatedTexture\"");
            lines.Add("\t\t{");
            lines.Add("\t\t\t\"animatedtexturevar\"\t\"$basetexture\"");
            lines.Add("\t\t\t\"animatedtextureframenumvar\"\t\"$frame\"");
            lines.Add($"\t\t\t\"animatedtextureframerate\"\t\"{Math.Clamp(fps, 1, 60).ToString(CultureInfo.InvariantCulture)}\"");
            lines.Add("\t\t}");
            lines.Add("\t}");
        }

        lines.Add("}");
        return string.Join("\n", lines) + "\n";
    }

    public static string SanitizeName(string? name)
    {
        var cleaned = NameRegex().Replace((name ?? string.Empty).Trim().ToLowerInvariant().Replace(' ', '_'), string.Empty);
        return cleaned.Length == 0 ? "spray" : cleaned.Length > 48 ? cleaned[..48] : cleaned;
    }

    [GeneratedRegex(@"[^a-z0-9_\-]")]
    private static partial Regex NameRegex();
}
