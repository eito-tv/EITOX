using System.Text;

namespace ModLoader.Config.Autoexec;

public enum CfgLineKind
{
    Blank,
    Comment,
    Code,

    /// <summary>A command EITOX switched off with its module («//EITOX-OFF cl_glow_item_r "1"»); turning the module on restores it.</summary>
    Disabled,

    /// <summary>A command the user removed from EITOX (a deleted bind); kept as a comment, never restored automatically.</summary>
    Removed,
    BlockBegin,
    BlockEnd,
}

/// <summary>One parsed line. <see cref="Block"/> is the managed block it belongs to («EITOX:glows», «ModLoader:spray»), markers included.</summary>
public sealed record CfgLine(int Index, string Text, CfgLineKind Kind, IReadOnlyList<CfgStatement> Statements, int CommentStart, string? Block)
{
    /// <summary>Blocks written by other parts of the app (the spray block): read, never edited from here.</summary>
    public bool IsProtected => Block is not null && !Block.StartsWith(AutoexecDocument.EitoxPrefix, StringComparison.Ordinal);

    /// <summary>Text after the disabled/removed marker, or the line itself.</summary>
    public string CodeText => Kind switch
    {
        CfgLineKind.Disabled => AutoexecDocument.StripMarker(Text, AutoexecDocument.DisabledMarker),
        CfgLineKind.Removed => AutoexecDocument.StripMarker(Text, AutoexecDocument.RemovedMarker),
        _ => Text,
    };
}

/// <summary>A command as it appears in the file.</summary>
public sealed record CfgCommand(CfgLine Line, CfgStatement Statement)
{
    public string Name => Statement.Name;

    /// <summary>The line holds only this command, so its value can be edited in place.</summary>
    public bool IsSimple => Line.Statements.Count == 1;

    public bool IsActive => Line.Kind == CfgLineKind.Code;

    /// <summary>For «bind KEY CMD»: the lower-case key.</summary>
    public string? BindKey => Name == "bind" && Statement.Tokens.Count >= 2 ? Statement.Tokens[1].Value.ToLowerInvariant() : null;

    /// <summary>For «bind KEY CMD»: the bound command (every remaining argument, as the engine joins them).</summary>
    public string? BindCommand => Name == "bind" && Statement.Tokens.Count >= 3 ? string.Join(' ', Statement.Tokens.Skip(2).Select(t => t.Value)) : null;

    /// <summary>For «alias NAME …»: the lower-case alias name.</summary>
    public string? AliasName => Name == "alias" && Statement.Tokens.Count >= 2 ? Statement.Tokens[1].Value.ToLowerInvariant() : null;

    /// <summary>For a cvar assignment: its value; null when the command has no argument (it would only print the value).</summary>
    public string? Value => Statement.FirstArg;
}

/// <summary>
/// The user's autoexec.cfg as a list of lines that EITOX edits surgically. Nothing is rebuilt: a managed value is
/// changed where it already is, a missing one is added to that module's own block at the end, and lines EITOX does
/// not understand are never touched. Text that round-trips unchanged is byte-identical (line endings, encoding).
/// </summary>
public sealed class AutoexecDocument
{
    public const string EitoxPrefix = "EITOX:";
    internal const string DisabledMarker = "//EITOX-OFF ";
    internal const string RemovedMarker = "//EITOX-QUITADO ";
    private static readonly string[] BeginMarkers = ["// >>> EITOX:", "// >>> ModLoader:"];
    private static readonly string[] EndMarkers = ["// <<< EITOX:", "// <<< ModLoader:"];

    private readonly List<string> _text;
    private List<CfgLine> _lines = [];

    private AutoexecDocument(List<string> text, string newLine, bool trailingNewLine, Encoding encoding, bool hasBom)
    {
        _text = text;
        NewLine = newLine;
        TrailingNewLine = trailingNewLine;
        Encoding = encoding;
        HasBom = hasBom;
        Reparse();
    }

    public string NewLine { get; }
    public bool TrailingNewLine { get; }
    public Encoding Encoding { get; }
    public bool HasBom { get; }
    public IReadOnlyList<CfgLine> Lines => _lines;
    public bool IsEmpty => _text.All(string.IsNullOrWhiteSpace);

    public static AutoexecDocument Parse(string? text) => Parse(text, new UTF8Encoding(false), false);

    private static AutoexecDocument Parse(string? text, Encoding encoding, bool bom)
    {
        text ??= string.Empty;
        var newLine = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var lines = text.Length == 0 ? [] : text.Split('\n').Select(l => l.TrimEnd('\r')).ToList();
        var trailing = lines.Count == 0 || lines[^1].Length == 0;
        if (lines.Count > 0 && lines[^1].Length == 0)
        {
            lines.RemoveAt(lines.Count - 1);
        }

        return new AutoexecDocument(lines, newLine, trailing, encoding, bom);
    }

