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
    public long WarnAboveBytes { get; init; } = SprayBuilder.GameLimitBytes;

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

    /// <summary>Edge of the editing canvas; <see cref="BuildForGame"/> expects frames of this size.</summary>
    public const int CanvasSize = 256;

    /// <summary>
    /// Builds a spray from frames already laid out on the 256×256 canvas, choosing the size by itself so the file stays
    /// within <see cref="GameLimitBytes"/>: 256 with mipmaps, 256, 128 with mipmaps, 128; if an animation is still too long,
    /// as many evenly spaced frames as fit are kept at 128 and the frame rate drops in proportion so it lasts the same.
    /// </summary>
    public static SprayResult BuildForGame(string name, IReadOnlyList<RgbaImage> canvasFrames, int framesPerSecond)
    {
        ArgumentNullException.ThrowIfNull(canvasFrames);
        if (canvasFrames.Count == 0)
        {
            throw new ModLoaderException(ErrorCode.InvalidFormat, "No hay imágenes para convertir.");
        }

        var format = ChooseFormat(canvasFrames);
        foreach (var (size, mips) in new[] { (256, true), (256, false), (128, true), (128, false) })
        {
            if (EstimateBytes(size, mips, canvasFrames.Count, format) <= GameLimitBytes)
            {
                return Build(name, canvasFrames, new SprayOptions { Size = size, Mipmaps = mips, FramesPerSecond = framesPerSecond, MaxFrames = canvasFrames.Count });
            }
        }

        var fits = (int)((GameLimitBytes - VtfFile.HeaderBytes) / VtfFile.ImageSize(128, 128, format));
        var kept = Enumerable.Range(0, fits).Select(i => canvasFrames[(int)((long)i * canvasFrames.Count / fits)]).ToList();
        var fps = Math.Max(1, (int)Math.Round(framesPerSecond * (double)fits / canvasFrames.Count));
        var result = Build(name, kept, new SprayOptions { Size = 128, Mipmaps = false, FramesPerSecond = fps, MaxFrames = kept.Count });
        return result with { Warnings = [$"Se usaron {kept.Count} de {canvasFrames.Count} fotogramas para no pasar de 512 KB.", .. result.Warnings] };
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
