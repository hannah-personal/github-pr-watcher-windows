using System.Text.RegularExpressions;
using System.Web;

namespace PrTray;

public readonly record struct ParsedView(string Query, string BrowserUrl);

// Handles the conversion of the URL into the right query for the Github Search API
public static class QueryParser
{
    private static readonly Regex ScopeQualifier = new(@"(^|\s)(repo|org|user):", RegexOptions.IgnoreCase);

    private static readonly Regex PullRequestQualifier = new(@"(^|\s)(is|type):(pr|pull-request)(\s|$)", RegexOptions.IgnoreCase);

    private static readonly Regex Whitespace = new(@"\s+");

    public static ParsedView Parse(string? input)
    {
        var text = (input ?? "").Trim();

        if (TryParseUrl(text, out var queryFromUrl, out var url))
            return new ParsedView(Normalize(queryFromUrl), url);

        // A raw query: send the user to github.com/pulls with that query
        var query = Normalize(text);
        return new ParsedView(query, "https://github.com/pulls?q=" + Uri.EscapeDataString(query));
    }

    private static bool TryParseUrl(string text, out string query, out string browserUrl)
    {
        query = browserUrl = "";
        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri) || (uri.Scheme != "https" && uri.Scheme != "http"))
            return false;

        browserUrl = uri.ToString();
        string? q = HttpUtility.ParseQueryString(uri.Query)["q"];
        query = q ?? "";

        var segments = uri.AbsolutePath.Trim('/').Split('/');
        bool isRepoPullsPage = segments.Length >= 3 && segments[2].Equals("pulls", StringComparison.OrdinalIgnoreCase);
        if (isRepoPullsPage && !ScopeQualifier.IsMatch(query))
            query = $"repo:{segments[0]}/{segments[1]} " + (q ?? "is:open");

        return true;
    }
    
    private static string Normalize(string query)
    {
        query = Whitespace.Replace(query, " ").Trim();
        if (query.Length == 0)
            query = Settings.DefaultQuery;
        if (!PullRequestQualifier.IsMatch(query))
            query = "is:pr " + query;
        return query;
    }
}
