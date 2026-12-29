using ModLoader.Core;

namespace ModLoader.Steam;

public sealed record WorkshopSubscription(ulong PublishedFileId, DateTimeOffset? Subscribed, bool DisabledLocally);

/// <summary>Reads userdata/&lt;account&gt;/ugc/550_subscriptions.vdf for every local Steam account.</summary>
public static class WorkshopSubscriptions
{
    /// <summary>Those of every account that has been used on this computer.</summary>
    public static IReadOnlyList<WorkshopSubscription> Load(string steamRoot)
    {
        var byId = new Dictionary<ulong, WorkshopSubscription>();
        foreach (var sub in Files(steamRoot).SelectMany(f => Parse(File.ReadAllText(f))))
        {
            byId[sub.PublishedFileId] = sub;
        }

        return [.. byId.Values];
    }

    /// <summary>Those of the account that changed them last: the one being used.</summary>
    public static IReadOnlyList<WorkshopSubscription> LoadLatest(string steamRoot) =>
        Files(steamRoot).MaxBy(File.GetLastWriteTimeUtc) is { } file ? [.. Parse(File.ReadAllText(file))] : [];

    private static IEnumerable<string> Files(string steamRoot) =>
        Path.Combine(steamRoot, "userdata") is var userdata && Directory.Exists(userdata)
            ? Directory.EnumerateDirectories(userdata).Select(a => Path.Combine(a, "ugc", $"{GameInstallation.AppId}_subscriptions.vdf")).Where(File.Exists)
            : [];

    public static IEnumerable<WorkshopSubscription> Parse(string vdfText)
    {
        var root = KeyValuesParser.Parse(vdfText, KvParseOptions.SteamClient)["subscribedfiles"];
        foreach (var item in root?.Children.Where(c => c.IsBlock) ?? [])
        {
            if (!ulong.TryParse(item.GetValue("publishedfileid"), out var id))
            {
                continue;
            }

            DateTimeOffset? subscribed = long.TryParse(item.GetValue("time_subscribed"), out var unix) ? DateTimeOffset.FromUnixTimeSeconds(unix) : null;
            yield return new WorkshopSubscription(id, subscribed, item.GetValue("disabled_locally") == "1");
        }
    }
}
