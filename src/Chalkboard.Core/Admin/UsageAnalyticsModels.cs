namespace Chalkboard.Core.Admin;

public static class UsageTrafficClass
{
    public const string Human = "human";
    public const string SocialUnfurl = "social_unfurl";
    public const string Crawler = "crawler";
}

public static class UsageEventTypes
{
    public const string PageView = "page_view";
    public const string GameView = "game_view";
    public const string SportSwitch = "sport_switch";
    public const string CardDownload = "card_download";
    public const string RedditCopy = "reddit_copy";
    public const string CsvExport = "csv_export";
    public const string DigestExport = "digest_export";
    public const string FilmStudyOpen = "film_study_open";
    public const string HighlightClick = "highlight_click";
    public const string SocialUnfurl = "social_unfurl";

    public static bool IsShareOrExportAction(string? eventType) =>
        string.Equals(eventType, CardDownload, StringComparison.OrdinalIgnoreCase)
        || string.Equals(eventType, RedditCopy, StringComparison.OrdinalIgnoreCase)
        || string.Equals(eventType, CsvExport, StringComparison.OrdinalIgnoreCase)
        || string.Equals(eventType, DigestExport, StringComparison.OrdinalIgnoreCase);

    public static string DisplayLabel(string? eventType) => eventType?.ToLowerInvariant() switch
    {
        PageView => "Page Views",
        GameView => "Game Views",
        SportSwitch => "Sport Switches",
        CardDownload => "Card Downloads",
        RedditCopy => "Reddit Markdown Copies",
        CsvExport => "CSV Exports",
        DigestExport => "Fun Stats Digests",
        FilmStudyOpen => "Film Study Opens",
        HighlightClick => "Highlight Clicks",
        SocialUnfurl => "Social Link Unfurls",
        _ => string.IsNullOrWhiteSpace(eventType) ? "Other" : eventType
    };
}

public static class UsageRollupDimensions
{
    public const string Summary = "summary";
    public const string Sport = "sport";
    public const string Route = "route";
    public const string Referrer = "referrer";
    public const string EventType = "event_type";
    public const string Game = "game";
}

public sealed record UsageEventInput(
    DateTime OccurredUtc,
    string EventType,
    string TrafficClass,
    string Sport,
    string RouteTemplate,
    string? TargetKey,
    string? TargetLabel,
    string ReferrerHost,
    string VisitorHash,
    bool IsReturning,
    string? UserAgentFamily);

public sealed record UsageDailyPoint(
    string DayUtc,
    int UniqueVisitors,
    int ReturningVisitors,
    int PageViews,
    int GameViews,
    int Actions,
    int SocialUnfurls);

public sealed record UsageDimensionRow(
    string Key,
    string Label,
    int Count,
    int UniqueVisitors);

public sealed record UsageDashboardDto(
    int WindowDays,
    int UniqueVisitors,
    int ReturningVisitors,
    double ReturningPct,
    int TotalPageViews,
    int GameViews,
    int ShareAndExportActions,
    int SocialUnfurls,
    int NbaViews,
    int NhlViews,
    double ShareConversionPct,
    int RawEventCount,
    DateTime? OldestRawEventUtc,
    DateTime? LastRollupUtc,
    IReadOnlyList<UsageDailyPoint> DailySeries,
    IReadOnlyList<UsageDimensionRow> TopReferrers,
    IReadOnlyList<UsageDimensionRow> TopRoutes,
    IReadOnlyList<UsageDimensionRow> TopGames,
    IReadOnlyList<UsageDimensionRow> EventBreakdown);

public sealed record UsageRollupResultDto(
    int DaysRolledUp,
    int RawEventsPruned);

public static class UsageClassifier
{
    private static readonly (string Token, string Family)[] SocialUnfurlTokens =
    [
        ("Discordbot", "Discord"),
        ("Twitterbot", "X / Twitter"),
        ("Slackbot", "Slack"),
        ("facebookexternalhit", "Facebook"),
        ("Facebot", "Facebook"),
        ("Bluesky", "Bluesky"),
        ("bsky", "Bluesky"),
        ("Redditbot", "Reddit"),
        ("WhatsApp", "WhatsApp"),
        ("TelegramBot", "Telegram"),
        ("LinkedInBot", "LinkedIn"),
        ("Embedly", "Embedly"),
        ("Applebot", "Apple")
    ];

