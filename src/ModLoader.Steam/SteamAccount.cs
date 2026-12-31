using System.Globalization;
using ModLoader.Core;

namespace ModLoader.Steam;

/// <summary>Somebody who uses Steam on this PC.</summary>
/// <param name="Name">The one their friends see; null when Steam has not written it down.</param>
/// <param name="Folder">userdata\&lt;id&gt;: what Steam keeps of them here.</param>
public sealed record SteamAccount(uint Id, string? Name, string Folder)
{
    /// <summary>The part of a 64-bit Steam id that is not the account.</summary>
    private const ulong PersonBase = 76561197960265728;

    /// <summary>
    /// Whose Steam is being changed: the one signed in now; with Steam closed, the last one who signed in. Null when nobody
    /// has ever signed in on this PC.
    /// </summary>
    /// <param name="signedIn"><see cref="SteamLocator.ActiveUser"/>; 0 when nobody is.</param>
    public static SteamAccount? Current(string steamRoot, uint signedIn)
    {
        var userdata = Path.Combine(steamRoot, "userdata");
        var known = Known(steamRoot);
        SteamAccount Of(uint id) => new(id, known.FirstOrDefault(k => k.Id == id).Name, Path.Combine(userdata, id.ToString(CultureInfo.InvariantCulture)));
        if (signedIn != 0)
        {
            return Of(signedIn);
        }

        if (known.OrderByDescending(k => k.IsLast).ThenByDescending(k => k.When).Select(k => Of(k.Id)).FirstOrDefault(a => Directory.Exists(a.Folder)) is { } last)
        {
            return last;
        }

        try
        {
            return Directory.Exists(userdata)
                ? Directory.EnumerateDirectories(userdata)
                    .Select(d => (Id: uint.TryParse(Path.GetFileName(d), NumberStyles.None, CultureInfo.InvariantCulture, out var id) ? id : 0, File: new FileInfo(Path.Combine(d, "config", "localconfig.vdf"))))
                    .Where(a => a.Id != 0 && a.File.Exists).OrderByDescending(a => a.File.LastWriteTimeUtc).Select(a => Of(a.Id)).FirstOrDefault()
                : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static List<(uint Id, string? Name, bool IsLast, long When)> Known(string steamRoot)
    {
        try
        {
            var file = Path.Combine(steamRoot, "config", "loginusers.vdf");
            var users = File.Exists(file) ? KeyValuesParser.ParseFile(file, KvParseOptions.SteamClient)["users"] : null;
            return
            [
                .. (users?.Children ?? []).Where(u => u.IsBlock && ulong.TryParse(u.Key, NumberStyles.None, CultureInfo.InvariantCulture, out var id) && id > PersonBase)
                    .Select(u => ((uint)(ulong.Parse(u.Key, CultureInfo.InvariantCulture) - PersonBase), u.GetValue("PersonaName"), u.GetValue("MostRecent") == "1",
                        long.TryParse(u.GetValue("Timestamp"), out var when) ? when : 0)),
            ];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ModLoaderException)
        {
            return []; // without names the folders are still there
        }
    }
}
