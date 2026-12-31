using System.Globalization;
using ModLoader.Core;

namespace ModLoader.Services;

/// <summary>
/// Which language EITOX opens in: the one of Ajustes, unless the player has just chosen one in the installer. The installer
/// does not touch settings.json: it leaves a note beside EITOX («en 20261231153000») that each player reads once.
/// </summary>
public static class LanguageChoice
{
    public const string SetupNote = "idioma.txt";

    /// <summary>Takes the choice of the installer, if there is a new one. True when the settings changed and have to be saved.</summary>
    public static bool TakeFromSetup(AppSettings settings, string appFolder)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (Note(appFolder) is not { } note || note == settings.LanguageFromSetup)
        {
            return false;
        }

        settings.LanguageFromSetup = note;
        settings.Language = Lang.Known(note.Split(' ')[0]);
        return true;
    }

    /// <summary>The language the installer left, for a notice that comes before there are settings; Spanish if there is none.</summary>
    public static string FromSetup(string appFolder) => Lang.Known(Note(appFolder)?.Split(' ')[0]);

    /// <summary>From here on everything is shown in that language. In Spanish the dates and numbers of Windows are left alone.</summary>
    public static void Use(string? language)
    {
        Lang.Use(language);
        if (Lang.IsEnglish)
        {
            CultureInfo.CurrentCulture = CultureInfo.DefaultThreadCurrentCulture = Lang.EnglishCulture(CultureInfo.CurrentCulture);
            CultureInfo.CurrentUICulture = CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.GetCultureInfo("en-US");
        }
    }

    private static string? Note(string appFolder)
    {
        try
        {
            var file = Path.Combine(appFolder, SetupNote);
            return File.Exists(file) && File.ReadAllText(file).Trim() is { Length: > 0 and < 100 } note ? note : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
