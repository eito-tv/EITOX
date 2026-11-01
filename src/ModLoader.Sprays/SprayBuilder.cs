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

    /// <summary>
    /// Soft size limit. The real game limit is not verified (open item D3), so exceeding it only produces a warning.
    /// </summary>
    public long WarnAboveBytes { get; init; } = 512 * 1024;

    public int MaxFrames { get; init; } = 64;
}

public sealed record SprayResult(string Name, byte[] Vtf, string Vmt, VtfInfo Info, IReadOnlyList<string> Warnings);

/// <summary>Turns decoded images into a spray VTF + VMT pair. Format choice: DXT1 when opaque or 1-bit alpha, DXT5 otherwise.</summary>
public static partial class SprayBuilder
{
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

        var vmt = BuildVmt(safeName, frames.Count > 1 ? options.FramesPerSecond : null);
        return new SprayResult(safeName, vtf, vmt, VtfFile.ReadInfo(vtf), warnings);
    }

    /// <summary>DXT1 handles opaque images and hard (on/off) transparency; soft alpha needs DXT5.</summary>
    public static VtfFormat ChooseFormat(IEnumerable<RgbaImage> frames)
    {
        ArgumentNullException.ThrowIfNull(frames);
        foreach (var f in frames)
        {
            for (var i = 3; i < f.Pixels.Length; i += 4)
            {
                if (f.Pixels[i] is > 8 and < 247)
                {
                    return VtfFormat.Dxt5;
                }
            }
        }

        return VtfFormat.Dxt1;
    }

    public static string BuildVmt(string name, int? framesPerSecond)
    {
        var lines = new List<string>
        {
            "\"UnlitGeneric\"",
            "{",
            $"\t\"$basetexture\"\t\"vgui/logos/{name}\"",
            "\t\"$translucent\"\t\"1\"",
            "\t\"$ignorez\"\t\"1\"",
            "\t\"$vertexcolor\"\t\"1\"",
            "\t\"$vertexalpha\"\t\"1\"",
        };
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
