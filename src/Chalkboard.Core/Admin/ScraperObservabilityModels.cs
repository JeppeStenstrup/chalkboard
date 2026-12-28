using Chalkboard.Core.Common;

namespace Chalkboard.Core.Admin;

public sealed record PlannedScrapeWaveDto(
    DateTime ScheduledUtc,
    string TriggerType,
    string Label,
    IReadOnlyList<string> Jobs,
    int GameCount,
    bool UsesProxy);

public sealed record ScraperRunDto(
    long Id,
    string Sport,
    string TriggerType,
    string Jobs,
    string Status,
    bool UsedProxy,
    DateTime StartedUtc,
    DateTime? FinishedUtc,
    double? DurationSeconds,
    int FilesIngested,
    int RecordsUpserted,
    string? ErrorMessage,
    string? LogTail);

public sealed record ScraperScheduleStatusDto(
    string Sport,
    bool IsAutoSchedulePaused,
    bool IsRunning,
    string? CurrentJobLabel,
    DateTime? LastHeartbeatUtc,
    DateTime? LastSuccessUtc,
    DateTime? LastErrorUtc,
    string? LastErrorMessage,
    DateTime? NextRunUtc,
    string? NextRunLabel,
    string? NextRunJobs,
    IReadOnlyList<PlannedScrapeWaveDto> UpcomingWaves,
    DateTime UpdatedUtc);

public sealed record DatabaseHealthCountsDto(
    int NbaTeams,
    int NbaGames,
    int NbaPlayerGameLogs,
    int NbaShots,
    int NbaTeamDnaStats,
    int NhlTeams,
    int NhlGames,
    int NhlPlayerGameLogs,
    int NhlShots,
    int NhlGoalReplays,
    int PredictionSnapshots);

public sealed record AdminObservabilityDashboardDto(
    bool NbaProxyConfigured,
    bool AutoSchedulerEnabled,
    ScraperScheduleStatusDto NbaStatus,
    ScraperScheduleStatusDto NhlStatus,
    IReadOnlyList<ScraperRunDto> RecentRuns,
    DatabaseHealthCountsDto DbCounts,
    AppBuildInfo BuildInfo,
    DateTime GeneratedUtc);

/// <summary>
/// Pure-domain dynamic scheduler that turns UTC game start times into coalesced
/// pre-game injury pulls, post-game finish waves, and a single nightly full sync.
/// </summary>
public static class DynamicSchedulePlanner
{
    public static readonly IReadOnlyList<string> NbaPartialJobs = ["schedule", "pbp", "player_stats", "injuries", "highlights"];
    public static readonly IReadOnlyList<string> NbaInjuryJobs = ["injuries", "schedule"];
    public static readonly IReadOnlyList<string> NbaHighlightJobs = ["highlights"];
    public static readonly IReadOnlyList<string> NhlPartialJobs = ["schedule", "pbp", "player_stats", "team_stats", "injuries", "highlights"];
    public static readonly IReadOnlyList<string> NhlInjuryJobs = ["injuries", "schedule"];
    public static readonly IReadOnlyList<string> NhlHighlightJobs = ["highlights"];

    /// <summary>
    /// Computes upcoming scrape waves for a sport given scheduled/active game start times (UTC).
    /// </summary>
    public static IReadOnlyList<PlannedScrapeWaveDto> PlanWaves(
        string sport,
        IReadOnlyList<DateTime> gameStartTimesUtc,
        DateTime nowUtc,
        DateTime? lastFullRunUtc,
        bool proxyConfigured)
    {
        var isNba = string.Equals(sport, "NBA", StringComparison.OrdinalIgnoreCase);
        var waves = new List<PlannedScrapeWaveDto>();

        var relevantStarts = gameStartTimesUtc
            .Select(t => DateTime.SpecifyKind(t, DateTimeKind.Utc))
            .Where(t => t >= nowUtc.AddHours(-5) && t <= nowUtc.AddHours(24))
            .OrderBy(t => t)
            .ToList();

        if (relevantStarts.Count == 0)
        {
            // Off-day: schedule one morning refresh if we haven't run a full sync in the last 20 hours.
            if (!lastFullRunUtc.HasValue || (nowUtc - lastFullRunUtc.Value) >= TimeSpan.FromHours(20))
            {
                var nextMorning = new DateTime(nowUtc.Year, nowUtc.Month, nowUtc.Day, 7, 0, 0, DateTimeKind.Utc);
                if (nextMorning <= nowUtc)
                    nextMorning = nextMorning.AddDays(1);

                waves.Add(new PlannedScrapeWaveDto(
                    ScheduledUtc: nextMorning,
                    TriggerType: "NightlyFull",
                    Label: "Off-day Full Sync",
                    Jobs: ["all"],
                    GameCount: 0,
                    UsesProxy: isNba && proxyConfigured));
            }
            return waves;
        }

        // 1. Pre-game injury refresh (90 min before first tip-off / puck-drop)
        var firstStart = relevantStarts[0];
        var preGameUtc = firstStart.AddMinutes(-90);
        if (preGameUtc > nowUtc.AddMinutes(-10))
        {
            waves.Add(new PlannedScrapeWaveDto(
                ScheduledUtc: preGameUtc < nowUtc ? nowUtc : preGameUtc,
                TriggerType: "PreGameInjuries",
                Label: $"Pre-Game Injuries ({relevantStarts.Count} games)",
                Jobs: isNba ? NbaInjuryJobs : NhlInjuryJobs,
                GameCount: relevantStarts.Count,
                UsesProxy: false));
        }

        // 2. Coalesced post-game partial waves (estimate ready = start + 2h45m, cluster within 40 min)
        var estimatedReady = relevantStarts.Select(s => s.AddMinutes(165)).ToList();
        var clusters = new List<(DateTime ReadyUtc, int Count)>();
        foreach (var ready in estimatedReady)
        {
            if (clusters.Count == 0 || (ready - clusters[^1].ReadyUtc) > TimeSpan.FromMinutes(40))
            {
                clusters.Add((ready, 1));
            }
            else
            {
                var last = clusters[^1];
                clusters[^1] = (ready, last.Count + 1);
            }
        }

        var waveIdx = 1;
        foreach (var (readyUtc, count) in clusters)
        {
            if (readyUtc > nowUtc.AddMinutes(-15))
            {
                waves.Add(new PlannedScrapeWaveDto(
                    ScheduledUtc: readyUtc < nowUtc ? nowUtc : readyUtc,
                    TriggerType: "PostGameWave",
                    Label: $"Post-Game Wave {waveIdx} ({count} {(count == 1 ? "game" : "games")})",
                    Jobs: isNba ? NbaPartialJobs : NhlPartialJobs,
                    GameCount: count,
                    UsesProxy: isNba && proxyConfigured));
            }
            waveIdx++;
        }

        // 3. Complete nightly sync (3h30m after last game starts)
        var nightlyUtc = relevantStarts[^1].AddMinutes(210);
        if (nightlyUtc > nowUtc.AddMinutes(-15))
        {
            waves.Add(new PlannedScrapeWaveDto(
                ScheduledUtc: nightlyUtc < nowUtc ? nowUtc : nightlyUtc,
                TriggerType: "NightlyFull",
                Label: $"Nightly Full Sync ({relevantStarts.Count} games)",
                Jobs: ["all"],
                GameCount: relevantStarts.Count,
                UsesProxy: isNba && proxyConfigured));
        }

        return waves.OrderBy(w => w.ScheduledUtc).ToList();
    }
}
