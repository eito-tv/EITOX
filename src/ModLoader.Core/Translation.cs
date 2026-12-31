using System.Globalization;
using System.Text;
using System.Text.Json;

namespace ModLoader.Core;

/// <summary>A list of Spanish texts and what they say in another language. See <see cref="Lang"/>.</summary>
public sealed class Translation
{
    private static readonly Lazy<Translation> Embedded = new(ReadEmbedded);

    /// <summary>A sentence inside a sentence inside a sentence: an error, why, and what Windows said.</summary>
    private const int Deepest = 4;

    private static readonly string[] Separators = ["; ", ", ", " y "];

    private readonly IReadOnlyDictionary<string, string> _texts;
    private readonly List<Pattern> _patterns;

    public Translation(IReadOnlyDictionary<string, string> texts)
    {
        ArgumentNullException.ThrowIfNull(texts);
        _texts = texts;
        // The one that says the most goes first: «No se pudo leer {0}: {1}» before «{0}: {1}».
        _patterns = [.. texts.Where(t => t.Key.Contains('{', StringComparison.Ordinal)).Select(t => Pattern.Of(t.Key, t.Value))
            .OfType<Pattern>().OrderByDescending(p => p.Weight).ThenByDescending(p => p.Length).ThenBy(p => p.Spanish, StringComparer.Ordinal)];
    }

    public static Translation English => Embedded.Value;

    public IReadOnlyDictionary<string, string> Texts => _texts;

    public string Of(string text) => _texts.TryGetValue(text, out var found) ? found : text;

    public string Of(FormattableString text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return _texts.TryGetValue(text.Format, out var found) && Fill(found, text.GetArguments()) is { } filled ? filled : text.ToString(CultureInfo.CurrentCulture);
    }

    /// <summary>
    /// A sentence that already carries its data. It is compared with the ones of the list: what falls in each hole is taken
    /// from the Spanish sentence and put in the same hole of the other one. If none fits, it comes out as it was.
    /// </summary>
    public string OfFinished(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        // The name of a mod inside a list, or a command: nobody translates it, but its quotes are the ones of the sentence.
        return Find(text, 0)?.Replace('«', '“').Replace('»', '”') ?? text;
    }

    private string? Find(string text, int depth)
    {
        if (_texts.TryGetValue(text, out var exact))
        {
            return exact;
        }

        if (depth >= Deepest || text.Length < 2)
        {
            return null;
        }

        // First the sentence that explains it without swallowing another one in a hole; then, one by one the ones it is made of.
        if (Match(text, isStrict: true, depth) is { } whole)
        {
            return whole;
        }

        var (pieces, isComplete) = Pieces(text, depth + 1);
        return isComplete ? pieces : Match(text, isStrict: false, depth) ?? pieces ?? Named(text, depth);
    }

    /// <summary>«mira «Punto rojo»»: what it is, and the name somebody gave it.</summary>
    private string? Named(string text, int depth)
    {
        var name = text.IndexOf(" «", StringComparison.Ordinal);
        return name > 0 && text.IndexOf('»', StringComparison.Ordinal) == text.Length - 1 && Find(text[..name], depth + 1) is { } what ? what + text[name..] : null;
    }

    private string? Match(string text, bool isStrict, int depth)
    {
        foreach (var pattern in _patterns)
        {
            if (pattern.Read(text) is { } data && !(isStrict && data.Any(d => d.Contains(". ", StringComparison.Ordinal))))
            {
                return Fill(pattern.Other, [.. data.Select((d, i) => Data(d, pattern.IsName(i), depth + 1))]);
            }
        }

        return null;
    }

    /// <summary>What was in a hole. Between quotes there is usually the name of a mod or a file: only an exact one is touched.</summary>
    private string Data(string text, bool isName, int depth)
    {
        if (isName)
        {
            return Of(text);
        }

        if (Find(text, depth) is { } found)
        {
            return found;
        }

        // «Contornos, Ratón y Sonido»: one by one.
        foreach (var separator in Separators)
        {
            if (text.Contains(separator, StringComparison.Ordinal))
            {
                var parts = text.Split(separator);
                var known = parts.Select(p => Data(p, isName: false, Deepest)).ToList();
                return known.SequenceEqual(parts) ? text : string.Join(Of(separator), known);
            }
        }

        return text;
    }

    /// <summary>
    /// Several sentences one after another, or one with its reason («No se pudo abrir. (Acceso denegado)»): each on its own,
    /// the longest that is known first. Null if none is known.
    /// </summary>
    private (string? Text, bool IsComplete) Pieces(string text, int depth)
    {
        var cuts = Cuts(text);
        for (var i = cuts.Count - 1; i >= 0; i--)
        {
            var (left, right) = (text[..cuts[i]], text[cuts[i]..]);
            if (Piece(left, Math.Max(depth, Deepest - 2)) is { } known)
            {
                var rest = Piece(right, depth);
                return (known + (rest ?? right), rest is not null);
            }
        }

        // Nobody knows how it begins, but maybe how it goes on.
        return (cuts.Count > 0 && Piece(text[cuts[0]..], depth) is { } last ? text[..cuts[0]] + last : null, false);
    }

