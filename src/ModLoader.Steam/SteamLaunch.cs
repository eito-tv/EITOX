using System.Globalization;
using ModLoader.Core;

namespace ModLoader.Steam;

/// <summary>
/// How Steam opens a game: the options the player has written in its properties and the line that opens it without the video
/// of the beginning. Steam's own configuration is only read.
/// </summary>
public static class SteamLaunch
{
    private const string NoIntro = "-novid";

    /// <summary>The «Opciones de lanzamiento» of a game for the last account used on this PC; empty when there are none.</summary>
    public static string OwnOptions(string? steamRoot, int appId)
    {
        try
        {
            var accounts = steamRoot is null ? null : new DirectoryInfo(Path.Combine(steamRoot, "userdata"));
            var last = accounts is { Exists: true }
                ? accounts.EnumerateDirectories().Select(a => new FileInfo(Path.Combine(a.FullName, "config", "localconfig.vdf"))).Where(f => f.Exists).MaxBy(f => f.LastWriteTimeUtc)
                : null;
            if (last is null)
            {
                return string.Empty;
            }

            var game = KeyValuesParser.ParseFile(last.FullName, KvParseOptions.SteamClient)["UserLocalConfigStore"]?["Software"]?["Valve"]?["Steam"]?["apps"]?[appId.ToString(CultureInfo.InvariantCulture)];
            return game?.GetValue("LaunchOptions")?.Trim() ?? string.Empty;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ModLoaderException)
        {
            return string.Empty;
        }
    }

    public static bool SkipsIntro(string options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return options.Split(' ', StringSplitOptions.RemoveEmptyEntries).Contains(NoIntro, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Arguments for steam.exe. The options of the player go in the line too: it has not been checked whether Steam adds them
    /// by itself when it is asked this way, and twice does no harm.
    /// </summary>
    public static string WithoutIntro(int appId, string ownOptions)
    {
        ArgumentNullException.ThrowIfNull(ownOptions);
        var own = ownOptions.Contains("%command%", StringComparison.OrdinalIgnoreCase) ? string.Empty : ownOptions.Trim() + " ";
        return string.Create(CultureInfo.InvariantCulture, $"-applaunch {appId} {own.TrimStart()}{NoIntro}");
    }
}
