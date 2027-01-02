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
    DateTime GeneratedUtc,
    IReadOnlyList<ScraperRunDto>? StuckRuns = null)
{
    public IReadOnlyList<ScraperRunDto> ActiveStuckRuns => StuckRuns ?? [];
}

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
                    UsesProxy: false));
            }
            return waves;
        }

        // 1. Early pre-game injury refresh (90 min before first tip-off / puck-drop)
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

        // 1b. Pre-game final freeze waves (45 min before each game cluster so late scratches and frozen predictions lock cleanly)
        var freezeClusters = new List<(DateTime FreezeUtc, int Count)>();
        foreach (var freezeAt in relevantStarts.Select(s => s.AddMinutes(-45)))
        {
            if (freezeClusters.Count == 0 || (freezeAt - freezeClusters[^1].FreezeUtc) > TimeSpan.FromMinutes(30))
            {
                freezeClusters.Add((freezeAt, 1));
            }
            else
            {
                var last = freezeClusters[^1];
                freezeClusters[^1] = (last.FreezeUtc, last.Count + 1);
            }
        }

        var freezeIdx = 1;
        foreach (var (freezeUtc, count) in freezeClusters)
        {
            if (freezeUtc > nowUtc.AddMinutes(-10))
            {
                waves.Add(new PlannedScrapeWaveDto(
                    ScheduledUtc: freezeUtc < nowUtc ? nowUtc : freezeUtc,
                    TriggerType: "PreGameFreeze",
                    Label: $"Pre-Game Freeze {freezeIdx} ({count} {(count == 1 ? "game" : "games")})",
                    Jobs: isNba ? NbaInjuryJobs : NhlInjuryJobs,
                    GameCount: count,
                    UsesProxy: false));
            }
            freezeIdx++;
        }

        // 2. Fast post-game partial waves (target 5-15 min after final buzzer: start + 135m NBA / 140m NHL, cluster within 15 min)
        // plus a +20 min follow-up sweep for overtime / late-finishing games.
        var baseDurationMin = isNba ? 135 : 140;
        var estimatedReady = relevantStarts.Select(s => s.AddMinutes(baseDurationMin)).ToList();
        var clusters = new List<(DateTime ReadyUtc, int Count)>();
        foreach (var ready in estimatedReady)
        {
            if (clusters.Count == 0 || (ready - clusters[^1].ReadyUtc) > TimeSpan.FromMinutes(15))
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
            if (readyUtc > nowUtc.AddMinutes(-10))
            {
                waves.Add(new PlannedScrapeWaveDto(
                    ScheduledUtc: readyUtc < nowUtc ? nowUtc : readyUtc,
                    TriggerType: "PostGameWave",
                    Label: $"Post-Game Wave {waveIdx} ({count} {(count == 1 ? "game" : "games")})",
                    Jobs: isNba ? NbaPartialJobs : NhlPartialJobs,
                    GameCount: count,
                    UsesProxy: false));
            }

            var otSweepUtc = readyUtc.AddMinutes(20);
            if (otSweepUtc > nowUtc.AddMinutes(-10))
            {
                waves.Add(new PlannedScrapeWaveDto(
                    ScheduledUtc: otSweepUtc < nowUtc ? nowUtc : otSweepUtc,
                    TriggerType: "PostGameWave",
                    Label: $"Post-Game OT Sweep {waveIdx} ({count} {(count == 1 ? "game" : "games")})",
                    Jobs: isNba ? NbaPartialJobs : NhlPartialJobs,
                    GameCount: count,
                    UsesProxy: false));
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
                UsesProxy: false));
        }

        return waves.OrderBy(w => w.ScheduledUtc).ToList();
    }
}
