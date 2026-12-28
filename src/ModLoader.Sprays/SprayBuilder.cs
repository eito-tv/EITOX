using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using ModLoader.Core;

namespace ModLoader.Sprays;

public sealed record SprayOptions
{
    /// <summary>Square canvas edge: a multiple of 4 up to 1024 (mipmaps only on powers of two).</summary>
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
/// <summary>Size chosen for a spray: side in pixels, whether it has mipmaps, how many frames fit and the exact file size.</summary>
public sealed record SprayPlan(int Size, bool Mipmaps, int Frames, long Bytes);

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
    /// Ceiling for sprays made by EITOX: 510 KiB (522 240 bytes), two kibibytes under <see cref="GameLimitBytes"/>, so a file
    /// is never rejected for being a few bytes over. Every file is measured after it is written, not only estimated.
    /// </summary>
    public const long SafeLimitBytes = 510 * 1024;

    /// <summary>Edge of the editing canvas in the UI; placements are given in these units.</summary>
    public const int CanvasSize = 256;

    /// <summary>
    /// Largest spray side EITOX writes. Sprays that work in the game go up to 1020 × 1024 (no mipmaps): the side is not
    /// limited to powers of two, only to multiples of 4 (the 4×4 blocks of DXT).
    /// </summary>
    public const int MaxSize = 1024;

    /// <summary>Lenticular sprays keep the game's mipmap chain, so their close image is a power of two: 512.</summary>
    public const int LenticularSize = 512;

    /// <summary>Smallest side a spray is drawn at before the file size decides, even when its source has fewer pixels.</summary>
    public const int MinDetailSize = 512;

    /// <summary>Animated sprays play at 5 frames per second in the game, whatever the file says.</summary>
    public const int AnimationFps = 5;

    /// <summary>Smallest spray side EITOX goes down to before it starts dropping frames of an animation.</summary>
    public const int MinSize = 64;

    /// <summary>
    /// Best size for <paramref name="frames"/> frames: the largest side (a multiple of 4, from <paramref name="maxSize"/>
    /// down to <see cref="MinSize"/>) whose file stays within <see cref="SafeLimitBytes"/>. A side that is a power of two keeps
    /// its mipmaps when they still fit (smoother from far away); any other side goes without them, as the sprays of other
    /// tools do. Resolution comes first: a smaller side is never picked to make room for mipmaps. A long animation keeps all
    /// its frames at a lower resolution; only when not even <see cref="MinSize"/> fits, <see cref="SprayPlan.Frames"/> is less
    /// than <paramref name="frames"/>. The size is exact: DXT stores a fixed number of bytes per 4×4 block.
    /// </summary>
    public static SprayPlan PlanForGame(int frames, VtfFormat format, int maxSize = MaxSize)
    {
        frames = Math.Max(1, frames);
        for (var size = Math.Clamp(maxSize, MinSize, MaxSize) / 4 * 4; size >= MinSize; size -= 4)
        {
            if (ImageOps.IsPowerOfTwo(size))
            {
                var withMips = EstimateBytes(size, true, frames, format);
                if (withMips <= SafeLimitBytes)
                {
                    return new SprayPlan(size, true, frames, withMips);
                }
            }

            var bytes = EstimateBytes(size, false, frames, format);
            if (bytes <= SafeLimitBytes)
            {
                return new SprayPlan(size, false, frames, bytes);
            }
        }

        var fits = (int)((SafeLimitBytes - VtfFile.HeaderBytes) / VtfFile.ImageSize(MinSize, MinSize, format));
        return new SprayPlan(MinSize, false, fits, EstimateBytes(MinSize, false, fits, format));
    }

