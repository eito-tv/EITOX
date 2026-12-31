using System.Net;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ModLoader.Backgrounds;
using ModLoader.Config.Autoexec;
using ModLoader.Core;
using ModLoader.Services.Crosshair;
using ModLoader.Sprays;

namespace ModLoader.Tests.Core;

/// <summary>
/// The list Idioma/ingles.json against the source code: a new text without English, or an English one that loses the name
/// or the number it carried, stops here and not on the screen of a player.
/// </summary>
public sealed partial class LanguageListTests
{
    private static readonly IReadOnlyDictionary<string, string> English = Translation.English.Texts;

    /// <summary>In Spanish on purpose: what EITOX writes inside files of the game or of its mods, and its test runs.</summary>
    private static readonly string[] StaysInSpanish =
    [
        "EITOX - Iconos del menu", "Iconos propios de los modos del menu, hechos con EITOX.", "EITOX - Menu del juego", "Musica y sonidos propios del menu, puestos con EITOX.",
        "// >>> {0} (gestionado por EITOX)", "{0}{1} (gestionado por EITOX)", "\"AddonInfo\"",
        "Paquete Versus generado por EITOX. No edites ni muevas", "Generado: {0:yyyy-MM-dd HH:mm}", "Orden de carga (el primero gana",
        "EITOX_SCREENSHOT_TOOLS=apply rechazado", "Mod de ejemplo", "Sale del paquete y vuelve a cargarse por separado", "«Scenic Loading Screens» solo cambia", "Paquete creado: 12 mods en Versus.", "\n// linea de prueba",
        "Español", "EITOX se verá en el idioma nuevo cuando lo vuelvas a abrir.\n\nEITOX will be", // in both languages at once
    ];

    [Fact]
    public void Every_visible_text_has_english()
    {
        var missing = CodeTexts().Where(t => t.IsShown || LooksSpanish(t.Text)).ToList().Concat(XamlTexts())
            .Where(t => !English.ContainsKey(t.Text) && !StaysInSpanish.Any(s => t.Text.StartsWith(s, StringComparison.Ordinal)))
            .Select(t => $"{t.Where}: {t.Text}")
            .Concat(EngineNames().Where(n => !English.ContainsKey(n)).Select(n => $"motor: {n}"))
            .Distinct().ToList();

        Assert.True(missing.Count == 0, $"{missing.Count} textos sin inglés en src/ModLoader.Core/Idioma/ingles.json:\n" + string.Join('\n', missing.Take(60)));
    }

    [Fact]
    public void Sentences_with_data_carry_the_same_in_both_languages()
    {
        var wrong = English.Where(t => !Holes(t.Key).SequenceEqual(Holes(t.Value)) || Edges(t.Key) != Edges(t.Value)).Select(t => $"{t.Key} → {t.Value}").ToList();

        Assert.True(wrong.Count == 0, "No llevan los mismos huecos, o los mismos espacios al principio y al final:\n" + string.Join('\n', wrong));
    }

    /// <summary>A text put straight in a page, without «inf:T», would come out in Spanish and nobody would notice.</summary>
    [Fact]
    public void Pages_do_not_carry_texts_outside_the_list()
    {
        string[] names = ["EITOX", "EITO", "PayPal", "Left 4 Dead 2", "Autoexec", "FPS", "Steam", "GitHub", "Discord"];
        var loose = Files("*.xaml").SelectMany(f => PlainAttribute().Matches(File.ReadAllText(f))
            .Select(m => WebUtility.HtmlDecode(m.Groups["text"].Value)).Where(t => Letters().IsMatch(t) && !names.Contains(t.Trim())).Select(t => $"{Path.GetFileName(f)}: {t}")).Distinct().ToList();

        Assert.True(loose.Count == 0, "Textos sin {inf:T '…'}:\n" + string.Join('\n', loose));
    }

    /// <summary>Names and sentences that come from the engine in Spanish and are translated when they are shown.</summary>
    private static IEnumerable<string> EngineNames() =>
    [
        .. new AutoexecCatalog().Modules.SelectMany(m => new[] { m.Name, m.Summary }),
        .. GlowsModule.Colors.SelectMany(c => new[] { c.Label, c.Detail }),
        .. GlowsModule.Looks.SelectMany(l => new[] { l.Name, l.Detail }),
        .. LerpModule.Presets.SelectMany(p => new[] { p.Name, p.Tagline, p.Explanation }),
        .. MenuIconService.Icons.Select(i => i.Name),
        .. MenuLookService.Sounds.Select(s => s.Name),
        .. CrosshairShape.All.Select(s => s.Name),
        .. SprayFrames.Rgb.Concat(SprayFrames.Solids).Select(f => f.Name),
        .. VideoQualityLevel.All.Select(q => q.Name),
    ];

    private sealed record Found(string Where, string Text, bool IsShown);

    private static IEnumerable<Found> XamlTexts() => Files("*.xaml").SelectMany(f => InTheList().Matches(File.ReadAllText(f))
        .Select(m => Regex.Replace(WebUtility.HtmlDecode(m.Groups["text"].Value), @"\\(.)", "$1"))
        .Select(t => new Found(Path.GetFileName(f), t.StartsWith("{}", StringComparison.Ordinal) ? t[2..] : t, IsShown: true)));

