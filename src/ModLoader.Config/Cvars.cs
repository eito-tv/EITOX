using System.Globalization;
using System.Text.RegularExpressions;
using ModLoader.Core;

namespace ModLoader.Config;

public enum CvarKind
{
    Toggle,
    WholeNumber,
    Fractional,
}

/// <summary>
/// A console variable a tool may set. <see cref="Verified"/> is false until the variable has been checked
/// in the game console without sv_cheats (open item D5 in docs/hallazgos.md); the UI shows that state.
/// </summary>
public sealed record CvarSpec(string Name, CvarKind Kind, double Min, double Max, double Default, string Label, bool Verified = false)
{
    public string Format(double value)
    {
        if (double.IsNaN(value) || value < Min || value > Max)
        {
            throw new ModLoaderException(ErrorCode.InvalidFormat, $"{Name}: {value} fuera del rango {Min}–{Max}.");
        }

        return Kind switch
        {
            CvarKind.Toggle => value >= 0.5 ? "1" : "0",
            CvarKind.WholeNumber => Math.Round(value).ToString(CultureInfo.InvariantCulture),
            _ => Math.Round(value, 3).ToString("0.###", CultureInfo.InvariantCulture),
        };
    }
}

/// <summary>Curated tool definitions. Only client-side, options-menu-equivalent settings; nothing that grants an advantage.</summary>
public static class ToolCvars
{
    public static readonly IReadOnlyList<CvarSpec> Crosshair =
    [
        new("crosshair", CvarKind.Toggle, 0, 1, 1, "Mostrar mira"),
        new("cl_crosshair_red", CvarKind.WholeNumber, 0, 255, 50, "Rojo"),
        new("cl_crosshair_green", CvarKind.WholeNumber, 0, 255, 250, "Verde"),
        new("cl_crosshair_blue", CvarKind.WholeNumber, 0, 255, 50, "Azul"),
        new("cl_crosshair_alpha", CvarKind.WholeNumber, 0, 255, 200, "Opacidad"),
        new("cl_crosshair_thickness", CvarKind.Fractional, 0.5, 4, 1, "Grosor"),
        new("cl_crosshair_dynamic", CvarKind.Toggle, 0, 1, 1, "Mira dinámica"),
    ];

    public static readonly IReadOnlyList<CvarSpec> Visual =
    [
        new("fps_max", CvarKind.WholeNumber, 0, 1000, 300, "Límite de FPS (0 = sin límite)"),
        new("cl_showfps", CvarKind.WholeNumber, 0, 2, 0, "Mostrar FPS"),
        new("net_graph", CvarKind.WholeNumber, 0, 4, 0, "Gráfico de red"),
        new("mat_monitorgamma", CvarKind.Fractional, 1.6, 2.6, 2.2, "Gamma (rango del menú de opciones)"),
    ];

    public static IEnumerable<string> BuildLines(IReadOnlyList<CvarSpec> specs, IReadOnlyDictionary<string, double> values)
    {
        ArgumentNullException.ThrowIfNull(specs);
        ArgumentNullException.ThrowIfNull(values);
        foreach (var (name, _) in values)
        {
            if (!specs.Any(s => s.Name == name))
            {
                throw new ModLoaderException(ErrorCode.InvalidFormat, $"Variable no permitida en esta herramienta: '{name}'.");
            }
        }

        foreach (var spec in specs)
        {
            if (values.TryGetValue(spec.Name, out var v))
            {
                yield return $"{spec.Name} \"{spec.Format(v)}\"";
            }
        }
    }
}

/// <summary>Third-person shoulder camera toggle bound to a key (thirdpersonshoulder is a stock client command).</summary>
public static partial class CameraBinds
{
    public const string Command = "thirdpersonshoulder";

    public static IEnumerable<string> BuildLines(string key)
    {
        if (!IsValidKey(key))
        {
            throw new ModLoaderException(ErrorCode.InvalidFormat, $"Tecla no válida: '{key}'.");
        }

        yield return $"bind \"{key.ToUpperInvariant()}\" \"{Command}\"";
    }

    public static bool IsValidKey(string key) => !string.IsNullOrEmpty(key) && KeyRegex().IsMatch(key);

    [GeneratedRegex(@"^(?:[A-Za-z0-9]|F(?:[1-9]|1[0-2])|KP_[A-Z0-9]+|MOUSE[3-5]|MWHEEL(?:UP|DOWN)|INS|DEL|HOME|END|PGUP|PGDN|TAB|ALT|CTRL|SHIFT|SPACE)$", RegexOptions.IgnoreCase)]
    private static partial Regex KeyRegex();
}