    private static readonly (string Token, string Family)[] CrawlerTokens =
    [
        ("Googlebot", "Googlebot"),
        ("bingbot", "Bingbot"),
        ("Baiduspider", "Baidu"),
        ("YandexBot", "Yandex"),
        ("DuckDuckBot", "DuckDuckGo"),
        ("AhrefsBot", "Ahrefs"),
        ("SemrushBot", "Semrush"),
        ("MJ12bot", "Majestic"),
        ("Bytespider", "Bytespider"),
        ("GPTBot", "GPTBot"),
        ("ClaudeBot", "ClaudeBot"),
        ("curl/", "curl"),
        ("Wget/", "wget"),
        ("python-requests", "Python"),
        ("Go-http-client", "Go HTTP"),
        ("axios/", "axios"),
        ("HeadlessChrome", "Headless"),
        ("spider", "Crawler"),
        ("crawl", "Crawler"),
        ("bot", "Bot")
    ];

    private static readonly string[] IgnoredPrefixes =
    [
        "/_blazor",
        "/_framework",
        "/_content",
        "/health",
        "/alive",
        "/admin",
        "/login",
        "/register",
        "/auth",
        "/changelog/ack",
        "/preferences",
        "/favicon",
        "/lib/",
        "/css/",
        "/js/",
        "/api/ingest",
        "/api/admin"
    ];

    private static readonly string[] StaticExtensions =
    [
        ".css", ".js", ".svg", ".png", ".jpg", ".jpeg", ".webp",
        ".gif", ".ico", ".woff", ".woff2", ".ttf", ".eot", ".map", ".json", ".txt", ".xml"
    ];

    public static (string TrafficClass, string? Family) ClassifyUserAgent(string? userAgent)
    {
        if (string.IsNullOrWhiteSpace(userAgent))
            return (UsageTrafficClass.Crawler, "Empty UA");

        foreach (var (token, family) in SocialUnfurlTokens)
        {
            if (userAgent.Contains(token, StringComparison.OrdinalIgnoreCase))
                return (UsageTrafficClass.SocialUnfurl, family);
        }

        foreach (var (token, family) in CrawlerTokens)
        {
            if (userAgent.Contains(token, StringComparison.OrdinalIgnoreCase))
                return (UsageTrafficClass.Crawler, family);
        }

        if (userAgent.Contains("Edg/", StringComparison.OrdinalIgnoreCase))
            return (UsageTrafficClass.Human, "Edge");
        if (userAgent.Contains("Firefox/", StringComparison.OrdinalIgnoreCase))
            return (UsageTrafficClass.Human, "Firefox");
        if (userAgent.Contains("Mobile", StringComparison.OrdinalIgnoreCase)
            || userAgent.Contains("Android", StringComparison.OrdinalIgnoreCase)
            || userAgent.Contains("iPhone", StringComparison.OrdinalIgnoreCase)
            || userAgent.Contains("iPad", StringComparison.OrdinalIgnoreCase))
            return (UsageTrafficClass.Human, "Mobile");
        if (userAgent.Contains("Chrome/", StringComparison.OrdinalIgnoreCase))
            return (UsageTrafficClass.Human, "Chrome");
        if (userAgent.Contains("Safari/", StringComparison.OrdinalIgnoreCase))
            return (UsageTrafficClass.Human, "Safari");

        return (UsageTrafficClass.Human, "Other");
    }

