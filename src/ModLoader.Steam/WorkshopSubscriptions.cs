using ModLoader.Core;

namespace ModLoader.Steam;

public sealed record WorkshopSubscription(ulong PublishedFileId, DateTimeOffset? Subscribed, bool DisabledLocally);

/// <summary>Reads userdata/&lt;account&gt;/ugc/550_subscriptions.vdf for every local Steam account.</summary>
public static class WorkshopSubscriptions
{
    public static IReadOnlyList<WorkshopSubscription> Load(string steamRoot)
    {
        var userdata = Path.Combine(steamRoot, "userdata");
        if (!Directory.Exists(userdata))
        {
            return [];
        }

        var byId = new Dictionary<ulong, WorkshopSubscription>();
        foreach (var account in Directory.EnumerateDirectories(userdata))
        {
            var file = Path.Combine(account, "ugc", $"{GameInstallation.AppId}_subscriptions.vdf");
            if (!File.Exists(file))
            {
                continue;
            }

            foreach (var sub in Parse(File.ReadAllText(file)))
            {
                byId[sub.PublishedFileId] = sub;
            }
        }

        return [.. byId.Values];
    }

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
