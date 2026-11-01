using System.Text;

namespace ModLoader.Core;

/// <summary>A Valve KeyValues node: either a leaf with a value or a block with ordered children.</summary>
public sealed class KvNode
{
    public KvNode(string key, string? value = null)
    {
        Key = key;
        Value = value;
    }

    public string Key { get; }
    public string? Value { get; set; }
    public List<KvNode> Children { get; } = [];
    public bool IsBlock => Value is null;

    /// <summary>First child whose key matches (case-insensitive, like the engine).</summary>
    public KvNode? this[string key] => Children.Find(c => string.Equals(c.Key, key, StringComparison.OrdinalIgnoreCase));

    public string? GetValue(string key) => this[key]?.Value;
}

public sealed record KvParseOptions(bool ProcessEscapes)
{
    /// <summary>Steam client files (libraryfolders.vdf, *.acf, ugc subscriptions) escape backslashes.</summary>
    public static readonly KvParseOptions SteamClient = new(ProcessEscapes: true);

    /// <summary>Game files (addonlist.txt, gameinfo.txt, addoninfo.txt) keep backslashes literal.</summary>
    public static readonly KvParseOptions GameFile = new(ProcessEscapes: false);
}

/// <summary>Tolerant KeyValues text parser (quoted/unquoted tokens, // comments, [$CONDITIONAL] tags).</summary>
public static class KeyValuesParser
{
    public static KvNode Parse(string text, KvParseOptions options)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(options);
        var root = new KvNode("<root>");
        var stack = new Stack<KvNode>();
        stack.Push(root);
        var tokens = Tokenize(text, options).GetEnumerator();
        string? pendingKey = null;

        while (tokens.MoveNext())
        {
            var (kind, value) = tokens.Current;
            switch (kind)
            {
                case TokenKind.Open:
                    var block = new KvNode(pendingKey ?? string.Empty);
                    stack.Peek().Children.Add(block);
                    stack.Push(block);
                    pendingKey = null;
                    break;
                case TokenKind.Close:
                    if (pendingKey is not null)
                    {
                        stack.Peek().Children.Add(new KvNode(pendingKey, string.Empty));
                        pendingKey = null;
                    }

                    if (stack.Count > 1)
                    {
                        stack.Pop();
                    }

                    break;
                case TokenKind.Conditional:
                    break;
                default:
                    if (pendingKey is null)
                    {
                        pendingKey = value;
                    }
                    else
                    {
                        stack.Peek().Children.Add(new KvNode(pendingKey, value));
                        pendingKey = null;
                    }

                    break;
            }
        }

        return root;
    }

    public static KvNode ParseFile(string path, KvParseOptions options) =>
        Parse(File.ReadAllText(path, Encoding.UTF8), options);

    private enum TokenKind
    {
        String,
        Open,
        Close,
        Conditional,
    }

    private static IEnumerable<(TokenKind Kind, string Value)> Tokenize(string text, KvParseOptions options)
    {
        var i = 0;
        var sb = new StringBuilder();
        while (i < text.Length)
        {
            var c = text[i];
            if (char.IsWhiteSpace(c) || c == '﻿')
            {
                i++;
            }
            else if (c == '/' && i + 1 < text.Length && text[i + 1] == '/')
            {
                while (i < text.Length && text[i] != '\n')
                {
                    i++;
                }
            }
            else if (c == '{')
            {
                i++;
                yield return (TokenKind.Open, "{");
            }
            else if (c == '}')
            {
                i++;
                yield return (TokenKind.Close, "}");
            }
            else if (c == '[')
            {
                var end = text.IndexOf(']', i);
                end = end < 0 ? text.Length - 1 : end;
                i = end + 1;
                yield return (TokenKind.Conditional, string.Empty);
            }
            else if (c == '"')
            {
                sb.Clear();
                i++;
                while (i < text.Length && text[i] != '"')
                {
                    if (options.ProcessEscapes && text[i] == '\\' && i + 1 < text.Length)
                    {
                        i++;
                        sb.Append(text[i] switch { 'n' => '\n', 't' => '\t', _ => text[i] });
                    }
                    else
                    {
                        sb.Append(text[i]);
                    }

                    i++;
                }

                i++;
                yield return (TokenKind.String, sb.ToString());
            }
            else
            {
                sb.Clear();
                while (i < text.Length && !char.IsWhiteSpace(text[i]) && text[i] is not ('{' or '}' or '"'))
                {
                    if (text[i] == '/' && i + 1 < text.Length && text[i + 1] == '/')
                    {
                        break;
                    }

                    sb.Append(text[i]);
                    i++;
                }

                yield return (TokenKind.String, sb.ToString());
            }
        }
    }
}