    /// <summary>Decodes the file as UTF-8 when it is valid UTF-8 and as Windows-1252 otherwise, and remembers which, so saving never mangles accents.</summary>
    public static AutoexecDocument FromBytes(ReadOnlySpan<byte> bytes)
    {
        var bom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
        var body = bom ? bytes[3..] : bytes;
        try
        {
            var strict = new UTF8Encoding(false, throwOnInvalidBytes: true);
            return Parse(strict.GetString(body), new UTF8Encoding(false), bom);
        }
        catch (DecoderFallbackException)
        {
            var latin = CodePagesLatin();
            return Parse(latin.GetString(body), latin, false);
        }
    }

    public static AutoexecDocument Load(string path) => File.Exists(path) ? FromBytes(File.ReadAllBytes(path)) : Parse(null);

    private static Encoding CodePagesLatin() => Encoding.Latin1;

    public string Serialize()
    {
        if (_text.Count == 0)
        {
            return string.Empty;
        }

        var body = string.Join(NewLine, _text);
        return TrailingNewLine ? body + NewLine : body;
    }

    public byte[] ToBytes()
    {
        var bytes = Encoding.GetBytes(Serialize());
        return HasBom ? [0xEF, 0xBB, 0xBF, .. bytes] : bytes;
    }

    // ------------------------------------------------------------------ queries

    /// <summary>Every command in file order. Disabled ones are included only when asked.</summary>
    public IEnumerable<CfgCommand> Commands(bool includeDisabled = false) =>
        _lines.Where(l => l.Kind == CfgLineKind.Code || (includeDisabled && l.Kind == CfgLineKind.Disabled))
              .SelectMany(l => l.Statements.Select(s => new CfgCommand(l, s)));

    /// <summary>The value the engine ends up with after running the file top to bottom (last assignment wins).</summary>
    public string? GetEffective(string cvar)
    {
        var name = cvar.ToLowerInvariant();
        string? value = null;
        foreach (var c in Commands())
        {
            if (c.Name == name && c.Value is not null)
            {
                value = c.Value;
            }
        }

        return value;
    }

    /// <summary>The command bound to <paramref name="key"/> by this file (null when it does not bind it, or unbinds it last).</summary>
    public string? GetEffectiveBind(string key)
    {
        var k = key.ToLowerInvariant();
        string? value = null;
        foreach (var c in Commands())
        {
            if (c.BindKey == k)
            {
                value = c.BindCommand;
            }
            else if (c.Name == "unbind" && c.Statement.Tokens.Count >= 2 && c.Statement.Tokens[1].Value.Equals(k, StringComparison.OrdinalIgnoreCase))
            {
                value = null;
            }
        }

        return value;
    }

    public IReadOnlyList<CfgCommand> FindCvar(string cvar, bool includeDisabled = false)
    {
        var name = cvar.ToLowerInvariant();
        return [.. Commands(includeDisabled).Where(c => c.Name == name)];
    }

    public IReadOnlyList<CfgCommand> FindBind(string key, bool includeDisabled = false)
    {
        var k = key.ToLowerInvariant();
        return [.. Commands(includeDisabled).Where(c => c.BindKey == k)];
    }

    public IReadOnlySet<string> AliasNames() =>
        Commands(includeDisabled: true).Select(c => c.AliasName).OfType<string>().ToHashSet(StringComparer.OrdinalIgnoreCase);

    // ------------------------------------------------------------------ edits

    /// <summary>
    /// Makes <paramref name="cvar"/> end up as <paramref name="value"/>: every editable single-command line that sets it is
    /// updated in place (no duplicates are added); if it is not set anywhere editable, or something later in the file
    /// would still override it, it is written into the module's block at the end of the file.
    /// </summary>
    public void SetCvar(string module, string cvar, string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(cvar);
        if (!CfgSyntax.IsSafeQuotedText(value))
        {
            throw new ArgumentException($"Valor no válido para {cvar}.", nameof(value));
        }

        foreach (var c in FindCvar(cvar).Where(c => c.IsSimple && !c.Line.IsProtected && c.Value is not null))
        {
            _text[c.Line.Index] = CfgSyntax.ReplaceValue(c.Line.Text, c.Statement, c.Line.CommentStart, value);
        }

        Reparse();
        if (GetEffective(cvar) != value)
        {
            AppendToBlock(module, $"{cvar} {CfgSyntax.Quote(value)}");
        }
    }

