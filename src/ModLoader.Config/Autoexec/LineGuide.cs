using System.Globalization;

namespace ModLoader.Config.Autoexec;

/// <summary>What a line of the autoexec does, in plain words: the editor says it for the line the player is on.</summary>
public static class LineGuide
{
    private const string BlockBegin = "// >>> ";

    /// <param name="gameCommands">Names that exist in the installed game, or null while they are not known: then no line is said to be wrong.</param>
    public static string Explain(AutoexecCatalog catalog, AutoexecDocument doc, int line, GameCommandCatalog? gameCommands)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(doc);
        var at = doc.Lines[line];
        return at.Kind switch
        {
            CfgLineKind.Blank => string.Empty,
            CfgLineKind.Comment => "Es una nota: el juego se la salta.",
            CfgLineKind.Disabled => "Está apagada: el juego se la salta.",
            CfgLineKind.Removed => "La quitaste en EITOX: ya no hace nada.",
            CfgLineKind.BlockBegin or CfgLineKind.BlockEnd => Edge(catalog, at),
            _ when at.IsProtected => "Es de tu spray. Se cambia en «Sprays».",
            _ => Command(catalog, new CfgCommand(at, at.Statements[0]), doc.AliasNames(), gameCommands),
        };
    }

    private static string Edge(AutoexecCatalog catalog, CfgLine line)
    {
        var verb = line.Text.TrimStart().StartsWith(BlockBegin, StringComparison.Ordinal) ? "empieza" : "termina";
        return catalog.Modules.FirstOrDefault(m => AutoexecDocument.EitoxPrefix + m.Id == line.Block) is { } module
            ? $"Aquí {verb} lo que guarda EITOX de «{module.Name}»."
            : line.IsProtected ? $"Aquí {verb} tu spray. Se cambia en «Sprays»."
            : $"Aquí {verb} una parte que guarda EITOX.";
    }

    private static string Command(AutoexecCatalog catalog, CfgCommand command, IReadOnlySet<string> aliases, GameCommandCatalog? gameCommands)
    {
        var owner = catalog.OwnerOf(command);
        if (owner is BindsModule && command is { BindKey: { } key, BindCommand: { } does })
        {
            return $"Al pulsar {SourceKeys.Display(key)}: {SourceKeys.DescribeUse(does) ?? $"«{does}»"}.";
        }

        if (owner is not null)
        {
            var part = owner is GlowsModule ? Channel(command.Name) : string.Empty;
            return $"Es de «{owner.Name}»{part}." + (owner.FindCvar(command.Name) is { } setting ? Range(setting) : string.Empty);
        }

        return command.Name switch
        {
            "unbind" when command.Value is { } freed => $"{SourceKeys.Display(freed)} deja de hacer lo que hacía.",
            "alias" when command.AliasName is { } name => $"Guarda varios comandos con el nombre «{name}».",
            "exec" when command.Value is { } file => $"Lee también los comandos de «{file}».",
            "echo" => "Escribe un texto en la consola.",
            var name when !AutoexecCatalog.Exists(name, aliases, gameCommands) => $"El juego no conoce «{name}»: no hace nada.",
            _ => "Es tuya: EITOX no la toca.",
        };
    }

    private static string Range(CvarDef setting) => setting.Kind == SettingKind.Toggle
        ? $" 1 es sí y 0 es no; el juego trae {setting.GameDefault}."
        : string.Create(CultureInfo.InvariantCulture, $" Va de {setting.Min:0.##} a {setting.Max:0.##}; el juego trae {setting.GameDefault}.");

    /// <summary>«: el verde de «Compañeros»», for one of the three numbers of a contour.</summary>
    private static string Channel(string name) => GlowsModule.Colors.FirstOrDefault(c => c.CvarNames(true).Contains(name)) is not { } color ? string.Empty
        : $": el {name[^1] switch { 'r' => "rojo", 'g' => "verde", _ => "azul" }} de «{color.Label}»{(name.Contains("_colorblind_", StringComparison.Ordinal) ? " en modo daltónico" : string.Empty)}";
}
