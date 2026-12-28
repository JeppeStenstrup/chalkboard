using Chalkboard.Core.Common;
using Chalkboard.Core.Features;

namespace Chalkboard.Core.Sources;

/// <summary>
/// Describes an upstream data source used by the application and the feature flags it powers.
/// </summary>
public sealed record DataSourceEntry(
    string Id,
    SportKind Sport,
    string DatasetLabel,
    string Provider,
    string? ProviderUrl,
    string RefreshCadence,
    string Description,
    IReadOnlyList<string> RequiredAnyFeatureKeys,
    IReadOnlyList<string> DatasetKeys);

/// <summary>
/// Describes a derived metric, model, or original editorial feature authored inside the app.
/// </summary>
public sealed record MethodologyEntry(
    string Id,
    string Title,
    string Category,
    string Summary,
    IReadOnlyList<string> RequiredAnyFeatureKeys,
    bool NbaOnly = false);

/// <summary>
/// Central open-book catalog of upstream data providers and in-app methodology.
/// Visibility is filtered dynamically at runtime against active feature flags.
/// </summary>
public static class DataSourceCatalog
{
    public static IReadOnlyList<DataSourceEntry> Sources { get; } =
    [
        // --- NBA ---
        new(
            Id: "nba-games",
            Sport: SportKind.Nba,
            DatasetLabel: "Teams, Rosters, Schedules & Box Scores",
            Provider: "ESPN",
            ProviderUrl: "https://www.espn.com/nba/scoreboard",
            RefreshCadence: "Pre-game & nightly",
            Description: "NBA team rosters, full season schedule, final scores, and player game logs & season averages.",
            RequiredAnyFeatureKeys:
            [
                FeatureKeys.DailyGames,
                FeatureKeys.DailyGamePrep,
                FeatureKeys.AnalyticsTeams,
                FeatureKeys.AnalyticsPlayers,
                FeatureKeys.AnalyticsFunStats
            ],
            DatasetKeys: ["teams", "players", "schedule", "games", "player_season_stats", "player_game_logs"]),

        new(
            Id: "nba-injuries",
            Sport: SportKind.Nba,
            DatasetLabel: "NBA Injury Reports",
            Provider: "ESPN",
            ProviderUrl: "https://www.espn.com/nba/injuries",
            RefreshCadence: "Pre-game & nightly",
            Description: "Active player availability statuses (Out, Doubtful, Questionable, Day-to-Day) and injury notes used in Game Prep and team hubs.",
            RequiredAnyFeatureKeys:
            [
                FeatureKeys.DailyGames,
                FeatureKeys.DailyGamePrep,
                FeatureKeys.AnalyticsTeams
            ],
            DatasetKeys: ["injuries"]),

        new(
            Id: "nba-shots",
            Sport: SportKind.Nba,
            DatasetLabel: "NBA Shot Charts & Court Locations",
            Provider: "ESPN",
            ProviderUrl: "https://www.espn.com/nba/scoreboard",
            RefreshCadence: "Post-game & nightly",
            Description: "Shot coordinates, distances, zones, and make/miss outcomes extracted from game play-by-play and rendered on interactive half-court maps.",
            RequiredAnyFeatureKeys:
            [
                FeatureKeys.AnalyticsShots,
                FeatureKeys.AnalyticsTeams
            ],
            DatasetKeys: ["shots"]),

        new(
            Id: "nba-playtypes",
            Sport: SportKind.Nba,
            DatasetLabel: "Synergy Play-Type Profiles",
            Provider: "NBA.com Stats (Synergy)",
            ProviderUrl: "https://www.nba.com/stats/teams/isolation",
            RefreshCadence: "Nightly",
            Description: "Offensive and defensive play-type frequencies, points per possession (PPP), and percentiles across PnR, Isolation, Post-Up, Spot-Up, Transition, and more.",
            RequiredAnyFeatureKeys:
            [
                FeatureKeys.AnalyticsPlayTypes,
                FeatureKeys.DailyGamePrep,
                FeatureKeys.AnalyticsTeams
            ],
            DatasetKeys: ["play_types"]),

        new(
            Id: "nba-dna",
            Sport: SportKind.Nba,
            DatasetLabel: "Team Efficiency & Four-Factors Profiles",
            Provider: "ESPN (computed in-app)",
            ProviderUrl: "https://www.espn.com/nba/stats/team",
            RefreshCadence: "Post-game & nightly",
            Description: "Team ratings (OffRtg, DefRtg, NetRtg, Pace), Four Factors, and shot-zone profiles aggregated from game box scores and shot coordinates.",
            RequiredAnyFeatureKeys:
            [
                FeatureKeys.AnalyticsDnaEvolution,
                FeatureKeys.DailyGamePrep,
                FeatureKeys.AnalyticsTeams
            ],
            DatasetKeys: ["team_dna"]),

        new(
            Id: "nba-pbp",
            Sport: SportKind.Nba,
            DatasetLabel: "NBA Play-by-Play Logs",
            Provider: "ESPN",
            ProviderUrl: "https://www.espn.com/nba/scoreboard",
            RefreshCadence: "Post-game & nightly",
            Description: "Timestamped possession and event logs powering game flow charts, assist networks, clutch splits, and Film Study breakdowns.",
            RequiredAnyFeatureKeys:
            [
                FeatureKeys.AnalyticsFilmStudy,
                FeatureKeys.DailyGames,
                FeatureKeys.AnalyticsFunStats
            ],
            DatasetKeys: ["pbp"]),

        new(
            Id: "nba-highlights",
            Sport: SportKind.Nba,
            DatasetLabel: "NBA Game Highlights",
            Provider: "Official NBA YouTube",
            ProviderUrl: "https://www.youtube.com/@NBA",
            RefreshCadence: "Post-game & nightly",
            Description: "Links to official full-game highlight recaps matched to completed games.",
            RequiredAnyFeatureKeys:
            [
                FeatureKeys.DailyGames,
                FeatureKeys.AnalyticsFilmStudy
            ],
            DatasetKeys: ["highlights"]),

        // --- NHL ---
        new(
            Id: "nhl-games",
            Sport: SportKind.Nhl,
            DatasetLabel: "NHL Teams, Schedules, Box Scores & Standings",
            Provider: "NHL Public & Stats APIs",
            ProviderUrl: "https://www.nhl.com/stats",
            RefreshCadence: "Pre-game & nightly",
            Description: "Official NHL team info, season schedules, game logs, team summary/special-teams stats, and skater & goalie season totals.",
            RequiredAnyFeatureKeys:
            [
                FeatureKeys.DailyGames,
                FeatureKeys.DailyGamePrep,
                FeatureKeys.AnalyticsTeams,
                FeatureKeys.AnalyticsPlayers,
                FeatureKeys.AnalyticsFunStats,
                FeatureKeys.AnalyticsDnaEvolution
            ],
            DatasetKeys: ["teams", "players", "schedule", "nhl_team_stats", "skater_season_stats", "goalie_season_stats", "nhl_team_game_logs", "nhl_skater_game_logs", "nhl_goalie_game_logs"]),

        new(
            Id: "nhl-injuries",
            Sport: SportKind.Nhl,
            DatasetLabel: "NHL Injury Reports",
            Provider: "ESPN",
            ProviderUrl: "https://www.espn.com/nhl/injuries",
            RefreshCadence: "Pre-game & nightly",
            Description: "Active NHL player injury statuses and return timelines surfaced in Game Prep and team pages.",
            RequiredAnyFeatureKeys:
            [
                FeatureKeys.DailyGames,
                FeatureKeys.DailyGamePrep,
                FeatureKeys.AnalyticsTeams
            ],
            DatasetKeys: ["nhl_injuries"]),

        new(
            Id: "nhl-shots",
            Sport: SportKind.Nhl,
            DatasetLabel: "NHL Rink Shot Charts",
            Provider: "NHL Public API",
            ProviderUrl: "https://www.nhl.com/stats",
            RefreshCadence: "Nightly",
            Description: "Shot coordinates, shot types, strength states, and outcomes mapped onto interactive ice-rink visualizations.",
            RequiredAnyFeatureKeys:
            [
                FeatureKeys.AnalyticsShots,
                FeatureKeys.AnalyticsPlayTypes,
                FeatureKeys.AnalyticsTeams
            ],
            DatasetKeys: ["nhl_shots"]),

        new(
            Id: "nhl-pbp",
            Sport: SportKind.Nhl,
            DatasetLabel: "NHL Play-by-Play, Shifts & 10 FPS Goal Replays",
            Provider: "NHL Public & Stats APIs",
            ProviderUrl: "https://www.nhl.com/scores",
            RefreshCadence: "Post-game & nightly",
            Description: "Event logs, line shift charts, and tracking frames used for rink film study and animated goal replays.",
            RequiredAnyFeatureKeys:
            [
                FeatureKeys.AnalyticsFilmStudy,
                FeatureKeys.DailyGames
            ],
            DatasetKeys: ["nhl_pbp", "nhl_shifts", "nhl_replays"]),

        new(
            Id: "nhl-highlights",
            Sport: SportKind.Nhl,
            DatasetLabel: "NHL Game Highlights",
            Provider: "Official NHL YouTube & NHL.com",
            ProviderUrl: "https://www.youtube.com/@NHL",
            RefreshCadence: "Post-game & nightly",
            Description: "Links to official game recap videos matched to completed matchups.",
            RequiredAnyFeatureKeys:
            [
                FeatureKeys.DailyGames,
                FeatureKeys.AnalyticsFilmStudy
            ],
            DatasetKeys: ["nhl_highlights"])
    ];