    /// <summary>
    /// Builds a spray from square frames laid out on the canvas (any side up to <see cref="MaxSize"/>) at the size
    /// <see cref="PlanForGame"/> picks for them, then measures the file actually written: should it ever be over
    /// <see cref="SafeLimitBytes"/>, it is built again 4 px smaller. If not even <see cref="MinSize"/> fits, evenly spaced
    /// frames are kept and the frame rate drops in proportion so the animation lasts the same.
    /// </summary>
    public static SprayResult BuildForGame(string name, IReadOnlyList<RgbaImage> canvasFrames, int framesPerSecond)
    {
        ArgumentNullException.ThrowIfNull(canvasFrames);
        if (canvasFrames.Count == 0)
        {
            throw new ModLoaderException(ErrorCode.InvalidFormat, "No hay imágenes para convertir.");
        }

        var format = ChooseFormat(canvasFrames);
        var maxSize = canvasFrames[0].Width;
        while (true)
        {
            var plan = PlanForGame(canvasFrames.Count, format, maxSize);
            IReadOnlyList<RgbaImage> frames = canvasFrames;
            var fps = framesPerSecond;
            var warnings = new List<string>();
            if (plan.Frames < canvasFrames.Count)
            {
                frames = [.. Enumerable.Range(0, plan.Frames).Select(i => canvasFrames[(int)((long)i * canvasFrames.Count / plan.Frames)])];
                fps = Math.Max(1, (int)Math.Round(framesPerSecond * (double)plan.Frames / canvasFrames.Count));
                warnings.Add($"Se usaron {frames.Count} de {canvasFrames.Count} fotogramas para no pasar de 510 KB.");
            }

            var result = Build(name, frames, new SprayOptions { Size = plan.Size, Mipmaps = plan.Mipmaps, FramesPerSecond = fps, MaxFrames = frames.Count });
            if (result.Vtf.Length <= SafeLimitBytes || plan.Size <= MinSize)
            {
                return result with { Warnings = [.. warnings, .. result.Warnings] };
            }

            maxSize = plan.Size - 4;
        }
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
            throw new ModLoaderException(ErrorCode.InvalidFormat, "El spray lenticular no cabe en 510 KB.");
        }

        return new SprayResult(safeName, vtf, BuildVmt(safeName, null), BuildUiVmt(safeName, null), VtfFile.ReadInfo(vtf), []);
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
        if (options.Size % 4 != 0 || options.Size is < 16 or > MaxSize)
        {
            throw new ModLoaderException(ErrorCode.InvalidFormat, "El tamaño del spray debe ser un múltiplo de 4 entre 16 y 1024.");
        }

        if (options.Mipmaps && !ImageOps.IsPowerOfTwo(options.Size))
        {
            throw new ModLoaderException(ErrorCode.InvalidFormat, "Solo un spray de lado potencia de dos puede llevar mipmaps.");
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
        return new SprayResult(safeName, vtf, BuildVmt(safeName, fps), BuildUiVmt(safeName, fps), VtfFile.ReadInfo(vtf), warnings);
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

    /// <summary>
    /// Mean absolute difference per channel (0–255) between two images of the same size, as they show: colours weighted by
    /// their alpha, so the colour under fully transparent pixels (filled in before compressing, and different per mipmap)
    /// does not count.
    /// </summary>
    private static double Difference(RgbaImage a, RgbaImage b)
    {
        long sum = 0;
        var pa = a.Pixels;
        var pb = b.Pixels;
        for (var i = 0; i < pa.Length; i += 4)
        {
            for (var c = 0; c < 3; c++)
            {
                sum += Math.Abs((pa[i + c] * pa[i + 3] / 255) - (pb[i + c] * pb[i + 3] / 255));
            }

            sum += Math.Abs(pa[i + 3] - pb[i + 3]);
        }

        return (double)sum / pa.Length;
    }

    /// <summary>DXT1 for fully opaque images; any pixel with alpha below 255 needs DXT5.</summary>
    public static VtfFormat ChooseFormat(IEnumerable<RgbaImage> frames)
    {
        ArgumentNullException.ThrowIfNull(frames);
        return frames.Any(f => f.HasTransparency()) ? VtfFormat.Dxt5 : VtfFormat.Dxt1;
    }

    /// <summary>
    /// Decal material next to the texture, as the game's own «Importar spray» writes it (and writes it again when the spray
    /// is picked in its menu): <c>LightmappedGeneric</c>, translucent decal, <c>$decalscale</c> 0.25. Animated sprays add the
    /// <c>AnimatedTexture</c> proxy.
    /// </summary>
    public static string BuildVmt(string name, int? framesPerSecond) =>
        Material("LightmappedGeneric", name, framesPerSecond,
            "\t\"$translucent\"\t\"1\"",
            "\t\"$decal\"\t\"1\"",
            "\t\"$decalscale\"\t\"0.250\"");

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
        // Decomposed, «á» is «a» plus a mark the filter drops. Through runes: half an emoji is not valid text to normalize.
        var plain = string.Concat((name ?? string.Empty).EnumerateRunes()).Normalize(NormalizationForm.FormD);
        var cleaned = NameRegex().Replace(plain.Trim().ToLowerInvariant().Replace(' ', '_'), string.Empty);
        return cleaned.Length == 0 ? "spray" : PathGuard.ToSafeFileName(cleaned.Length > 48 ? cleaned[..48] : cleaned);
    }

    [GeneratedRegex(@"[^a-z0-9_\-]")]
    private static partial Regex NameRegex();
}
