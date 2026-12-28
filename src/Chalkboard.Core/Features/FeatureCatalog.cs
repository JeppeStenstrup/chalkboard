namespace Chalkboard.Core.Features;

/// <summary>
/// Canonical feature group and feature flag keys controlled by administrators.
/// </summary>
public static class FeatureKeys
{
    public const string GroupSports = "sports";
    public const string GroupDaily = "daily";
    public const string GroupAnalytics = "analytics";
    public const string GroupStudy = "study";

    public const string SportNhl = "sports.nhl";

    public const string DailyGames = "daily.games";
    public const string DailyGamePrep = "daily.game-prep";

    public const string AnalyticsTeams = "analytics.teams";
    public const string AnalyticsDnaEvolution = "analytics.dna-evolution";
    public const string AnalyticsPlayers = "analytics.players";
    public const string AnalyticsShots = "analytics.shots";
    public const string AnalyticsFunStats = "analytics.fun-stats";
    public const string AnalyticsPlayTypes = "analytics.play-types";
    public const string AnalyticsFilmStudy = "analytics.film-study";

    public const string StudyPlaybook = "study.playbook";
    public const string StudyQuizzes = "study.quizzes";
}

public sealed record FeatureGroupDefinition(
    string Key,
    string Label,
    string Description,
    int SortOrder);

public sealed record FeatureDefinition(
    string Key,
    string GroupKey,
    string Label,
    string Description,
    string DefaultHref,
    int SortOrder,
    bool NbaOnly = false,
    bool DefaultEnabled = true);

public sealed record FeatureFlagAdminRow(
    string Key,
    string Label,
    string Description,
    string DefaultHref,
    bool RawEnabled,
    bool EffectiveEnabled,
    bool MutedByGroup,
    DateTime? UpdatedUtc,
    string? UpdatedByUsername);

public sealed record FeatureGroupAdminDto(
    string GroupKey,
    string Label,
    string Description,
    bool IsEnabled,
    DateTime? UpdatedUtc,
    string? UpdatedByUsername,
    IReadOnlyList<FeatureFlagAdminRow> Features);

/// <summary>
/// Central catalog of feature groups, individual features, and route-to-feature mapping.
/// </summary>
public static class FeatureCatalog
{
    public static IReadOnlyList<FeatureGroupDefinition> Groups { get; } =
    [
        new(FeatureKeys.GroupSports, "Sports", "Control which leagues are visible to normal users.", 0),
        new(FeatureKeys.GroupDaily, "Games", "Daily slate, matchup previews, and game-day prep.", 1),
        new(FeatureKeys.GroupAnalytics, "Intelligence", "Team DNA, audited prediction ledger, shot charts, fun stats, and film study.", 2),
        new(FeatureKeys.GroupStudy, "Study", "Interactive Playbook Sandbox and spaced-repetition Play Quizzes.", 3)
    ];

    public static IReadOnlyList<FeatureDefinition> Features { get; } =
    [
        new(FeatureKeys.SportNhl, FeatureKeys.GroupSports, "NHL Hockey", "Enable NHL switcher, stats, DNA, shot charts, fun stats, and 10 FPS replays for normal users.", "/", 1, DefaultEnabled: false),

        new(FeatureKeys.DailyGames, FeatureKeys.GroupDaily, "Games", "Daily slate, season archive, and game recaps.", "/", 1),
        new(FeatureKeys.DailyGamePrep, FeatureKeys.GroupDaily, "Game Prep", "Pre-game scouting, injuries, and matchup prep.", "/game-prep", 2),

        new(FeatureKeys.AnalyticsTeams, FeatureKeys.GroupAnalytics, "Teams", "Team standings, hubs, and league comparisons.", "/teams", 1),
        new(FeatureKeys.AnalyticsDnaEvolution, FeatureKeys.GroupAnalytics, "DNA Evolution & Ledger", "Season DNA drift and prediction accuracy ledger.", "/dna-evolution", 2),
        new(FeatureKeys.AnalyticsPlayers, FeatureKeys.GroupAnalytics, "Players / Skaters & Goalies", "League-wide player stat explorer and CSV exports.", "/teams/all", 3),
        new(FeatureKeys.AnalyticsShots, FeatureKeys.GroupAnalytics, "Shot Charts", "Court and rink shot maps.", "/shots", 4),
        new(FeatureKeys.AnalyticsFunStats, FeatureKeys.GroupAnalytics, "Fun Stats Lab", "Clutch, consistency, and specialty stat leaderboards.", "/fun-stats", 5),
        new(FeatureKeys.AnalyticsPlayTypes, FeatureKeys.GroupAnalytics, "Play-Types / Shot Profile", "NBA Synergy play-type pairing and NHL strength & shot-profile explorer.", "/play-types", 6),
        new(FeatureKeys.AnalyticsFilmStudy, FeatureKeys.GroupAnalytics, "Film Study & Replays", "Play-by-play breakdown, possession tagging, and goal replays.", "/film-study", 7),

        new(FeatureKeys.StudyPlaybook, FeatureKeys.GroupStudy, "Playbook Sandbox", "Interactive half-court play diagrams and coverage toggles.", "/playbook", 1, NbaOnly: true, DefaultEnabled: false),
        new(FeatureKeys.StudyQuizzes, FeatureKeys.GroupStudy, "Play Quizzes", "Spaced-repetition play recognition and read quizzes.", "/quizzes", 2, NbaOnly: true, DefaultEnabled: false)
    ];

