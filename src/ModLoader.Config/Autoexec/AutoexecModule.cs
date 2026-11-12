using System.Globalization;

namespace ModLoader.Config.Autoexec;

public enum SettingKind
{
    Toggle,
    Whole,
    Fractional,
}

/// <summary>
/// A console variable a module manages. Ranges and game defaults come from the cvar registrations inside
/// Left 4 Dead 2's own binaries (client.dll / engine.dll / materialsystem.dll); <see cref="Archived"/> marks variables the
/// game also saves in config.cfg, so removing them from the autoexec does not bring the default back.
/// </summary>
public sealed record CvarDef(string Name, SettingKind Kind, double Min, double Max, string GameDefault, int Decimals = 0, bool Archived = false)
{
    public string Format(double value) => Kind switch
    {
        SettingKind.Toggle => value >= 0.5 ? "1" : "0",
        SettingKind.Whole => CfgSyntax.FormatNumber(Math.Clamp(value, Min, Max), 0),
        _ => CfgSyntax.FormatNumber(Math.Clamp(value, Min, Max), Decimals),
    };

    /// <summary>Reads a value written in a cfg. Out-of-range numbers are clamped (that is what the engine does) and reported.</summary>
    public bool TryRead(string raw, out double value, out string? problem)
    {
        problem = null;
        if (!CfgSyntax.TryParseNumber(raw, out value))
        {
            problem = $"«{Name} {raw}» no es un número válido; el juego lo ignora.";
            return false;
        }

        if (value < Min || value > Max)
        {
            problem = $"«{Name} {raw}» está fuera del rango que EITOX admite ({CfgSyntax.FormatNumber(Min, Decimals)}–{CfgSyntax.FormatNumber(Max, Decimals)}).";
            value = Math.Clamp(value, Min, Max);
        }

        return true;
    }

    public double DefaultNumber => double.Parse(GameDefault, CultureInfo.InvariantCulture);
}

/// <summary>What a module found in the file: its settings (only those the file defines) and problems with them.</summary>
public sealed record ModuleReading(IReadOnlyDictionary<string, string> Values, IReadOnlyList<string> Issues)
{
    public static ModuleReading Empty { get; } = new(new Dictionary<string, string>(), []);
}

/// <summary>
/// One area of the autoexec that EITOX understands. A module declares which commands it owns, reads its settings
/// from the document, validates a desired configuration and applies it with minimal edits. New modules only need
/// to subclass this and be listed in <see cref="AutoexecCatalog"/>.
/// </summary>
public abstract class AutoexecModule
{
    private HashSet<string>? _names;

    public abstract string Id { get; }
    public abstract string Name { get; }
    public abstract string Summary { get; }

    /// <summary>Segoe Fluent glyph for the UI (empty: the UI draws its own icon).</summary>
    public abstract string Glyph { get; }

    public virtual IReadOnlyList<CvarDef> Cvars => [];

    /// <summary>Some variables are also kept by the game in config.cfg.</summary>
    public bool KeepsValuesInConfig => Cvars.Any(c => c.Archived);

    protected IReadOnlySet<string> CvarNames => _names ??= Cvars.Select(c => c.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);

    public CvarDef? FindCvar(string name) => Cvars.FirstOrDefault(c => c.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    /// <summary>Whether this command belongs to the module. Lines inside the module's own block always do.</summary>
    public virtual bool Owns(CfgCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        return command.Line.Block == AutoexecDocument.EitoxPrefix + Id || CvarNames.Contains(command.Name);
    }

    public virtual ModuleReading Read(AutoexecDocument doc)
    {
        ArgumentNullException.ThrowIfNull(doc);
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var issues = new List<string>();
        foreach (var cvar in Cvars)
        {
            var raw = doc.GetEffective(cvar.Name);
            if (raw is null)
            {
                continue;
            }

            if (cvar.TryRead(raw, out var v, out var problem))
            {
                values[cvar.Name] = cvar.Format(v);
            }

            if (problem is not null)
            {
                issues.Add(problem);
            }
        }

        return new ModuleReading(values, issues);
    }

    /// <summary>Problems that block applying (empty when the configuration can be written).</summary>
    public virtual IReadOnlyList<string> Validate(IReadOnlyDictionary<string, string> desired)
    {
        ArgumentNullException.ThrowIfNull(desired);
        var problems = new List<string>();
        foreach (var (name, value) in desired)
        {
            if (FindCvar(name) is not { } cvar)
            {
                problems.Add($"«{name}» no pertenece a {Name}.");
            }
            else if (!CfgSyntax.TryParseNumber(value, out var v) || v < cvar.Min || v > cvar.Max)
            {
                problems.Add($"«{name}»: {value} no es válido ({CfgSyntax.FormatNumber(cvar.Min, cvar.Decimals)}–{CfgSyntax.FormatNumber(cvar.Max, cvar.Decimals)}).");
            }
        }

        return problems;
    }

    /// <summary>Writes only what changes: values equal to what the file already gives are left as they are.</summary>
    public virtual void Apply(AutoexecDocument doc, IReadOnlyDictionary<string, string> desired)
    {
        ArgumentNullException.ThrowIfNull(doc);
        ArgumentNullException.ThrowIfNull(desired);
        var current = Read(doc).Values;
        foreach (var cvar in Cvars)
        {
            if (desired.TryGetValue(cvar.Name, out var value) && (!current.TryGetValue(cvar.Name, out var now) || now != value))
            {
                doc.SetCvar(Id, cvar.Name, value);
            }
        }
    }

    /// <summary>Extra work when the module is switched off (after its lines are commented out).</summary>
    public virtual void OnDisabled(AutoexecDocument doc, AutoexecDocument before)
    {
    }

    /// <summary>Extra work when the module is switched back on (before its lines are restored).</summary>
    public virtual void OnEnabled(AutoexecDocument doc)
    {
    }

    protected static CvarDef Color(string name, string def) => new(name, SettingKind.Fractional, 0, 1, def, 3);
}
