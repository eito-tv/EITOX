using System.Globalization;
using ModLoader.Core;

namespace ModLoader.Steam;

/// <summary>
/// How Steam opens a game: the options the player has written in its properties and the line that opens it without the video
/// of the beginning. Nothing is written here.
/// </summary>
public static class SteamLaunch
{
    private const string NoIntro = "-novid";

    /// <summary>The «Opciones de lanzamiento» of a game for the last account used on this PC; empty when there are none.</summary>
    public static string OwnOptions(string? steamRoot, int appId)
    {
        try
        {
            if (OwnFile(steamRoot) is not { } last)
            {
                return string.Empty;
            }

            var game = KeyValuesParser.ParseFile(last, KvParseOptions.SteamClient)["UserLocalConfigStore"]?["Software"]?["Valve"]?["Steam"]?["apps"]?[appId.ToString(CultureInfo.InvariantCulture)];
            return game?.GetValue("LaunchOptions")?.Trim() ?? string.Empty;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ModLoaderException)
        {
            return string.Empty;
        }
    }

    /// <summary>Where Steam keeps them for that account; null when nobody has used Steam on this PC.</summary>
    public static string? OwnFile(string? steamRoot)
    {
        var accounts = steamRoot is null ? null : new DirectoryInfo(Path.Combine(steamRoot, "userdata"));
        return accounts is { Exists: true }
            ? accounts.EnumerateDirectories().Select(a => new FileInfo(Path.Combine(a.FullName, "config", "localconfig.vdf"))).Where(f => f.Exists).MaxBy(f => f.LastWriteTimeUtc)?.FullName
            : null;
    }

    /// <summary>
    /// The configuration of Steam without «skip the video» in the options of that game; not one more letter changes. Null when
    /// it does not skip it or cannot be understood.
    /// </summary>
    public static string? WithIntro(string config, int appId)
    {
        ArgumentNullException.ThrowIfNull(config);
        string[] way = ["UserLocalConfigStore", "Software", "Valve", "Steam", "apps", appId.ToString(CultureInfo.InvariantCulture)];
        var inside = new List<string>();
        string? name = null;
        for (var i = 0; i < config.Length; i++)
        {
            switch (config[i])
            {
                case '{':
                    inside.Add(name ?? string.Empty);
                    name = null;
                    break;
                case '}' when inside.Count == 0:
                    return null;
                case '}':
                    inside.RemoveAt(inside.Count - 1);
                    name = null;
                    break;
                case '"':
                    var start = i + 1;
                    for (i = start; i < config.Length && config[i] != '"'; i++)
                    {
                        i += config[i] == '\\' ? 1 : 0;
                    }

                    if (i >= config.Length)
                    {
                        return null;
                    }

                    if (name is null)
                    {
                        name = config[start..i];
                        break;
                    }

                    if (name.Equals("LaunchOptions", StringComparison.OrdinalIgnoreCase) && inside.SequenceEqual(way, StringComparer.OrdinalIgnoreCase))
                    {
                        var options = config[start..i];
                        return SkipsIntro(options) ? config[..start] + Words(options) + config[i..] : null;
                    }

                    name = null;
                    break;
            }
        }

        return null;
    }

    private static string Words(string options) =>
        string.Join(' ', options.Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(o => !o.Equals(NoIntro, StringComparison.OrdinalIgnoreCase)));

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
