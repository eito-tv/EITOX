using ModLoader.Config.Autoexec;
using ModLoader.Core;
using ModLoader.Tests.TestSupport;

namespace ModLoader.Tests.Config;

/// <summary>What the editor of the autoexec says about the line the player is on.</summary>
public sealed class LineGuideTests
{
    private static readonly AutoexecCatalog Catalog = new();

    [Theory]
    [InlineData("cl_crosshair_alpha 138", "Es de «Mira del juego». Va de 0 a 255; el juego trae 255.")]
    [InlineData("cl_crosshair_dynamic \"0\" // quieta", "Es de «Mira del juego». 1 es sí y 0 es no; el juego trae 1.")]
    [InlineData("cl_glow_survivor_g \"0.4\"", "Es de «Contornos»: el verde de «Compañeros». Va de 0 a 1; el juego trae 0.4.")]
    [InlineData("bind \"f3\" \"say_team ¡Gracias!\"", "Al pulsar F3: decir «¡Gracias!».")]
    [InlineData("bind space +jump", "Al pulsar Espacio: saltar.")]
    [InlineData("bind \"k\" \"kill\"", "Al pulsar K: «kill».")]
    [InlineData("unbind \"n\"", "N deja de hacer lo que hacía.")]
    [InlineData("alias rapido \"fps_max 60\"", "Guarda varios comandos con el nombre «rapido».")]
    [InlineData("exec otro.cfg", "Lee también los comandos de «otro.cfg».")]
    [InlineData("echo hola", "Escribe un texto en la consola.")]
    [InlineData("cl_downloadfilter all", "Es tuya: EITOX no la toca.")]
    [InlineData("cl_no_existe 1", "El juego no conoce «cl_no_existe»: no hace nada.")]
    [InlineData("// mis ajustes", "Es una nota: el juego se la salta.")]
    [InlineData("//EITOX-OFF fps_max \"60\"", "Está apagada: el juego se la salta.")]
    [InlineData("//EITOX-QUITADO bind \"k\" \"kill\"", "La quitaste en EITOX: ya no hace nada.")]
    [InlineData("", "")]
    public void SaysWhatALineDoes(string line, string expected)
    {
        var game = GameCommandCatalog.FromNames(["cl_downloadfilter", "kill"]);

        Assert.Equal(expected, LineGuide.Explain(Catalog, AutoexecDocument.Parse(line + "\n"), 0, game));
    }

    [Theory]
    [InlineData("EITOX:glows", 0, "Aquí empieza lo que guarda EITOX de «Contornos».")]
    [InlineData("EITOX:glows", 1, "Es de «Contornos».")]
    [InlineData("EITOX:glows", 2, "Aquí termina lo que guarda EITOX de «Contornos».")]
    [InlineData("ModLoader:spray", 0, "Aquí empieza tu spray. Se cambia en «Sprays».")]
    [InlineData("ModLoader:spray", 1, "Es de tu spray. Se cambia en «Sprays».")]
    [InlineData("ModLoader:spray", 2, "Aquí termina tu spray. Se cambia en «Sprays».")]
    public void SaysWhoKeepsABlock(string block, int line, string expected)
    {
        var doc = AutoexecDocument.Parse($"// >>> {block}\nalias uno \"echo 1\"\n// <<< {block}\n");

        Assert.Equal(expected, LineGuide.Explain(Catalog, doc, line, null));
    }

    /// <summary>Until the list of commands of the game is read, nothing is said to be wrong.</summary>
    [Fact]
    public void WithoutTheListOfTheGameNothingIsUnknown() =>
        Assert.Equal("Es tuya: EITOX no la toca.", LineGuide.Explain(Catalog, AutoexecDocument.Parse("cl_no_existe 1"), 0, null));

    /// <summary>The commands live in the libraries: without them the list would be short and good lines would look wrong.</summary>
    [Fact]
    public void WithoutTheLibrariesOfTheGameNoCommandIsJudged()
    {
        using var dir = new TempDir();
        File.WriteAllText(dir.Combine("left4dead2.exe"), "algo_que_no_es_la_lista");
        var game = new GameInstallation(dir.Path, GameSource.Custom, true);
        Assert.Null(GameCommandCatalog.Load(game, dir.Combine("lista.txt")));

        Directory.CreateDirectory(dir.Combine("bin"));
        File.WriteAllText(dir.Combine("bin", "engine.dll"), "fps_max");
        Assert.True(GameCommandCatalog.Load(game, dir.Combine("lista.txt"))!.Contains("fps_max"));
    }
}
