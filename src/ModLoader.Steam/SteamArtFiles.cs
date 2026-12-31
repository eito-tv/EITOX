using System.Globalization;
using ModLoader.Core;

namespace ModLoader.Steam;

/// <summary>The four pictures of a game that Steam lets the player change. Their names are in the saved designs.</summary>
public enum SteamArtKind
{
    /// <summary>«Portada»: the tall one, in the library.</summary>
    Cover,

    /// <summary>«Fondo»: the big one of the page of the game.</summary>
    Hero,

    /// <summary>«Logo»: the title over the background.</summary>
    Logo,

    /// <summary>«Portada amplia»: the last game played, in the home of the library.</summary>
    Wide,
}

/// <summary>
/// Where the pictures are (docs/hallazgos.md, H30). The ones of the player go in userdata\&lt;account&gt;\config\grid with the
/// number of the game in their name; the original ones are apart, in a cache that is only read.
/// </summary>
public static class SteamArtFiles
{
    /// <summary>The only ones Steam reads. When both are there it shows the first.</summary>
    public static IReadOnlyList<string> Extensions { get; } = [".jpg", ".png"];

    public static string Folder(SteamAccount account)
    {
        ArgumentNullException.ThrowIfNull(account);
        return Path.Combine(account.Folder, "config", "grid");
    }

    public static string NameOf(SteamArtKind kind) => GameInstallation.AppId.ToString(CultureInfo.InvariantCulture) + kind switch
    {
        SteamArtKind.Cover => "p",
        SteamArtKind.Hero => "_hero",
        SteamArtKind.Logo => "_logo",
        _ => string.Empty,
    };

    /// <summary>Every file that could be the player's picture, whether it is there or not.</summary>
    public static IReadOnlyList<string> Places(SteamAccount account, SteamArtKind kind) => [.. Extensions.Select(e => Path.Combine(Folder(account), NameOf(kind) + e))];

    /// <summary>The player's own picture, as Steam chooses it; null when they see the original one.</summary>
    public static string? Own(SteamAccount account, SteamArtKind kind) => Places(account, kind).FirstOrDefault(File.Exists);

    /// <summary>The original picture that Steam has downloaded; null when it has not yet.</summary>
    public static string? Original(string steamRoot, SteamArtKind kind)
    {
        var cache = Path.Combine(steamRoot, "appcache", "librarycache");
        var app = GameInstallation.AppId.ToString(CultureInfo.InvariantCulture);
        string[] names = kind switch
        {
            SteamArtKind.Cover => ["library_600x900", "library_capsule"],
            SteamArtKind.Hero => ["library_hero"],
            SteamArtKind.Logo => ["logo"],
            _ => ["library_header", "header"],
        };
        try
        {
            // In a folder of the game, in one inside it, or (older versions) loose with the number in front.
            List<string> files =
            [
                .. Path.Combine(cache, app) is var own && Directory.Exists(own) ? Directory.EnumerateFiles(own, "*", SearchOption.AllDirectories) : [],
                .. Directory.Exists(cache) ? Directory.EnumerateFiles(cache, app + "_*") : [],
            ];
            string Plain(string file) => Path.GetFileNameWithoutExtension(file) is var n && n.StartsWith(app + "_", StringComparison.Ordinal) ? n[(app.Length + 1)..] : n;
            return names.Select(n => files.FirstOrDefault(f => Plain(f).Equals(n, StringComparison.OrdinalIgnoreCase))
                // In some languages only the translated one is there («library_600x900_spanish»).
                ?? files.FirstOrDefault(f => Plain(f).StartsWith(n + "_", StringComparison.OrdinalIgnoreCase) && !Plain(f).Contains("blur", StringComparison.OrdinalIgnoreCase)))
                .FirstOrDefault(f => f is not null);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
