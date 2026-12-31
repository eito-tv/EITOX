using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;

namespace ModLoader.Core;

/// <summary>Something that is always seen in the middle of the screen: a crosshair of a mod or of EITOX.</summary>
/// <param name="Text">Its block, as it is in the file.</param>
/// <param name="Image">Under «materials/vgui», with «/»; null when it shows something else (a letter).</param>
/// <param name="Wide">In the units of the game's interface: the height of the screen is always 480.</param>
public sealed record HudPanel(string Text, string? Image, string X, string Y, int Wide, int Tall);

/// <summary>
/// The crosshair of the mods. The game's own cannot have any shape, so they put a picture in the middle of the screen through a
/// part of the interface that is always there: the file of the notice of what is picked up is the usual one, and the one of the
/// team, for example, works too. The game has nothing in the middle in any of them. Everything else in the file (the game's or of a
/// mod that changes the interface) is kept letter by letter.
/// </summary>
public static class HudCrosshair
{
    /// <summary>The one EITOX uses.</summary>
    public const string LayoutPath = "resource/ui/hud/itempickup.res";

    /// <summary>One of the files of the interface of the match, where a mod can have put its crosshair.</summary>
    /// <param name="path">Inside the mod, in lower case.</param>
    public static bool IsLayout(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        return path.StartsWith("resource/ui/hud/", StringComparison.Ordinal) && path.EndsWith(".res", StringComparison.Ordinal);
    }

    /// <summary>The part of EITOX.</summary>
    private const string OwnName = "EitoxMira";

    /// <summary>Bigger than this it is a decoration of the whole screen.</summary>
    private const int Largest = 240;

    /// <summary>The ones it shows; null when the file is not understood.</summary>
    public static IReadOnlyList<HudPanel>? Read(byte[] layout) => Parse(layout) is { } l ? [.. l.Crosshairs.Select(b => b.ToPanel(l.Text))] : null;

    /// <summary>The same file with these crosshairs in the place of the ones it had; null when it is not understood.</summary>
    /// <param name="blocks"><see cref="Block"/> or <see cref="HudPanel.Text"/>; none leaves it without crosshair.</param>
    public static byte[]? With(byte[] layout, params IEnumerable<string> blocks)
    {
        ArgumentNullException.ThrowIfNull(blocks);
        if (Parse(layout) is not { } l)
        {
            return null;
        }

        var text = new StringBuilder(l.Text);
        text.Insert(l.End, string.Concat(blocks.Select(b => $"{(l.End > 0 && l.Text[l.End - 1] != '\n' ? "\r\n" : string.Empty)}\t{b.Trim()}\r\n")));
        foreach (var (start, end) in l.Crosshairs.Select(b => b.Lines(l.Text)).Reverse())
        {
            text.Remove(start, end - start);
        }

        return Encoding.Latin1.GetBytes(text.ToString());
    }

    /// <summary>
    /// What reaches the package when the mod with the player's crosshair is over another that changes the interface: the file of that
    /// one, with this crosshair in the place of its own. When it is not understood, the first one alone.
    /// </summary>
    /// <param name="ours">Null for a file the first one does not bring: there it only loses its crosshair, if it has one.</param>
    public static byte[] Combine(byte[]? ours, byte[] under) => ours is null ? (Read(under) is { Count: > 0 } ? With(under) : null) ?? under
        : Read(ours) is { } own && With(under, own.Select(p => p.Text)) is { } both ? both : ours;

    /// <param name="image">Under «materials/vgui».</param>
    /// <param name="side">In units of the interface, even: that way the middle is the middle of the screen.</param>
    public static string Block(string image, int side) => string.Join("\r\n\t",
        $"\"{OwnName}\"", "{",
        "\t\"ControlName\"\t\"ImagePanel\"", $"\t\"fieldName\"\t\"{OwnName}\"",
        $"\t\"xpos\"\t\"c-{side / 2}\"", $"\t\"ypos\"\t\"c-{side / 2}\"", $"\t\"wide\"\t\"{side}\"", $"\t\"tall\"\t\"{side}\"", "\t\"zpos\"\t\"-1\"",
        "\t\"visible\"\t\"1\"", "\t\"enabled\"\t\"1\"", "\t\"scaleImage\"\t\"1\"", $"\t\"image\"\t\"{image}\"", "}");

    private sealed record Layout(string Text, int End, IReadOnlyList<Part> Parts)
    {
        public IEnumerable<Part> Crosshairs => Parts.Where(p => p.IsCrosshair);
    }

    private sealed record Part(string Name, int Start, int End, IReadOnlyDictionary<string, string> Values)
    {
        public bool IsCrosshair => Value("visible") != "0" && IsCentred(Value("xpos"), Value("wide")) && IsCentred(Value("ypos"), Value("tall"));

