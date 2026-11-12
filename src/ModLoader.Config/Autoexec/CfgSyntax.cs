using System.Globalization;
using System.Text;

namespace ModLoader.Config.Autoexec;

/// <summary>One command inside a cfg line («a 1; b 2» holds two). Offsets are relative to the line.</summary>
public sealed record CfgStatement(string Text, int Start, IReadOnlyList<CfgToken> Tokens)
{
    /// <summary>Lower-case command name («cl_crosshair_red», «bind», «alias»…).</summary>
    public string Name => Tokens.Count == 0 ? string.Empty : Tokens[0].Value.ToLowerInvariant();

    public IReadOnlyList<CfgToken> Args => Tokens.Count <= 1 ? [] : [.. Tokens.Skip(1)];

    /// <summary>The argument string as the engine sees it for a cvar: first argument, or every argument joined.</summary>
    public string? FirstArg => Tokens.Count > 1 ? Tokens[1].Value : null;
}

/// <summary>A token and whether it was written between quotes.</summary>
public readonly record struct CfgToken(string Value, bool Quoted, int Start, int Length);

/// <summary>
/// Source cfg lexical rules as the engine applies them when it runs a file: «//» starts a comment and «;» separates
/// commands, both only outside quotes; a quoted token runs to the next quote (there are no escapes).
/// </summary>
public static class CfgSyntax
{
    /// <summary>Splits a line into its code part (statements) and its trailing comment (index of «//» or -1).</summary>
    public static (IReadOnlyList<CfgStatement> Statements, int CommentStart) ParseLine(string line)
    {
        ArgumentNullException.ThrowIfNull(line);
        var statements = new List<CfgStatement>();
        var inQuotes = false;
        var start = 0;
        var commentStart = -1;
        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (c == '"')
            {
                inQuotes = !inQuotes;
            }
            else if (!inQuotes && c == '/' && i + 1 < line.Length && line[i + 1] == '/')
            {
                commentStart = i;
                break;
            }
            else if (!inQuotes && c == ';')
            {
                Add(statements, line, start, i);
                start = i + 1;
            }
        }

        Add(statements, line, start, commentStart < 0 ? line.Length : commentStart);
        return (statements, commentStart);
    }

    private static void Add(List<CfgStatement> list, string line, int start, int end)
    {
        var text = line[start..end];
        var tokens = Tokenize(text, start);
        if (tokens.Count > 0)
        {
            list.Add(new CfgStatement(text, start, tokens));
        }
    }

    /// <summary>Whitespace-separated tokens; a quoted token keeps its spaces and loses its quotes.</summary>
    public static IReadOnlyList<CfgToken> Tokenize(string text, int offset = 0)
    {
        ArgumentNullException.ThrowIfNull(text);
        var tokens = new List<CfgToken>();
        var i = 0;
        while (i < text.Length)
        {
            if (char.IsWhiteSpace(text[i]))
            {
                i++;
                continue;
            }

            if (text[i] == '"')
            {
                var end = text.IndexOf('"', i + 1);
                var close = end < 0 ? text.Length : end;
                tokens.Add(new CfgToken(text[(i + 1)..close], true, offset + i, (end < 0 ? text.Length : end + 1) - i));
                i = end < 0 ? text.Length : end + 1;
                continue;
            }

            var s = i;
            while (i < text.Length && !char.IsWhiteSpace(text[i]) && text[i] != '"')
            {
                i++;
            }

            tokens.Add(new CfgToken(text[s..i], false, offset + s, i - s));
        }

        return tokens;
    }

    /// <summary>Text that is safe inside one quoted cfg token (no quotes, no line breaks).</summary>
    public static bool IsSafeQuotedText(string? value) =>
        value is not null && value.IndexOfAny(['"', '\r', '\n']) < 0;

    /// <summary>Formats a value the way EITOX writes cvars: always quoted.</summary>
    public static string Quote(string value) => "\"" + value + "\"";

    public static string FormatNumber(double value, int decimals)
    {
        var rounded = Math.Round(value, decimals, MidpointRounding.AwayFromZero);
        if (decimals == 0)
        {
            return rounded.ToString("0", CultureInfo.InvariantCulture);
        }

        var text = rounded.ToString("0." + new string('#', decimals), CultureInfo.InvariantCulture);
        return text.Contains('.', StringComparison.Ordinal) ? text : text + ".0";
    }

    /// <summary>Parses a number written in a cfg (invariant culture; «.5» and «1.» are accepted, like the engine).</summary>
    public static bool TryParseNumber(string? text, out double value)
    {
        value = 0;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        return double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value) && double.IsFinite(value);
    }

    /// <summary>Rebuilds a single-command line with a new first argument, keeping indentation, name spelling and comment.</summary>
    public static string ReplaceValue(string line, CfgStatement statement, int commentStart, string newValue)
    {
        ArgumentNullException.ThrowIfNull(line);
        ArgumentNullException.ThrowIfNull(statement);
        var nameToken = statement.Tokens[0];
        // Keep the author's style: «fps_max 0» stays unquoted, «fps_max "0"» stays quoted.
        var quote = statement.Tokens.Count < 2 || statement.Tokens[1].Quoted || newValue.Length == 0 || newValue.Any(char.IsWhiteSpace);
        var sb = new StringBuilder();
        sb.Append(line, 0, nameToken.Start);
        sb.Append(line, nameToken.Start, nameToken.Length);
        sb.Append(' ').Append(quote ? Quote(newValue) : newValue);
        var codeEnd = commentStart < 0 ? line.Length : commentStart;
        var lastToken = statement.Tokens[^1];
        var afterStatement = lastToken.Start + lastToken.Length;
        // Keep the original gap before a trailing comment («fps_max 0   // nota»), so aligned comments stay aligned.
        if (commentStart >= 0)
        {
            var gap = line[afterStatement..codeEnd];
            sb.Append(gap.Length == 0 ? " " : gap);
            sb.Append(line, commentStart, line.Length - commentStart);
        }

        return sb.ToString().TrimEnd();
    }
}
