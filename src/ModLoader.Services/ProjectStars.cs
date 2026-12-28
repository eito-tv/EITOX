using System.Net;
using System.Text.Json;

namespace ModLoader.Services;

public enum StarsAnswer
{
    /// <summary>No internet, GitHub is busy or it answered something else.</summary>
    Unknown,

    /// <summary>Only the team can open the project: nobody else can see its page nor its stars.</summary>
    NotPublic,

    Known,
}

/// <summary>
/// How many people gave a star to EITOX on GitHub. It is asked without an account and says nothing about the player: the
/// same page anybody can open.
/// </summary>
public sealed record ProjectStars(StarsAnswer Answer, int Count)
{
    public const string Project = "eito-tv/EITOX";
    public const string PageUrl = "https://github.com/" + Project;

    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);
    private static readonly ProjectStars Unknown = new(StarsAnswer.Unknown, 0);

    public static async Task<ProjectStars> CountAsync(HttpClient http, string project, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(http);
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(Patience);
        try
        {
            using var response = await http.GetAsync(new Uri($"https://api.github.com/repos/{project}"), limit.Token).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return new ProjectStars(StarsAnswer.NotPublic, 0); // the same answer for a private project and for one that does not exist
            }

            if (!response.IsSuccessStatusCode)
            {
                return Unknown;
            }

            using var page = JsonDocument.Parse(await response.Content.ReadAsStringAsync(limit.Token).ConfigureAwait(false));
            return page.RootElement.ValueKind == JsonValueKind.Object && page.RootElement.TryGetProperty("stargazers_count", out var stars)
                && stars.ValueKind == JsonValueKind.Number && stars.TryGetInt32(out var count) && count >= 0
                ? new ProjectStars(StarsAnswer.Known, count)
                : Unknown;
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException || (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            return Unknown;
        }
    }
}