    /// <summary>With the spaces and the brackets around it, which are not part of the sentence.</summary>
    private string? Piece(string text, int depth)
    {
        if (Find(text, depth) is { } whole)
        {
            return whole;
        }

        var core = text.Trim(' ', '\r', '\n', '(', ')', ':');
        return core.Length > 1 && core.Length < text.Length && Find(core, depth) is { } found
            ? text[..text.IndexOf(core, StringComparison.Ordinal)] + found + text[(text.IndexOf(core, StringComparison.Ordinal) + core.Length)..]
            : null;
    }

    private static List<int> Cuts(string text)
    {
        var cuts = new List<int>();
        for (var i = 1; i < text.Length - 1; i++)
        {
            if (text[i] == '\n' || (text[i] == ' ' && (text[i - 1] is '.' or '?' or '!' or ':' or '…' || text[i + 1] == '(')))
            {
                cuts.Add(i);
            }
        }

        return cuts;
    }

    private static string? Fill(string format, object?[] data)
    {
        try
        {
            return string.Format(CultureInfo.CurrentCulture, format, data);
        }
        catch (FormatException)
        {
            return null; // a hole too many in the list: better in Spanish than nothing
        }
    }

    private static Translation ReadEmbedded()
    {
        try
        {
            using var stream = typeof(Translation).Assembly.GetManifestResourceStream("ingles.json");
            return new Translation(stream is null ? [] : JsonSerializer.Deserialize<Dictionary<string, string>>(stream) ?? []);
        }
        catch (JsonException)
        {
            return new Translation(new Dictionary<string, string>());
        }
    }

    /// <summary>A sentence with holes, to recognize it once they are filled.</summary>
    private sealed class Pattern
    {
        private readonly List<string> _fixed;
        private readonly List<int> _holes;

        private Pattern(string spanish, string other, List<string> fixedParts, List<int> holes)
        {
            (Spanish, Other, _fixed, _holes) = (spanish, other, fixedParts, holes);
            Weight = fixedParts.Sum(f => f.Count(char.IsLetter));
            Length = fixedParts.Sum(f => f.Length);
        }

        public string Spanish { get; }
        public string Other { get; }

        /// <summary>Letters of its own: with too few («{0}: {1}») anything would fit.</summary>
        public int Weight { get; }

        /// <summary>All of its own, quotes too: «cambia «{0}»» before «cambia {0}».</summary>
        public int Length { get; }

        public static Pattern? Of(string spanish, string other)
        {
            var parts = new List<string>();
            var holes = new List<int>();
            var text = new StringBuilder();
            for (var i = 0; i < spanish.Length; i++)
            {
                var c = spanish[i];
                if (c is '{' or '}' && i + 1 < spanish.Length && spanish[i + 1] == c)
                {
                    text.Append(c);
                    i++;
                }
                else if (c == '{')
                {
                    var end = spanish.IndexOf('}', i);
                    var digits = end < 0 ? string.Empty : new string([.. spanish[(i + 1)..end].TakeWhile(char.IsAsciiDigit)]);
                    if (digits.Length == 0)
                    {
                        return null;
                    }

                    parts.Add(text.ToString());
                    text.Clear();
                    holes.Add(int.Parse(digits, CultureInfo.InvariantCulture));
                    i = end;
                }
                else
                {
                    text.Append(c);
                }
            }

            parts.Add(text.ToString());
            var pattern = new Pattern(spanish, other, parts, holes);
            return holes.Count > 0 && pattern.Weight >= 4 ? pattern : null;
        }

        /// <summary>The hole goes between quotes.</summary>
        public bool IsName(int hole)
        {
            var at = _holes.IndexOf(hole);
            return at >= 0 && (_fixed[at].EndsWith('«') || _fixed[at].EndsWith('\''));
        }

        /// <summary>What is in each hole of a finished sentence, or null if it is not this one.</summary>
        public string[]? Read(string text)
        {
            var (first, last) = (_fixed[0], _fixed[^1]);
            if (text.Length < first.Length + last.Length || !text.StartsWith(first, StringComparison.Ordinal) || !text.EndsWith(last, StringComparison.Ordinal))
            {
                return null;
            }

            var data = new string[_holes.Max() + 1];
            Array.Fill(data, string.Empty);
            var from = first.Length;
            var end = text.Length - last.Length;
            for (var i = 0; i < _holes.Count; i++)
            {
                var to = i == _holes.Count - 1 ? end : _fixed[i + 1].Length == 0 ? from : text.IndexOf(_fixed[i + 1], from, end - from, StringComparison.Ordinal);
                if (to < from)
                {
                    return null;
                }

                data[_holes[i]] = text[from..to];
                from = to + (i == _holes.Count - 1 ? 0 : _fixed[i + 1].Length);
            }

            return data;
        }
    }
}
