using System.Globalization;
using ModLoader.Core;

namespace ModLoader.Tests.Core;

/// <summary>With lists of their own: which language is in use is one for the whole process, and the tests run at the same time.</summary>
public sealed class TranslationTests
{
    private static readonly Translation Some = new(new Dictionary<string, string>
    {
        ["Guardar"] = "Save",
        ["Borrar {0}"] = "Delete {0}",
        ["Falta el archivo {0}."] = "The file {0} is missing.",
        ["Prueba otra vez."] = "Try again.",
        ["No se pudo abrir {0}: {1}"] = "{0} couldn't be opened: {1}",
        ["Poner «{0}» en el paquete"] = "Put “{0}” in the pack",
        ["{0}: {1}"] = "{0} - {1}",
        ["Contornos"] = "Glows",
        ["Sonido"] = "Sound",
        ["Aplicar {0}"] = "Apply {0}",
        [" y "] = " and ",
        ["Pesa {0:0.0} GB de {1}"] = "Of {1}, it takes {0:0.0} GB",
    });

    [Fact]
    public void Without_english_it_comes_out_in_spanish()
    {
        var name = "x";
        Assert.Equal("Guardar", new Translation(new Dictionary<string, string>()).Of("Guardar"));
        Assert.Equal("Cerrar", Some.Of("Cerrar"));
        Assert.Equal("Cerrar x", Some.Of((FormattableString)$"Cerrar {name}"));
        Assert.Equal("Cerrar x", Some.OfFinished("Cerrar x"));
    }

    [Fact]
    public void Data_goes_to_its_place()
    {
        var (size, name) = (1.25, "mapa");
        Assert.Equal($"Of mapa, it takes {size:0.0} GB", Some.Of((FormattableString)$"Pesa {size:0.0} GB de {name}"));
    }

    [Theory]
    [InlineData("Guardar", "Save")]
    [InlineData("Borrar mapa.vpk", "Delete mapa.vpk")]
    [InlineData("No se pudo abrir a.vpk: Falta el archivo b.txt.", "a.vpk couldn't be opened: The file b.txt is missing.")]
    [InlineData("Falta el archivo b.txt. Prueba otra vez.", "The file b.txt is missing. Try again.")]
    [InlineData("Aplicar Contornos y Sonido", "Apply Glows and Sound")]
    [InlineData("Poner «Mi sonido» en el paquete", "Put “Mi sonido” in the pack")] // the name of a mod is left alone
    [InlineData("Aplicar «Mi mod» y Sonido", "Apply “Mi mod” and Sound")]
    [InlineData("Contornos «Rojos»", "Glows “Rojos”")]
    [InlineData("C:\\juego: algo", "C:\\juego: algo")] // «{0}: {1}» would fit anything
    [InlineData("", "")]
    public void A_finished_sentence_is_recognized(string spanish, string english) => Assert.Equal(english, Some.OfFinished(spanish));

    /// <summary>What was saved or thrown with its data in it says the same as if it had been built in English.</summary>
    [Fact]
    public void Every_sentence_of_the_list_is_recognized_with_its_data_in()
    {
        object[] data = [.. Enumerable.Range(1, 9).Select(n => $"Zz{n}")];
        var list = Translation.English;
        var wrong = list.Texts.Where(t => t.Key.Contains("{0", StringComparison.Ordinal) && t.Key.Replace("{0}", string.Empty, StringComparison.Ordinal).Count(char.IsLetter) >= 12)
            .Select(t => (Expected: string.Format(CultureInfo.InvariantCulture, t.Value, data), Got: list.OfFinished(string.Format(CultureInfo.InvariantCulture, t.Key, data))))
            .Where(t => t.Expected != t.Got).Select(t => $"{t.Expected}  ≠  {t.Got}").ToList();

        Assert.True(wrong.Count == 0, string.Join('\n', wrong));
    }

    [Theory]
    [InlineData("en", "en")]
    [InlineData("EN", "en")]
    [InlineData("es", "es")]
    [InlineData("fr", "es")]
    [InlineData(null, "es")]
    public void Anything_that_is_not_english_is_spanish(string? code, string known) => Assert.Equal(known, Lang.Known(code));

    [Fact]
    public void In_english_the_dates_keep_the_order_of_windows()
    {
        var culture = Lang.EnglishCulture(CultureInfo.GetCultureInfo("es-MX"));
        var day = new DateTime(2026, 12, 31);
        Assert.Equal(day.ToString("d", CultureInfo.GetCultureInfo("es-MX")), day.ToString("d", culture));
        Assert.Equal("December", day.ToString("MMMM", culture));
    }
}