    public static IReadOnlyList<MethodologyEntry> Methodologies { get; } =
    [
        new(
            Id: "methodology-dna",
            Title: "Team DNA & Style Fingerprints",
            Category: "Derived Model",
            Summary: "Computed in-app from official team efficiency, pace, shot distribution, and play-type or special-teams profiles. Historical DNA snapshots are recorded over the season so you can track how a team's identity drifts over time.",
            RequiredAnyFeatureKeys: [FeatureKeys.AnalyticsDnaEvolution, FeatureKeys.DailyGamePrep, FeatureKeys.AnalyticsTeams]),

        new(
            Id: "methodology-predictions",
            Title: "Pre-Game Predictions & Accuracy Ledger",
            Category: "Derived Model",
            Summary: "Matchup win probabilities and projected edges are generated from Team DNA ratings, recent form, rest/schedule context, and active injury availability, then locked before tip-off/puck-drop and graded against final results in the Prediction Ledger.",
            RequiredAnyFeatureKeys: [FeatureKeys.AnalyticsDnaEvolution, FeatureKeys.DailyGamePrep]),

        new(
            Id: "methodology-fun-stats",
            Title: "Fun Stats Lab & Specialty Splits",
            Category: "Derived Metrics",
            Summary: "Specialty leaderboards (such as clutch impact, consistency, hot-hand streaks, and efficiency splits) are aggregated directly from synced game logs and play-by-play events.",
            RequiredAnyFeatureKeys: [FeatureKeys.AnalyticsFunStats]),

        new(
            Id: "methodology-study",
            Title: "Playbook Diagrams & Spaced-Repetition Quizzes",
            Category: "Original Content",
            Summary: "Half-court offensive actions, defensive coverage toggles, and quiz questions are original study material curated for active basketball film and scheme recognition.",
            RequiredAnyFeatureKeys: [FeatureKeys.StudyPlaybook, FeatureKeys.StudyQuizzes],
            NbaOnly: true)
    ];
}