    private static ParallelQuery<Found> CodeTexts() => Files("*.cs").AsParallel().SelectMany(f =>
    {
        var tree = CSharpSyntaxTree.ParseText(File.ReadAllText(f), new CSharpParseOptions(LanguageVersion.Preview));
        return tree.GetRoot().DescendantNodes().OfType<ExpressionSyntax>()
            .Where(e => e is LiteralExpressionSyntax or InterpolatedStringExpressionSyntax or BinaryExpressionSyntax && !IsPartOfText(e) && !e.Ancestors().OfType<AttributeSyntax>().Any())
            .Select(e => (Node: e, Text: TextOf(e)))
            .Where(e => e.Text is not null && (Letters().IsMatch(e.Text) || (IsShown(e.Node) && SpanishSign().IsMatch(e.Text))))
            .Select(e => new Found($"{Path.GetFileName(f)}:{tree.GetLineSpan(e.Node.Span).StartLinePosition.Line + 1}", e.Text!.ReplaceLineEndings("\n"), IsShown(e.Node)))
            .ToList();
    });

    /// <summary>What the player reads is inside Lang.T(…) or Lang.F(…), also when it is one of several answers.</summary>
    private static bool IsShown(ExpressionSyntax e)
    {
        SyntaxNode? around = e.Parent;
        while (around is ConditionalExpressionSyntax or ParenthesizedExpressionSyntax or SwitchExpressionArmSyntax or SwitchExpressionSyntax)
        {
            around = around.Parent;
        }

        return around is ArgumentSyntax { Parent.Parent: InvocationExpressionSyntax call } && call.Expression.ToString() is "Lang.T" or "Lang.F";
    }

    private static bool IsPartOfText(ExpressionSyntax e) =>
        e.Parent is ParenthesizedExpressionSyntax || (e.Parent is BinaryExpressionSyntax sum && TextOf(sum) is not null);

    /// <summary>The text as a key of the list: «a» + «b» joined, and {0}, {1}… where the data goes. Null if it is not only text.</summary>
    private static string? TextOf(ExpressionSyntax e)
    {
        switch (e)
        {
            case ParenthesizedExpressionSyntax p:
                return TextOf(p.Expression);
            case LiteralExpressionSyntax l when l.IsKind(SyntaxKind.StringLiteralExpression):
                return l.Token.ValueText;
            case BinaryExpressionSyntax b when b.IsKind(SyntaxKind.AddExpression):
                return TextOf(b.Left) is { } left && TextOf(b.Right) is { } right ? left + right : null;
            case InterpolatedStringExpressionSyntax i:
                var (text, hole) = (new StringBuilder(), 0);
                foreach (var part in i.Contents)
                {
                    _ = part is InterpolationSyntax h
                        ? text.Append('{').Append(hole++).Append(h.AlignmentClause).Append(h.FormatClause).Append('}')
                        : text.Append(((InterpolatedStringTextSyntax)part).TextToken.ValueText.Replace("{", "{{", StringComparison.Ordinal).Replace("}", "}}", StringComparison.Ordinal));
                }

                return text.ToString();
            default:
                return null;
        }
    }

    private static bool LooksSpanish(string text) => SpanishSign().IsMatch(text) || SpanishWords().Count(text) >= 1 && text.Contains(' ', StringComparison.Ordinal);

    private static IEnumerable<string> Holes(string text) => Hole().Matches(text.Replace("{{", string.Empty, StringComparison.Ordinal)).Select(m => m.Value).Order(StringComparer.Ordinal);

    private static (string, string) Edges(string text) => (text[..^text.TrimStart().Length], text[text.TrimEnd().Length..]);

    /// <summary>The code of the program; the command line tool is only in Spanish.</summary>
    private static IEnumerable<string> Files(string pattern) => Directory.EnumerateDirectories(Path.Combine(Repo(), "src"))
        .Where(d => Path.GetFileName(d) != "ModLoader.Cli")
        .SelectMany(d => Directory.EnumerateFiles(d, pattern, SearchOption.AllDirectories))
        .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal));

    private static string Repo([CallerFilePath] string here = "") => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", ".."));

    [GeneratedRegex(@"\{inf:T '(?<text>(?:\\.|[^'\\])*)'\}")]
    private static partial Regex InTheList();

    [GeneratedRegex(@"\b(?:Text|Content|ToolTip|Header|Title|AutomationProperties\.Name|AutomationProperties\.HelpText)=""(?<text>[^""{][^""]*)""")]
    private static partial Regex PlainAttribute();

    [GeneratedRegex(@"\p{L}{2}")]
    private static partial Regex Letters();

    [GeneratedRegex(@"(?<!\{)\{\d[^}]*\}")]
    private static partial Regex Hole();

    [GeneratedRegex(@"[áéíóúñÁÉÍÓÚÑ¿¡«»]")]
    private static partial Regex SpanishSign();

    [GeneratedRegex(@"\b(?:de|del|la|el|los|las|un|una|que|se|con|para|por|en|tu|tus|su|al|es|sin|ya|hay|falta|abre|cierra|elige)\b", RegexOptions.IgnoreCase)]
    private static partial Regex SpanishWords();
}