    /// <summary>Same as <see cref="SetCvar"/> for «bind KEY CMD».</summary>
    public void SetBind(string module, string key, string command)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        if (!CfgSyntax.IsSafeQuotedText(command) || !CfgSyntax.IsSafeQuotedText(key))
        {
            throw new ArgumentException($"Bind no válido para {key}.", nameof(command));
        }

        foreach (var c in FindBind(key).Where(c => c.IsSimple && !c.Line.IsProtected))
        {
            _text[c.Line.Index] = ReplaceBind(c, command);
        }

        Reparse();
        if (GetEffectiveBind(key) != command)
        {
            AppendToBlock(module, $"bind {CfgSyntax.Quote(KeyText(key))} {CfgSyntax.Quote(command)}");
        }
    }

    /// <summary>Takes a bind out of the file: lines EITOX wrote are deleted, the user's own lines become a marked comment.</summary>
    public void RemoveBind(string key)
    {
        foreach (var c in FindBind(key).Where(c => c.IsSimple && !c.Line.IsProtected).OrderByDescending(c => c.Line.Index))
        {
            if (c.Line.Block is not null)
            {
                _text.RemoveAt(c.Line.Index);
            }
            else
            {
                _text[c.Line.Index] = Indent(c.Line.Text) + RemovedMarker + c.Line.Text.TrimStart();
            }
        }

        Reparse();
        CleanEmptyBlocks();
    }

    /// <summary>Adds a raw line to a module block (used for scripts such as null movement).</summary>
    public void AppendToBlock(string module, string line)
    {
        if (line.Contains('\n', StringComparison.Ordinal) || BeginMarkers.Concat(EndMarkers).Any(m => line.Contains(m, StringComparison.Ordinal)))
        {
            throw new ArgumentException("Una línea gestionada no puede contener saltos de línea ni marcadores.", nameof(line));
        }

        var section = EitoxPrefix + module;
        var end = _lines.FirstOrDefault(l => l.Kind == CfgLineKind.BlockEnd && l.Block == section);
        if (end is null)
        {
            if (_text.Count > 0 && _text[^1].Trim().Length > 0)
            {
                _text.Add(string.Empty);
            }

            _text.Add($"// >>> {section} (gestionado por EITOX)");
            _text.Add(line);
            _text.Add($"// <<< {section}");
        }
        else
        {
            _text.Insert(end.Index, line);
        }

        Reparse();
    }

    /// <summary>Deletes lines of a module's own block that match (EITOX wrote them, so nothing of the user's is lost).</summary>
    public void RemoveFromBlock(string module, Func<CfgLine, bool> match)
    {
        var section = EitoxPrefix + module;
        foreach (var l in _lines.Where(l => l.Block == section && l.Kind is not (CfgLineKind.BlockBegin or CfgLineKind.BlockEnd) && match(l)).OrderByDescending(l => l.Index).ToList())
        {
            _text.RemoveAt(l.Index);
        }

        Reparse();
        CleanEmptyBlocks();
    }

    /// <summary>Deletes, wherever they are, the lines with nothing but these commands. Only for commands EITOX invented (its scripts).</summary>
    public void RemoveLines(Func<CfgCommand, bool> owns)
    {
        foreach (var l in _lines.Where(l => l.Statements.Count > 0 && !l.IsProtected && l.Statements.All(s => owns(new CfgCommand(l, s)))).OrderByDescending(l => l.Index).ToList())
        {
            _text.RemoveAt(l.Index);
        }

        Reparse();
        CleanEmptyBlocks();
    }

    /// <summary>
    /// Comments out every active line whose commands all belong to the module (reversible with <see cref="EnableLines"/>).
    /// Lines that mix the module's commands with other commands are left alone. Returns how many lines changed.
    /// </summary>
    public int DisableLines(Func<CfgCommand, bool> owns)
    {
        var count = 0;
        foreach (var l in _lines.Where(l => l.Kind == CfgLineKind.Code && !l.IsProtected && l.Statements.All(s => owns(new CfgCommand(l, s)))))
        {
            _text[l.Index] = Indent(l.Text) + DisabledMarker + l.Text.TrimStart();
            count++;
        }

        Reparse();
        return count;
    }

    public int EnableLines(Func<CfgCommand, bool> owns)
    {
        var count = 0;
        foreach (var l in _lines.Where(l => l.Kind == CfgLineKind.Disabled && l.Statements.Count > 0 && l.Statements.All(s => owns(new CfgCommand(l, s)))))
        {
            _text[l.Index] = Indent(l.Text) + StripMarker(l.Text, DisabledMarker);
            count++;
        }

        Reparse();
        return count;
    }

    /// <summary>Replaces the whole text (manual editing or importing); the encoding and line endings of the original file are kept.</summary>
    public AutoexecDocument WithText(string text)
    {
        var parsed = Parse(text);
        return new AutoexecDocument([.. parsed._text], NewLine, parsed.TrailingNewLine || parsed._text.Count == 0, Encoding, HasBom);
    }

    // ------------------------------------------------------------------ internals

    internal static string StripMarker(string text, string marker)
    {
        var trimmed = text.TrimStart();
        return trimmed.StartsWith(marker, StringComparison.Ordinal) ? trimmed[marker.Length..] : trimmed;
    }

    private static string Indent(string text) => text[..(text.Length - text.TrimStart().Length)];

    private static string KeyText(string key) => key.Length == 1 ? key.ToLowerInvariant() : key.ToUpperInvariant();

    private static string ReplaceBind(CfgCommand c, string command)
    {
        var line = c.Line.Text;
        var tokens = c.Statement.Tokens;
        var keyToken = tokens[1];
        var sb = new StringBuilder();
        var last = tokens[^1];
        sb.Append(line, 0, keyToken.Start + keyToken.Length);
        sb.Append(' ').Append(CfgSyntax.Quote(command));
        if (c.Line.CommentStart >= 0)
        {
            var gap = line[(last.Start + last.Length)..c.Line.CommentStart];
            sb.Append(gap.Length == 0 ? " " : gap).Append(line, c.Line.CommentStart, line.Length - c.Line.CommentStart);
        }

        return sb.ToString().TrimEnd();
    }

    private void CleanEmptyBlocks()
    {
        while (true)
        {
            var end = _lines.FirstOrDefault(l => l.Kind == CfgLineKind.BlockEnd && l.Index > 0 && l.Block is not null
                && l.Block.StartsWith(EitoxPrefix, StringComparison.Ordinal)
                && _lines[l.Index - 1].Kind == CfgLineKind.BlockBegin && _lines[l.Index - 1].Block == l.Block);
            if (end is null)
            {
                return;
            }

            var begin = end.Index - 1;
            _text.RemoveRange(begin, 2);
            // Drop the blank separator EITOX put before the block when it is now redundant.
            var before = begin - 1;
            if (before >= 0 && _text[before].Trim().Length == 0 && (begin >= _text.Count || _text[begin].Trim().Length == 0))
            {
                _text.RemoveAt(before);
            }

            Reparse();
        }
    }

    private void Reparse()
    {
        var result = new List<CfgLine>(_text.Count);
        string? block = null;
        for (var i = 0; i < _text.Count; i++)
        {
            var text = _text[i];
            var trimmed = text.Trim();
            if (BeginMarkers.FirstOrDefault(m => trimmed.StartsWith(m, StringComparison.Ordinal)) is { } begin)
            {
                var rest = trimmed[(begin.Length - (begin.Contains("EITOX", StringComparison.Ordinal) ? EitoxPrefix.Length : "ModLoader:".Length))..];
                var space = rest.IndexOf(' ', StringComparison.Ordinal);
                block = space < 0 ? rest : rest[..space];
                result.Add(new CfgLine(i, text, CfgLineKind.BlockBegin, [], -1, block));
                continue;
            }

            if (EndMarkers.Any(m => trimmed.StartsWith(m, StringComparison.Ordinal)))
            {
                result.Add(new CfgLine(i, text, CfgLineKind.BlockEnd, [], -1, block));
                block = null;
                continue;
            }

            if (trimmed.Length == 0)
            {
                result.Add(new CfgLine(i, text, CfgLineKind.Blank, [], -1, block));
                continue;
            }

            var kind = trimmed.StartsWith(DisabledMarker, StringComparison.Ordinal) ? CfgLineKind.Disabled
                : trimmed.StartsWith(RemovedMarker, StringComparison.Ordinal) ? CfgLineKind.Removed
                : CfgLineKind.Code;
            var code = kind switch
            {
                CfgLineKind.Disabled => StripMarker(text, DisabledMarker),
                CfgLineKind.Removed => StripMarker(text, RemovedMarker),
                _ => text,
            };
            var (statements, comment) = CfgSyntax.ParseLine(code);
            if (kind == CfgLineKind.Code && statements.Count == 0)
            {
                kind = CfgLineKind.Comment;
            }

            // Offsets of disabled lines refer to the code after the marker; they are only read, never used to edit in place.
            result.Add(new CfgLine(i, text, kind, statements, comment, block));
        }

        _lines = result;
    }
}
