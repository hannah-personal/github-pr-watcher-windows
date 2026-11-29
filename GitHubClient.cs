using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace PrTray;

public sealed class GitHubException(string message, DateTimeOffset? retryAfter = null) : Exception(message)
{
    public DateTimeOffset? RetryAfter { get; } = retryAfter;
}

// Wrapper for the Github PR Search API
public sealed class GitHubClient : IDisposable
{
    private const string SearchIssuesUrl = "https://api.github.com/search/issues";

    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(20) };

    public GitHubClient()
    {
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("PrTray/1.0");
        _http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        _http.DefaultRequestHeaders.Add("X-GitHub-Api-Version", "2022-11-28");
    }

    public async Task<int> CountSearchResultsAsync(string query, string token, CancellationToken ct = default)
    {
        var url = $"{SearchIssuesUrl}?per_page=1&q={Uri.EscapeDataString(query)}";
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var response = await _http.SendAsync(request, ct);
        var body = await response.Content.ReadAsStringAsync(ct);

        if (!response.IsSuccessStatusCode)
            throw CreateError(response, body);

        using var json = JsonDocument.Parse(body);
        return json.RootElement.GetProperty("total_count").GetInt32();
    }

    private static GitHubException CreateError(HttpResponseMessage response, string body)
    {
        string apiMessage = ReadErrorMessage(body) ?? response.ReasonPhrase ?? "error";

        switch (response.StatusCode)
        {
            case HttpStatusCode.Unauthorized:
                return new GitHubException("Bad or expired token");

            case HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests:
                // GitHub uses 403 for both rate limits and missing permissions, so we tell them apart by content
                var retryAfter = ReadRetryAfter(response);
                bool isRateLimit = retryAfter != null || apiMessage.Contains("rate limit", StringComparison.OrdinalIgnoreCase);
                return isRateLimit
                    ? new GitHubException("Rate limited", retryAfter ?? DateTimeOffset.Now.AddMinutes(1))
                    : new GitHubException("Forbidden: " + apiMessage);

            case HttpStatusCode.UnprocessableEntity:
                return new GitHubException("Invalid query: " + apiMessage);

            default:
                return new GitHubException($"HTTP {(int)response.StatusCode}: {apiMessage}");
        }
    }

    private static string? ReadErrorMessage(string body)
    {
        try
        {
            using var json = JsonDocument.Parse(body);
            return json.RootElement.TryGetProperty("message", out var message) ? message.GetString() : null;
        }
        catch
        {
            return null;
        }
    }

    private static DateTimeOffset? ReadRetryAfter(HttpResponseMessage response)
    {
        if (response.Headers.RetryAfter?.Delta is { } delay)
            return DateTimeOffset.Now + delay;

        bool quotaExhausted = response.Headers.TryGetValues("x-ratelimit-remaining", out var remaining)
            && remaining.FirstOrDefault() == "0";
        if (quotaExhausted
            && response.Headers.TryGetValues("x-ratelimit-reset", out var reset)
            && long.TryParse(reset.FirstOrDefault(), out var resetEpochSeconds))
        {
            return DateTimeOffset.FromUnixTimeSeconds(resetEpochSeconds).ToLocalTime();
        }

        return null;
    }

    public void Dispose() => _http.Dispose();
}
