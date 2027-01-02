using System.Text.Json;
using Chalkboard.Core.Admin;
using Chalkboard.Core.Common;
using Chalkboard.Data.Entities;
using Chalkboard.Data.Ingestion;
using Microsoft.EntityFrameworkCore;

namespace Chalkboard.Data.Admin;

public sealed class ScraperObservabilityService(
    IDbContextFactory<ChalkboardDbContext> dbFactory,
    IngestionOptions options,
    AdminDiagnosticsService diagnostics)
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    public async Task<long> StartRunAsync(
        string sport,
        string triggerType,
        IReadOnlyList<string>? jobs,
        bool usedProxy,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);

        var sportCode = sport.ToUpperInvariant();
        var jobsText = jobs is { Count: > 0 } ? string.Join(",", jobs) : "all";
        var now = DateTime.UtcNow;

        var run = new ScraperRunEntity
        {
            Sport = sportCode,
            TriggerType = triggerType,
            Jobs = jobsText,
            Status = "Running",
            UsedProxy = usedProxy,
            StartedUtc = now
        };
        dbContext.ScraperRuns.Add(run);

        var state = await GetOrCreateStateAsync(dbContext, sportCode, cancellationToken);
        state.IsRunning = true;
        state.CurrentJobLabel = $"{triggerType}: {jobsText}";
        state.LastHeartbeatUtc = now;
        state.UpdatedUtc = now;

        await dbContext.SaveChangesAsync(cancellationToken);
        return run.Id;
    }

    public async Task CompleteRunAsync(
        long runId,
        string sport,
        bool succeeded,
        int filesIngested,
        int recordsUpserted,
        double durationSeconds,
        string? errorMessage,
        IReadOnlyList<string>? logTail,
        CancellationToken cancellationToken = default,
        bool? usedProxy = null)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);

        var sportCode = sport.ToUpperInvariant();
        var now = DateTime.UtcNow;

        var run = await dbContext.ScraperRuns.FirstOrDefaultAsync(r => r.Id == runId, cancellationToken);
        if (run is not null)
        {
            run.Status = succeeded ? "Succeeded" : "Failed";
            run.FinishedUtc = now;
            run.DurationSeconds = Math.Round(durationSeconds, 2);
            run.FilesIngested = filesIngested;
            run.RecordsUpserted = recordsUpserted;
            run.ErrorMessage = Truncate(errorMessage, 1000);
            run.LogTail = logTail is { Count: > 0 } ? Truncate(string.Join("\n", logTail), 8000) : null;
            if (usedProxy.HasValue)
            {
                run.UsedProxy = usedProxy.Value;
            }
        }

        var state = await GetOrCreateStateAsync(dbContext, sportCode, cancellationToken);
        state.IsRunning = false;
        state.CurrentJobLabel = null;
        state.LastHeartbeatUtc = now;
        state.UpdatedUtc = now;

        if (succeeded)
        {
            state.LastSuccessUtc = now;
            state.LastErrorMessage = null;
        }
        else
        {
            state.LastErrorUtc = now;
            state.LastErrorMessage = Truncate(errorMessage, 1000);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        await diagnostics.TryRefreshMaterializedViewSafeAsync(
            $"ScraperRun:{sportCode}:{(succeeded ? "Succeeded" : "Failed")}",
            cancellationToken);
    }

    public async Task UpdatePlannedWavesAsync(
        string sport,
        IReadOnlyList<PlannedScrapeWaveDto> waves,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);

        var sportCode = sport.ToUpperInvariant();
        var now = DateTime.UtcNow;
        var state = await GetOrCreateStateAsync(dbContext, sportCode, cancellationToken);
        var next = waves.FirstOrDefault();

        state.LastHeartbeatUtc = now;
        state.NextRunUtc = next?.ScheduledUtc;
        state.NextRunLabel = next?.Label;
        state.NextRunJobs = next is not null ? string.Join(",", next.Jobs) : null;
        state.UpcomingWavesJson = JsonSerializer.Serialize(waves, JsonOpts);
        state.UpdatedUtc = now;

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<Result<int>> ClearStuckRunsAsync(
        long? runId = null,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);
        var now = DateTime.UtcNow;
        var cutoff = now.AddMinutes(-30);

        var query = dbContext.ScraperRuns
            .Where(r => r.Status == "Running" && r.StartedUtc < cutoff);
        if (runId.HasValue)
        {
            query = query.Where(r => r.Id == runId.Value);
        }

        var stuckRuns = await query.ToListAsync(cancellationToken);

        foreach (var run in stuckRuns)
        {
            run.Status = "Failed";
            run.FinishedUtc = now;
            run.DurationSeconds = Math.Round((now - DateTime.SpecifyKind(run.StartedUtc, DateTimeKind.Utc)).TotalSeconds, 2);
            run.ErrorMessage ??= "Cleared stuck run (exceeded 30m timeout).";
        }

        var clearedIds = stuckRuns.Select(r => r.Id).ToHashSet();
        var activeSports = await dbContext.ScraperRuns
            .AsNoTracking()
            .Where(r => r.Status == "Running" && r.StartedUtc >= cutoff && !clearedIds.Contains(r.Id))
            .Select(r => r.Sport)
            .Distinct()
            .ToListAsync(cancellationToken);
        var activeSet = activeSports.ToHashSet(StringComparer.OrdinalIgnoreCase);

        var runningStates = await dbContext.ScraperScheduleStates
            .Where(s => s.IsRunning)
            .ToListAsync(cancellationToken);
        foreach (var state in runningStates)
        {
            if (!activeSet.Contains(state.Sport))
            {
                state.IsRunning = false;
                state.CurrentJobLabel = null;
                state.UpdatedUtc = now;
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        await diagnostics.TryRefreshMaterializedViewSafeAsync("ClearStuckRuns", cancellationToken);
        return Result.Success(stuckRuns.Count);
    }

    public async Task<Result> ClearPipelineErrorAsync(string sport, CancellationToken cancellationToken = default)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);
        var sportCode = sport.ToUpperInvariant();
        var state = await GetOrCreateStateAsync(dbContext, sportCode, cancellationToken);
        state.LastErrorMessage = null;
        state.UpdatedUtc = DateTime.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    public async Task<Result<bool>> SetAutoSchedulePausedAsync(
        string sport,
        bool paused,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);

        var sportCode = sport.ToUpperInvariant();
        var now = DateTime.UtcNow;
        var state = await GetOrCreateStateAsync(dbContext, sportCode, cancellationToken);
        state.IsAutoSchedulePaused = paused;
        state.UpdatedUtc = now;

        var jobKey = string.Equals(sportCode, "NHL", StringComparison.OrdinalIgnoreCase)
            ? ScheduledJobKeys.NhlDynamicWaves
            : ScheduledJobKeys.NbaDynamicWaves;
        var jobCfg = await dbContext.ScheduledJobConfigs
            .FirstOrDefaultAsync(x => x.Key == jobKey, cancellationToken);
        if (jobCfg is null)
        {
            dbContext.ScheduledJobConfigs.Add(new ScheduledJobConfigEntity
            {
                Key = jobKey,
                IsEnabled = !paused,
                UpdatedUtc = now,
                UpdatedBy = "Admin"
            });
        }
        else
        {
            jobCfg.IsEnabled = !paused;
            jobCfg.UpdatedUtc = now;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return Result.Success(paused);
    }

    public async Task<bool> IsAutoSchedulePausedAsync(string sport, CancellationToken cancellationToken = default)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);

        var sportCode = sport.ToUpperInvariant();
        var state = await dbContext.ScraperScheduleStates
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Sport == sportCode, cancellationToken);
        return state?.IsAutoSchedulePaused ?? false;
    }

    public async Task<DateTime?> GetLastSuccessfulRunUtcAsync(
        string sport,
        string? triggerType = null,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);

        var sportCode = sport.ToUpperInvariant();
        var query = dbContext.ScraperRuns
            .AsNoTracking()
            .Where(r => r.Sport == sportCode && r.Status == "Succeeded");

        if (!string.IsNullOrWhiteSpace(triggerType))
            query = query.Where(r => r.TriggerType == triggerType);

        return await query
            .OrderByDescending(r => r.FinishedUtc ?? r.StartedUtc)
            .Select(r => (DateTime?)(r.FinishedUtc ?? r.StartedUtc))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<DateTime>> GetUpcomingGameStartTimesUtcAsync(
        string sport,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);

        var now = DateTime.UtcNow;
        var windowStart = now.AddHours(-6);
        var windowEnd = now.AddHours(24);
        var results = new List<DateTime>();

        if (string.Equals(sport, "NBA", StringComparison.OrdinalIgnoreCase))
        {
            var raw = await dbContext.ScheduledGames
                .AsNoTracking()
                .Where(g => g.GameTimeUtc != null && g.GameTimeUtc != "")
                .Select(g => g.GameTimeUtc!)
                .ToListAsync(cancellationToken);

            foreach (var ts in raw)
            {
                if (DateTimeOffset.TryParse(ts, out var dto))
                {
                    var utc = dto.UtcDateTime;
                    if (utc >= windowStart && utc <= windowEnd)
                        results.Add(utc);
                }
            }
        }
        else
        {
            var raw = await dbContext.NhlGames
                .AsNoTracking()
                .Where(g => g.GameTimeUtc != null && g.GameTimeUtc != "")
                .Select(g => g.GameTimeUtc!)
                .ToListAsync(cancellationToken);

            foreach (var ts in raw)
            {
                if (DateTimeOffset.TryParse(ts, out var dto))
                {
                    var utc = dto.UtcDateTime;
                    if (utc >= windowStart && utc <= windowEnd)
                        results.Add(utc);
                }
            }
        }

        return results.OrderBy(t => t).ToList();
    }

    public async Task<Result<AdminObservabilityDashboardDto>> GetAdminDashboardAsync(
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);

        var states = await dbContext.ScraperScheduleStates
            .AsNoTracking()
            .ToDictionaryAsync(s => s.Sport, StringComparer.OrdinalIgnoreCase, cancellationToken);

        var recentRuns = await dbContext.ScraperRuns
            .AsNoTracking()
            .OrderByDescending(r => r.StartedUtc)
            .Take(25)
            .Select(r => new ScraperRunDto(
                r.Id,
                r.Sport,
                r.TriggerType,
                r.Jobs,
                r.Status,
                r.UsedProxy,
                r.StartedUtc,
                r.FinishedUtc,
                r.DurationSeconds,
                r.FilesIngested,
                r.RecordsUpserted,
                r.ErrorMessage,
                r.LogTail))
            .ToListAsync(cancellationToken);

        var stuckCutoff = DateTime.UtcNow.AddMinutes(-30);
        var stuckRuns = await dbContext.ScraperRuns
            .AsNoTracking()
            .Where(r => r.Status == "Running" && r.StartedUtc < stuckCutoff)
            .OrderByDescending(r => r.StartedUtc)
            .Select(r => new ScraperRunDto(
                r.Id,
                r.Sport,
                r.TriggerType,
                r.Jobs,
                r.Status,
                r.UsedProxy,
                r.StartedUtc,
                r.FinishedUtc,
                r.DurationSeconds,
                r.FilesIngested,
                r.RecordsUpserted,
                r.ErrorMessage,
                r.LogTail))
            .ToListAsync(cancellationToken);

        var snap = await dbContext.AdminDiagnosticsView
            .AsNoTracking()
            .FirstOrDefaultAsync(cancellationToken);

        var counts = snap is not null
            ? new DatabaseHealthCountsDto(
                NbaTeams: snap.NbaTeams,
                NbaGames: snap.NbaGames,
                NbaPlayerGameLogs: snap.NbaPlayerGameLogs,
                NbaShots: snap.NbaShots,
                NbaTeamDnaStats: snap.NbaTeamDnaStats,
                NhlTeams: snap.NhlTeams,
                NhlGames: snap.NhlGames,
                NhlPlayerGameLogs: snap.NhlSkaterGameLogs + snap.NhlGoalieGameLogs,
                NhlShots: snap.NhlShots,
                NhlGoalReplays: snap.NhlGoalReplays,
                PredictionSnapshots: snap.PredictionSnapshots)
            : new DatabaseHealthCountsDto(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);

        var proxyConfigured = !string.IsNullOrWhiteSpace(options.NbaProxyUrl);
        var nbaStatus = await MapOrComputeStatusAsync("NBA", states.GetValueOrDefault("NBA"), proxyConfigured, cancellationToken);
        var nhlStatus = await MapOrComputeStatusAsync("NHL", states.GetValueOrDefault("NHL"), proxyConfigured, cancellationToken);

        return Result.Success(new AdminObservabilityDashboardDto(
            NbaProxyConfigured: proxyConfigured,
            AutoSchedulerEnabled: options.EnableAutoScheduler,
            NbaStatus: nbaStatus,
            NhlStatus: nhlStatus,
            RecentRuns: recentRuns,
            DbCounts: counts,
            BuildInfo: AppIdentity.GetBuildInfo(),
            GeneratedUtc: DateTime.UtcNow,
            StuckRuns: stuckRuns));
    }

    private async Task<ScraperScheduleStatusDto> MapOrComputeStatusAsync(
        string sport,
        ScraperScheduleStateEntity? entity,
        bool proxyConfigured,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<PlannedScrapeWaveDto> waves = [];
        if (entity is not null && !string.IsNullOrWhiteSpace(entity.UpcomingWavesJson))
        {
            try
            {
                waves = JsonSerializer.Deserialize<List<PlannedScrapeWaveDto>>(entity.UpcomingWavesJson, JsonOpts) ?? [];
            }
            catch
            {
                waves = [];
            }
        }

        if (waves.Count == 0)
        {
            var starts = await GetUpcomingGameStartTimesUtcAsync(sport, cancellationToken);
            var lastFull = await GetLastSuccessfulRunUtcAsync(sport, "NightlyFull", cancellationToken);
            waves = DynamicSchedulePlanner.PlanWaves(sport, starts, DateTime.UtcNow, lastFull, proxyConfigured);
        }

        var next = waves.FirstOrDefault();
        return new ScraperScheduleStatusDto(
            Sport: sport,
            IsAutoSchedulePaused: entity?.IsAutoSchedulePaused ?? false,
            IsRunning: entity?.IsRunning ?? false,
            CurrentJobLabel: entity?.CurrentJobLabel,
            LastHeartbeatUtc: entity?.LastHeartbeatUtc,
            LastSuccessUtc: entity?.LastSuccessUtc,
            LastErrorUtc: entity?.LastErrorUtc,
            LastErrorMessage: entity?.LastErrorMessage,
            NextRunUtc: entity?.NextRunUtc ?? next?.ScheduledUtc,
            NextRunLabel: entity?.NextRunLabel ?? next?.Label,
            NextRunJobs: entity?.NextRunJobs ?? (next is not null ? string.Join(",", next.Jobs) : null),
            UpcomingWaves: waves,
            UpdatedUtc: entity?.UpdatedUtc ?? DateTime.UtcNow);
    }

    private static async Task<ScraperScheduleStateEntity> GetOrCreateStateAsync(
        ChalkboardDbContext dbContext,
        string sportCode,
        CancellationToken cancellationToken)
    {
        var state = await dbContext.ScraperScheduleStates
            .FirstOrDefaultAsync(s => s.Sport == sportCode, cancellationToken);
        if (state is null)
        {
            state = new ScraperScheduleStateEntity
            {
                Sport = sportCode,
                UpdatedUtc = DateTime.UtcNow
            };
            dbContext.ScraperScheduleStates.Add(state);
        }
        return state;
    }

    private static string? Truncate(string? value, int maxLen) =>
        string.IsNullOrEmpty(value) || value.Length <= maxLen
            ? value
            : value[..maxLen];
}