        public HudPanel ToPanel(string text) => new(text[Start..End], Value("image")?.Replace('\\', '/').Trim('/'), Value("xpos")!, Value("ypos")!, Number(Value("wide")), Number(Value("tall")));

        /// <summary>With the spaces before and the end of its line.</summary>
        public (int Start, int End) Lines(string text)
        {
            var (start, end) = (Start, End);
            while (start > 0 && text[start - 1] is ' ' or '\t')
            {
                start--;
            }

            while (end < text.Length && text[end] is ' ' or '\t' or '\r')
            {
                end++;
            }

            return (start, end < text.Length && text[end] == '\n' ? end + 1 : End);
        }

        private string? Value(string key) => Values.GetValueOrDefault(key);
    }

    /// <summary>«c-12» with 24: from twelve before the middle to twelve after.</summary>
    private static bool IsCentred(string? position, string? size) =>
        position is ['c' or 'C', ..] && Number(size) is > 0 and <= Largest and var length
        && (position.Length == 1 || int.TryParse(position.AsSpan(1), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out _))
        && Math.Abs(Number(position[1..]) + (length / 2.0)) <= 8;

    private static int Number(string? value) => int.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var n) ? n : 0;

    [SuppressMessage("Globalization", "CA1308", Justification = "Not for people.")]
    private static Layout? Parse(byte[] layout)
    {
        ArgumentNullException.ThrowIfNull(layout);
        if (layout is [0xFF, 0xFE, ..] or [0xFE, 0xFF, ..])
        {
            return null; // in two bytes a letter: the game does not read these either
        }

        var text = Encoding.Latin1.GetString(layout); // one letter for each byte, so what is not touched stays the same
        var parts = new List<Part>();
        var (depth, name, key) = (0, default(Token?), default(string));
        Dictionary<string, string> values = [];
        foreach (var token in Tokens(text))
        {
            switch (token.Kind)
            {
                case '?':
                    return null;
                case '{':
                    depth++;
                    if (depth == 2)
                    {
                        values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    }

                    key = null;
                    break;
                case '}' when depth == 1:
                    return new Layout(text, LineStart(text, token.Start), parts);
                case '}':
                    depth--;
                    if (depth == 1 && name is { } first)
                    {
                        parts.Add(new Part(first.Text, first.Start, token.End, values));
                        name = null;
                    }

                    if (depth < 0)
                    {
                        return null;
                    }

                    key = null;
                    break;
                default:
                    if (depth == 1)
                    {
                        name = token;
                    }
                    else if (depth == 2 && key is null)
                    {
                        key = token.Text;
                    }
                    else if (depth == 2)
                    {
                        values[key!] = token.Text;
                        key = null;
                    }

                    break;
            }
        }

        // Without its last «}» the game reads it all the same, and there are mods like that; cut inside a part, it does not.
        return depth == 1 && name is null && parts.Count > 0 ? new Layout(text, text.Length, parts) : null;
    }

    /// <summary>Where the line starts when there is nothing before on it.</summary>
    private static int LineStart(string text, int at)
    {
        var start = at;
        while (start > 0 && text[start - 1] is ' ' or '\t')
        {
            start--;
        }

        return start == 0 || text[start - 1] == '\n' ? start : at;
    }

    private readonly record struct Token(char Kind, int Start, int End, string Text);

    /// <summary>Texts («"»), braces and, when it cannot go on, «?». Comments and platforms ([$X360]) are left out.</summary>
    private static IEnumerable<Token> Tokens(string text)
    {
        var i = text.StartsWith("\u00EF\u00BB\u00BF", StringComparison.Ordinal) ? 3 : 0;
        while (i < text.Length)
        {
            var c = text[i];
            if (char.IsWhiteSpace(c))
            {
                i++;
            }
            else if (c == '/' && i + 1 < text.Length && text[i + 1] == '/')
            {
                i = text.IndexOf('\n', i) is var end and >= 0 ? end + 1 : text.Length;
            }
            else if (c == '[')
            {
                i = text.IndexOf(']', i) is var end and >= 0 ? end + 1 : text.Length;
            }
            else if (c is '{' or '}')
            {
                yield return new Token(c, i, ++i, string.Empty);
            }
            else if (c == '"')
            {
                var end = text.IndexOf('"', i + 1);
                if (end < 0)
                {
                    yield return new Token('?', i, i, string.Empty);
                    yield break;
                }

                yield return new Token('"', i, end + 1, text[(i + 1)..end]);
                i = end + 1;
            }
            else
            {
                var end = i;
                while (end < text.Length && !char.IsWhiteSpace(text[end]) && text[end] is not ('"' or '{' or '}'))
                {
                    end++;
                }

                yield return new Token('"', i, end, text[i..end]);
                i = end;
            }
        }
    }
}