    public static string NormalizeReferrerHost(string? refererHeader, string? requestHost)
    {
        if (string.IsNullOrWhiteSpace(refererHeader))
            return "direct";

        if (!Uri.TryCreate(refererHeader.Trim(), UriKind.Absolute, out var uri) || string.IsNullOrWhiteSpace(uri.Host))
            return "direct";

        var host = uri.Host.Trim().ToLowerInvariant();
        if (!string.IsNullOrWhiteSpace(requestHost))
        {
            var selfHost = requestHost.Trim().ToLowerInvariant();
            var colonIdx = selfHost.IndexOf(':');
            if (colonIdx > 0)
                selfHost = selfHost[..colonIdx];

            if (string.Equals(host, selfHost, StringComparison.OrdinalIgnoreCase))
                return "direct";
        }

        if (host.StartsWith("www.", StringComparison.Ordinal))
            host = host[4..];
        else if (host.StartsWith("m.", StringComparison.Ordinal))
            host = host[2..];
        else if (host.StartsWith("old.", StringComparison.Ordinal))
            host = host[4..];
        else if (host.StartsWith("out.", StringComparison.Ordinal))
            host = host[4..];

        return host switch
        {
            "t.co" => "x.com",
            "l.instagram.com" => "instagram.com",
            "lm.facebook.com" or "l.facebook.com" => "facebook.com",
            "l.messenger.com" => "messenger.com",
            "go.bsky.app" => "bsky.app",
            _ => host.Length > 120 ? host[..120] : host
        };
    }

    public static bool ShouldIgnorePath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return false;

        var clean = StripQueryAndFragment(path).ToLowerInvariant();
        if (!clean.StartsWith('/'))
            clean = "/" + clean;

        if (clean.StartsWith("/api/stats/export", StringComparison.Ordinal)
            || clean.StartsWith("/api/fun-stats/digest", StringComparison.Ordinal)
            || clean.StartsWith("/api/cards", StringComparison.Ordinal))
        {
            return false;
        }

        foreach (var prefix in IgnoredPrefixes)
        {
            if (clean.Equals(prefix, StringComparison.Ordinal)
                || clean.StartsWith(prefix + "/", StringComparison.Ordinal)
                || (prefix.EndsWith('/') && clean.StartsWith(prefix, StringComparison.Ordinal)))
            {
                return true;
            }
        }

        foreach (var ext in StaticExtensions)
        {
            if (clean.EndsWith(ext, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    public static string NormalizeRouteTemplate(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return "/";

        var clean = StripQueryAndFragment(path).Trim().ToLowerInvariant();
        if (!clean.StartsWith('/'))
            clean = "/" + clean;

        if (clean.Length > 1)
            clean = clean.TrimEnd('/');

        if (clean == "/" || clean == "/today" || clean == "/games")
            return "/";

        if (clean.StartsWith("/game/", StringComparison.Ordinal)
            || clean.StartsWith("/games/", StringComparison.Ordinal))
            return "/game/{id}";

        if (clean == "/teams/all" || clean.StartsWith("/teams/all/", StringComparison.Ordinal)
            || clean == "/stats/all" || clean.StartsWith("/stats/all/", StringComparison.Ordinal))
            return "/teams/all";

        if (clean == "/teams" || clean == "/stats")
            return "/teams";

        if (clean.StartsWith("/teams/", StringComparison.Ordinal)
            || clean.StartsWith("/stats/", StringComparison.Ordinal))
            return "/teams/{team}";

        if (clean == "/film-study")
            return "/film-study";

        if (clean.StartsWith("/film-study/", StringComparison.Ordinal))
            return "/film-study/{id}";

        if (clean == "/fun-stats" || clean.StartsWith("/fun-stats/", StringComparison.Ordinal))
            return "/fun-stats";

        if (clean == "/quizzes" || clean.StartsWith("/quizzes/", StringComparison.Ordinal))
            return "/quizzes";

        if (clean.StartsWith("/api/cards", StringComparison.Ordinal))
            return "/api/cards";

        if (clean.StartsWith("/api/stats/export", StringComparison.Ordinal))
            return "/api/stats/export.csv";

        if (clean.StartsWith("/api/fun-stats/digest", StringComparison.Ordinal))
            return "/api/fun-stats/digest.md";

        return clean.Length > 120 ? clean[..120] : clean;
    }

    private static string StripQueryAndFragment(string path)
    {
        var idx = path.IndexOfAny(['?', '#']);
        return idx >= 0 ? path[..idx] : path;
    }
}
