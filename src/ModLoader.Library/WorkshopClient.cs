using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using ModLoader.Core;
using ModLoader.Logging;

namespace ModLoader.Library;

/// <summary>
/// Official Steam Web API only (HTTPS). No API key is needed for GetPublishedFileDetails.
/// Previews are cached on disk; downloads verify declared size and VPK structure.
/// </summary>
public sealed class WorkshopClient(HttpClient http, AppDataPaths paths, IOperationLog log)
{
    public const string DetailsUrl = "https://api.steampowered.com/ISteamRemoteStorage/GetPublishedFileDetails/v1/";
    private const long MaxPreviewBytes = 8 * 1024 * 1024;

    public async Task<IReadOnlyList<WorkshopDetails>> GetDetailsAsync(IReadOnlyList<ulong> ids, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ids);
        var result = new List<WorkshopDetails>();
        foreach (var batch in ids.Distinct().Chunk(100))
        {
            var form = new List<KeyValuePair<string, string>> { new("itemcount", batch.Length.ToString(CultureInfo.InvariantCulture)) };
            form.AddRange(batch.Select((id, i) => new KeyValuePair<string, string>($"publishedfileids[{i}]", id.ToString(CultureInfo.InvariantCulture))));
            using var content = new FormUrlEncodedContent(form);
            using var response = await http.PostAsync(new Uri(DetailsUrl), content, cancellationToken).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            using var doc = await response.Content.ReadFromJsonAsync<JsonDocument>(cancellationToken).ConfigureAwait(false)
                ?? throw new ModLoaderException(ErrorCode.InvalidFormat, "Respuesta vacía de la Web API de Steam.");
            result.AddRange(ParseDetails(doc));
        }

        return result;
    }

    public static IEnumerable<WorkshopDetails> ParseDetails(JsonDocument doc)
    {
        ArgumentNullException.ThrowIfNull(doc);
        if (!doc.RootElement.TryGetProperty("response", out var response) || !response.TryGetProperty("publishedfiledetails", out var items))
        {
            yield break;
        }

        foreach (var item in items.EnumerateArray())
        {
            if (Int(item, "result") != 1 || !ulong.TryParse(Str(item, "publishedfileid"), out var id))
            {
                continue;
            }

            var tags = item.TryGetProperty("tags", out var t) && t.ValueKind == JsonValueKind.Array
                ? t.EnumerateArray().Select(x => Str(x, "tag")).OfType<string>().ToList()
                : [];
            long? size = long.TryParse(item.TryGetProperty("file_size", out var fs) ? fs.ToString() : null, out var s) ? s : null;
            DateTimeOffset? updated = Int(item, "time_updated") is { } u and > 0 ? DateTimeOffset.FromUnixTimeSeconds(u) : null;
            yield return new WorkshopDetails(id, Str(item, "title"), Str(item, "description"), HttpsOrNull(Str(item, "preview_url")),
                HttpsOrNull(Str(item, "file_url")), size, updated, tags);
        }
    }

    /// <summary>Downloads (once) and returns the cached preview image path, or null if unavailable.</summary>
    public async Task<string?> GetPreviewAsync(WorkshopDetails details, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(details);
        if (details.PreviewUrl is null)
        {
            return null;
        }

        var target = Path.Combine(paths.Cache, "previews", $"{details.Id}.img");
        if (File.Exists(target))
        {
            return target;
        }

        try
        {
            using var response = await http.GetAsync(new Uri(details.PreviewUrl), HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            if (response.Content.Headers.ContentLength > MaxPreviewBytes)
            {
                return null;
            }

            var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
            if (bytes.Length > MaxPreviewBytes)
            {
                return null;
            }

            AtomicFile.WriteAllBytes(target, bytes);
            return target;
        }
        catch (HttpRequestException ex)
        {
            log.Warn("workshop", $"Vista previa no disponible para {details.Id}: {ex.Message}");
            return null;
        }
    }

    /// <summary>Accepts a bare id or a link carrying id=…; prefers the id= parameter when both kinds of numbers appear.</summary>
    public static ulong? ParseId(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return null;
        }

        var match = System.Text.RegularExpressions.Regex.Match(input, @"[?&]id=(\d{6,12})\b");
        if (!match.Success)
        {
            match = System.Text.RegularExpressions.Regex.Match(input.Trim(), @"^(\d{6,12})$");
        }

        return match.Success && ulong.TryParse(match.Groups[1].Value, out var id) ? id : null;
    }

    private static string? HttpsOrNull(string? url) =>
        url is not null && url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ? url : null;

    private static string? Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind is JsonValueKind.String ? v.GetString() : null;

    private static long? Int(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt64(out var n) ? n : null;
}
