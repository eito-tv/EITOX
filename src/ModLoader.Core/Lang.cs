using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace ModLoader.Core;

/// <summary>
/// The language EITOX is shown in. The Spanish text in the code is the key: in Spanish it comes out as it is written, and in
/// English it is looked up in Idioma/ingles.json. What has no English yet comes out in Spanish, and nothing fails.
/// <para>
/// Three ways in: <see cref="T"/> for a fixed text, <see cref="F"/> for a sentence that carries data, and
/// <see cref="Show"/> for a sentence that was already put together in Spanish. What is saved (history, backups, journal,
/// packages) and what the engine throws stays in Spanish always, so it does not depend on the language, and goes through
/// <see cref="Show"/> when somebody is going to read it.
/// </para>
/// It is set once, when EITOX starts: changing it asks to open EITOX again.
/// </summary>
public static class Lang
{
    public const string Spanish = "es";
    public const string English = "en";

    private static Translation? _translation;

    public static bool IsEnglish => _translation is not null;

    /// <summary>Anything that is not English is Spanish, as EITOX always was.</summary>
    public static string Known(string? code) => string.Equals(code, English, StringComparison.OrdinalIgnoreCase) ? English : Spanish;

    public static void Use(string? code) => _translation = Known(code) == English ? Translation.English : null;

    /// <summary>A fixed text.</summary>
    public static string T(string text) => _translation is { } t ? t.Of(text) : text;

    /// <summary>A sentence with data inside. The key is the sentence with its holes: «Borrar {0}».</summary>
    public static string F(FormattableString text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return _translation is { } t ? t.Of(text) : text.ToString(CultureInfo.CurrentCulture);
    }

    /// <summary>A sentence that was saved, logged or thrown in Spanish, with its data already in it.</summary>
    [return: NotNullIfNotNull(nameof(text))]
    public static string? Show(string? text) => text is not null && _translation is { } t ? t.OfFinished(text) : text;

    /// <summary>
    /// Dates and numbers in English the way the player has them in Windows (order of the date, 24 hours, decimal point): only
    /// the words change. In Spanish nothing is touched.
    /// </summary>
    public static CultureInfo EnglishCulture(CultureInfo windows)
    {
        ArgumentNullException.ThrowIfNull(windows);
        if (windows.TwoLetterISOLanguageName == English)
        {
            return windows;
        }

        var culture = (CultureInfo)CultureInfo.GetCultureInfo("en-US").Clone();
        culture.NumberFormat = (NumberFormatInfo)windows.NumberFormat.Clone();
        culture.DateTimeFormat.ShortDatePattern = windows.DateTimeFormat.ShortDatePattern;
        culture.DateTimeFormat.ShortTimePattern = windows.DateTimeFormat.ShortTimePattern;
        culture.DateTimeFormat.LongTimePattern = windows.DateTimeFormat.LongTimePattern;
        return culture;
    }
}
