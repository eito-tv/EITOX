using System.Text;
using System.Text.RegularExpressions;
using ModLoader.Core;

namespace ModLoader.Install;

public enum SearchPathOwner
{
    Valve,
    ModLoader,
    Foreign,
}

public sealed record SearchPathLine(int LineIndex, string Key, string Value, SearchPathOwner Owner, string Raw);

/// <summary>
/// Line-preserving editor for the SearchPaths block of gameinfo.txt. It never re-serialises the file:
/// only lines that carry ModLoader's marker comment are added or removed, everything else (line endings included) is kept byte-for-byte.
/// </summary>
public sealed partial class GameInfoEditor
{
    public const string Marker = "// ModLoader";

    /// <summary>Stock search paths observed on a clean Steam install (see docs/hallazgos.md H8).</summary>
    public static readonly IReadOnlySet<string> ValveSearchPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "update", "left4dead2_dlc3", "left4dead2_dlc2", "left4dead2_dlc1", "|gameinfo_path|.", "hl2",
    };

    private readonly List<string> _lines;
    private readonly List<string> _endings; // each line's own terminator, so mixed CRLF/LF files round-trip
    private readonly string _newLine; // only for lines ModLoader adds

    private GameInfoEditor(List<string> lines, List<string> endings, string newLine)
    {
        _lines = lines;
        _endings = endings;
        _newLine = newLine;
    }

    public static GameInfoEditor Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var newLine = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var raw = text.Split('\n');
        var lines = raw.Select(l => l.TrimEnd('\r')).ToList();
        var endings = raw.Select((l, i) => l[lines[i].Length..] + (i < raw.Length - 1 ? "\n" : "")).ToList();
        var editor = new GameInfoEditor(lines, endings, newLine);
        _ = editor.FindBlock() ?? throw new ModLoaderException(ErrorCode.InvalidFormat, "gameinfo.txt no contiene un bloque SearchPaths.");
        return editor;
    }

    public static GameInfoEditor Load(string path) => Parse(File.ReadAllText(path, Encoding.UTF8));

    public IReadOnlyList<SearchPathLine> Entries
    {
        get
        {
            var (open, close) = FindBlock()!.Value;
            var result = new List<SearchPathLine>();
            for (var i = open + 1; i < close; i++)
            {
                var m = EntryRegex().Match(_lines[i]);
                if (!m.Success)
                {
                    continue;
                }

                var value = m.Groups["value"].Value.Trim('"');
                var owner = _lines[i].Contains(Marker, StringComparison.Ordinal) ? SearchPathOwner.ModLoader
                    : ValveSearchPaths.Contains(value) ? SearchPathOwner.Valve
                    : SearchPathOwner.Foreign;
                result.Add(new SearchPathLine(i, m.Groups["key"].Value, value, owner, _lines[i]));
            }

            return result;
        }
    }

    public bool HasModLoaderPath(string value) =>
        Entries.Any(e => e.Owner == SearchPathOwner.ModLoader && e.Value.Equals(value, StringComparison.OrdinalIgnoreCase));

    /// <summary>Adds "Game &lt;value&gt; // ModLoader" as the first (highest priority) entry. Idempotent.</summary>
    public void AddModLoaderPath(string value)
    {
        if (!SafeValueRegex().IsMatch(value))
        {
            throw new ModLoaderException(ErrorCode.InvalidPath, $"Ruta de búsqueda no válida: '{value}'.");
        }

        if (HasModLoaderPath(value))
        {
            return;
        }

        var (open, _) = FindBlock()!.Value;
        var entries = Entries;
        var indent = entries.Count > 0 ? entries[0].Raw[..(entries[0].Raw.Length - entries[0].Raw.TrimStart().Length)] : "\t\t\t";
        _lines.Insert(open + 1, $"{indent}Game\t\t\t\t{value}\t{Marker}");
        _endings.Insert(open + 1, _newLine);
    }

    /// <summary>Removes only ModLoader-marked lines. Returns how many were removed.</summary>
    public int RemoveModLoaderPaths()
    {
        var owned = Entries.Where(e => e.Owner == SearchPathOwner.ModLoader).Select(e => e.LineIndex).OrderDescending().ToList();
        foreach (var i in owned)
        {
            _lines.RemoveAt(i);
            _endings.RemoveAt(i);
        }

        return owned.Count;
    }

    /// <summary>Explicit, user-confirmed removal of a foreign line (e.g. leftovers of other tools).</summary>
    public bool RemoveForeignPath(string value)
    {
        var line = Entries.FirstOrDefault(e => e.Owner == SearchPathOwner.Foreign && e.Value.Equals(value, StringComparison.OrdinalIgnoreCase));
        if (line is null)
        {
            return false;
        }

        _lines.RemoveAt(line.LineIndex);
        _endings.RemoveAt(line.LineIndex);
        return true;
    }

    public string Serialize() => string.Concat(_lines.Zip(_endings, (line, end) => line + end));

    private (int Open, int Close)? FindBlock()
    {
        for (var i = 0; i < _lines.Count; i++)
        {
            if (!_lines[i].Trim().Trim('"').Equals("SearchPaths", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var open = i + 1;
            while (open < _lines.Count && _lines[open].Trim().Length == 0)
            {
                open++;
            }

            if (open >= _lines.Count || _lines[open].Trim() != "{")
            {
                return null;
            }

            var depth = 0;
            for (var j = open; j < _lines.Count; j++)
            {
                var code = StripComment(_lines[j]);
                depth += code.Count(c => c == '{') - code.Count(c => c == '}');
                if (depth == 0)
                {
                    return (open, j);
                }
            }

            return null;
        }

        return null;
    }

    private static string StripComment(string line)
    {
        var idx = line.IndexOf("//", StringComparison.Ordinal);
        return idx < 0 ? line : line[..idx];
    }

    [GeneratedRegex(@"^\s*""?(?<key>[A-Za-z_+]+)""?\s+(?<value>""[^""]*""|[^\s/]+)")]
    private static partial Regex EntryRegex();

    [GeneratedRegex(@"^[A-Za-z0-9_\-]+$")]
    private static partial Regex SafeValueRegex();
}
