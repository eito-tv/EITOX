using ModLoader.Core;

namespace ModLoader.Services;

/// <summary>Eito's public links (socials, donations): a button only exists for a link EITOX would actually open.</summary>
public static class PublicLink
{
    /// <summary>An absolute https address. Null, empty or anything else hides its button until the link is filled in.</summary>
    public static bool IsUsable(string? url) => Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps;

    /// <summary>How a profile is known, «@eito_ttv», instead of its whole address. Where the address has a code and not a name, what is there.</summary>
    public static string Handle(string url)
    {
        var uri = new Uri(url);
        var name = Uri.UnescapeDataString(uri.Segments[^1]).Trim('/');
        return uri.Host switch
        {
            "discord.gg" => Lang.T("Entra a mi servidor"),
            "open.spotify.com" => Lang.T("Mi música"),
            _ when name.Length == 0 => uri.Host,
            _ when uri.Segments.Length > 2 => name,
            _ => "@" + name.TrimStart('@'),
        };
    }

    public static IReadOnlyList<(string Name, string Url)> Usable(IEnumerable<(string Name, string? Url)> links) =>
        [.. links.Where(l => IsUsable(l.Url)).Select(l => (l.Name, l.Url!))];
}
