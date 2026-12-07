using System.Text.RegularExpressions;
using ModLoader.Core;

namespace ModLoader.Config;

/// <summary>
/// A Source .cfg file with blocks managed by EITOX (today only the spray block of autoexec.cfg):
///   // >>> ModLoader:section (gestionado por EITOX)
///   ...lines...
///   // <<< ModLoader:section
/// User lines outside blocks are never touched; block order is stable.
/// </summary>
public sealed partial class CfgDocument
{
    // The "ModLoader:" prefix stays on purpose: AutoexecDocument treats every block without "EITOX:" as protected, so the
    // autoexec builder never edits the spray block. Renaming it would hand that block to the modules.
    private const string BeginPrefix = "// >>> ModLoader:";
    private const string EndPrefix = "// <<< ModLoader:";
    private readonly List<string> _lines;
    private readonly string _newLine;

    private CfgDocument(List<string> lines, string newLine)
    {
        _lines = lines;
        _newLine = newLine;
    }

    public static CfgDocument Parse(string? text)
    {
        text ??= string.Empty;
        var newLine = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var lines = text.Length == 0 ? [] : text.Split('\n').Select(l => l.TrimEnd('\r')).ToList();
        if (lines.Count > 0 && lines[^1].Length == 0)
        {
            lines.RemoveAt(lines.Count - 1);
        }

        return new CfgDocument(lines, newLine);
    }

    public static CfgDocument Load(string path) => Parse(File.Exists(path) ? File.ReadAllText(path) : null);

    public IReadOnlyList<string> Sections =>
        [.. _lines.Where(l => l.StartsWith(BeginPrefix, StringComparison.Ordinal)).Select(SectionOf)];

    public IReadOnlyList<string>? GetBlock(string section)
    {
        var range = Find(section);
        return range is null ? null : _lines.GetRange(range.Value.Begin + 1, range.Value.End - range.Value.Begin - 1);
    }

    public void SetBlock(string section, IEnumerable<string> lines)
    {
        ValidateSection(section);
        var body = lines.ToList();
        foreach (var line in body)
        {
            if (line.Contains('\n', StringComparison.Ordinal) || line.Contains(BeginPrefix, StringComparison.Ordinal) || line.Contains(EndPrefix, StringComparison.Ordinal))
            {
                throw new ModLoaderException(ErrorCode.InvalidFormat, "Una línea gestionada contiene saltos de línea o marcadores de bloque de EITOX.");
            }
        }

        var block = new List<string> { $"{BeginPrefix}{section} (gestionado por EITOX)" };
        block.AddRange(body);
        block.Add($"{EndPrefix}{section}");

        var range = Find(section);
        if (range is { } r)
        {
            _lines.RemoveRange(r.Begin, r.End - r.Begin + 1);
            _lines.InsertRange(r.Begin, block);
        }
        else
        {
            if (_lines.Count > 0 && _lines[^1].Trim().Length > 0)
            {
                _lines.Add(string.Empty);
            }

            _lines.AddRange(block);
        }
    }

    public bool RemoveBlock(string section)
    {
        var range = Find(section);
        if (range is not { } r)
        {
            return false;
        }

        _lines.RemoveRange(r.Begin, r.End - r.Begin + 1);
        if (r.Begin > 0 && r.Begin <= _lines.Count && _lines[r.Begin - 1].Length == 0 && (r.Begin == _lines.Count || _lines[r.Begin].Length == 0))
        {
            _lines.RemoveAt(r.Begin - 1);
        }

        return true;
    }

    /// <summary>Lines outside every managed block (the user's own content).</summary>
    public IReadOnlyList<string> UserLines
    {
        get
        {
            var result = new List<string>();
            var inside = false;
            foreach (var l in _lines)
            {
                if (l.StartsWith(BeginPrefix, StringComparison.Ordinal))
                {
                    inside = true;
                }
                else if (l.StartsWith(EndPrefix, StringComparison.Ordinal))
                {
                    inside = false;
                }
                else if (!inside)
                {
                    result.Add(l);
                }
            }

            return result;
        }
    }

    public string Serialize() => _lines.Count == 0 ? string.Empty : string.Join(_newLine, _lines) + _newLine;

    /// <summary>All "bind KEY ..." commands in the file, keyed by lower-case key name.</summary>
    public IReadOnlyDictionary<string, string> Binds()
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in _lines)
        {
            var m = BindRegex().Match(line);
            if (m.Success)
            {
                result[m.Groups["key"].Value.ToLowerInvariant()] = m.Groups["cmd"].Value;
            }
        }

        return result;
    }

    private (int Begin, int End)? Find(string section)
    {
        var begin = _lines.FindIndex(l => l.StartsWith(BeginPrefix, StringComparison.Ordinal) && SectionOf(l) == section);
        if (begin < 0)
        {
            return null;
        }

        var end = _lines.FindIndex(begin + 1, l => l == EndPrefix + section);
        if (end < 0)
        {
            throw new ModLoaderException(ErrorCode.InvalidFormat, $"El bloque gestionado '{section}' no tiene cierre; revisa el archivo manualmente.");
        }

        return (begin, end);
    }

    private static string SectionOf(string beginLine)
    {
        var rest = beginLine[BeginPrefix.Length..];
        var space = rest.IndexOf(' ', StringComparison.Ordinal);
        return space < 0 ? rest : rest[..space];
    }

    private static void ValidateSection(string section)
    {
        if (!SectionRegex().IsMatch(section))
        {
            throw new ModLoaderException(ErrorCode.InvalidFormat, $"Nombre de sección no válido: '{section}'.");
        }
    }

    [GeneratedRegex(@"^[a-z0-9_]{1,40}$")]
    private static partial Regex SectionRegex();

    [GeneratedRegex(@"^\s*bind\s+""?(?<key>[^""\s]+)""?\s+""?(?<cmd>[^""]*)""?", RegexOptions.IgnoreCase)]
    private static partial Regex BindRegex();
}