    private static readonly Dictionary<string, FeatureGroupDefinition> GroupsByKey =
        Groups.ToDictionary(g => g.Key, StringComparer.OrdinalIgnoreCase);

    private static readonly Dictionary<string, FeatureDefinition> FeaturesByKey =
        Features.ToDictionary(f => f.Key, StringComparer.OrdinalIgnoreCase);

    public static IReadOnlyList<string> AllKeys { get; } =
        [.. Groups.Select(g => g.Key), .. Features.Select(f => f.Key)];

    public static bool IsValidKey(string key) =>
        !string.IsNullOrWhiteSpace(key)
        && (GroupsByKey.ContainsKey(key) || FeaturesByKey.ContainsKey(key));

    public static bool TryGetGroup(string key, out FeatureGroupDefinition? group) =>
        GroupsByKey.TryGetValue(key, out group);

    public static bool TryGetFeature(string key, out FeatureDefinition? feature) =>
        FeaturesByKey.TryGetValue(key, out feature);

    public static IReadOnlyList<FeatureDefinition> GetFeaturesInGroup(string groupKey) =>
        Features
            .Where(f => string.Equals(f.GroupKey, groupKey, StringComparison.OrdinalIgnoreCase))
            .OrderBy(f => f.SortOrder)
            .ToList();

    /// <summary>
    /// Maps a relative Blazor route path to the feature key(s) that authorize it.
    /// Returns an empty list for core/system routes or unknown paths.
    /// </summary>
    public static IReadOnlyList<string> ResolveFeatureKeysForPath(string? relativePath)
    {
        var path = NormalizePath(relativePath);

        if (IsSystemRoute(path))
            return [];

        if (path.Length == 0
            || path == "today"
            || path == "games"
            || path.StartsWith("games/", StringComparison.Ordinal)
            || path.StartsWith("game/", StringComparison.Ordinal))
        {
            return [FeatureKeys.DailyGames];
        }

        if (path == "game-prep" || path.StartsWith("game-prep/", StringComparison.Ordinal))
            return [FeatureKeys.DailyGamePrep];

        if (path == "teams" || path == "stats")
            return [FeatureKeys.AnalyticsTeams];

        if (path == "teams/all"
            || path.StartsWith("teams/all/", StringComparison.Ordinal)
            || path == "stats/all"
            || path.StartsWith("stats/all/", StringComparison.Ordinal))
        {
            return [FeatureKeys.AnalyticsPlayers];
        }

        if (path.StartsWith("teams/", StringComparison.Ordinal)
            || path.StartsWith("stats/", StringComparison.Ordinal))
        {
            return [FeatureKeys.AnalyticsTeams, FeatureKeys.AnalyticsPlayers];
        }

        if (path == "dna-evolution" || path.StartsWith("dna-evolution/", StringComparison.Ordinal))
            return [FeatureKeys.AnalyticsDnaEvolution];

        if (path == "shots" || path.StartsWith("shots/", StringComparison.Ordinal))
            return [FeatureKeys.AnalyticsShots];

        if (path == "fun-stats" || path.StartsWith("fun-stats/", StringComparison.Ordinal))
            return [FeatureKeys.AnalyticsFunStats];

        if (path == "play-types" || path.StartsWith("play-types/", StringComparison.Ordinal))
            return [FeatureKeys.AnalyticsPlayTypes];

        if (path == "film-study" || path.StartsWith("film-study/", StringComparison.Ordinal))
            return [FeatureKeys.AnalyticsFilmStudy];

        if (path == "playbook" || path.StartsWith("playbook/", StringComparison.Ordinal))
            return [FeatureKeys.StudyPlaybook];

        if (path == "quizzes" || path.StartsWith("quizzes/", StringComparison.Ordinal))
            return [FeatureKeys.StudyQuizzes];

        return [];
    }

    private static string NormalizePath(string? relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath))
            return string.Empty;

        var trimmed = relativePath.Trim();
        var queryIdx = trimmed.IndexOfAny(['?', '#']);
        if (queryIdx >= 0)
            trimmed = trimmed[..queryIdx];

        return trimmed.Trim('/').ToLowerInvariant();
    }

    private static bool IsSystemRoute(string path) =>
        path == "settings" || path.StartsWith("settings/", StringComparison.Ordinal)
        || path == "admin" || path.StartsWith("admin/", StringComparison.Ordinal)
        || path == "changelog" || path.StartsWith("changelog/", StringComparison.Ordinal)
        || path == "sources" || path.StartsWith("sources/", StringComparison.Ordinal)
        || path == "login" || path.StartsWith("login/", StringComparison.Ordinal)
        || path == "register" || path.StartsWith("register/", StringComparison.Ordinal)
        || path == "not-found" || path.StartsWith("not-found/", StringComparison.Ordinal)
        || path == "error" || path.StartsWith("error/", StringComparison.Ordinal);
}
