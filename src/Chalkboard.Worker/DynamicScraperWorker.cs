using System.Collections.Concurrent;
using Chalkboard.Core.Admin;
using Chalkboard.Data;
using Chalkboard.Data.Admin;
using Chalkboard.Data.Ingestion;

namespace Chalkboard.Worker;

/// <summary>
/// Dynamic wave-based scheduler for NBA and NHL scraping + maintenance.
/// Computes pre-game injury pulls, coalesced post-game waves, and nightly full syncs
/// from scheduled UTC tip-off/puck-drop times, publishes live status to PostgreSQL,
/// and enqueues due work into <c>BackgroundJobs</c> (non-blocking) for role-scoped workers.
/// </summary>
public sealed class DynamicScraperWorker(
    IServiceScopeFactory scopeFactory,
    IngestionOptions options,
    ILogger<DynamicScraperWorker> logger) : BackgroundService
{
    private static readonly TimeSpan TickInterval = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan UsageRollupInterval = TimeSpan.FromHours(6);
    private static readonly TimeSpan SelfHealInterval = TimeSpan.FromHours(2);
    private static readonly TimeSpan HousekeepingInterval = TimeSpan.FromHours(24);
    private static readonly TimeSpan AnalyticsPrecomputeInterval = TimeSpan.FromHours(6);
    private static readonly TimeSpan ShareCardPrewarmInterval = TimeSpan.FromHours(4);
    private readonly ConcurrentDictionary<string, DateTime> _executedWaves = new(StringComparer.OrdinalIgnoreCase);
    private DateTime _lastUsageRollupUtc = DateTime.MinValue;
    private DateTime _lastSelfHealUtc = DateTime.UtcNow.AddMinutes(-110);
    private DateTime _lastHousekeepingUtc = DateTime.UtcNow.AddHours(-23);
    private DateTime _lastAnalyticsPrecomputeUtc = DateTime.UtcNow.AddMinutes(-350);
    private DateTime _lastShareCardPrewarmUtc = DateTime.UtcNow.AddMinutes(-230);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var role = (options.WorkerRole ?? "All").Trim();
        var runsScheduler = string.Equals(role, "All", StringComparison.OrdinalIgnoreCase)
            || string.Equals(role, "Scheduler", StringComparison.OrdinalIgnoreCase);

        if (!runsScheduler)
        {
            logger.LogInformation("DynamicScraperWorker disabled for WorkerRole={Role}.", role);
            return;
        }

        logger.LogInformation(
            "DynamicScraperWorker started (Role={Role}, AutoScheduler={Enabled}, EnableNhl={EnableNhl}, NbaProxy={Proxy}).",
            role,
            options.EnableAutoScheduler,
            options.EnableNhl,
            string.IsNullOrWhiteSpace(options.NbaProxyUrl) ? "direct" : "configured");

        await WaitForDatabaseReadyAsync(stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await TickSportAsync("NBA", stoppingToken);
                if (options.EnableNhl)
                {
                    await TickSportAsync("NHL", stoppingToken);
                }

                await MaybeEnqueuePeriodicSystemJobsAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Unhandled error in DynamicScraperWorker tick.");
            }

            try
            {
                await Task.Delay(TickInterval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private async Task WaitForDatabaseReadyAsync(CancellationToken ct)
    {
        for (int attempt = 1; attempt <= 20 && !ct.IsCancellationRequested; attempt++)
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                await scope.ServiceProvider.InitializeChalkboardDatabaseAsync(ct, isWorker: true);
                logger.LogInformation("PostgreSQL database initialized and ready (scheduler).");
                return;
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                logger.LogWarning(ex, "Waiting for PostgreSQL (attempt {Attempt}/20)...", attempt);
                await Task.Delay(TimeSpan.FromSeconds(3), ct);
            }
        }
    }

    private async Task TickSportAsync(string sport, CancellationToken ct)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var observability = scope.ServiceProvider.GetRequiredService<ScraperObservabilityService>();

        var now = DateTime.UtcNow;
        var starts = await observability.GetUpcomingGameStartTimesUtcAsync(sport, ct);
        var lastFull = await observability.GetLastSuccessfulRunUtcAsync(sport, "NightlyFull", ct);
        var proxyConfigured = !string.IsNullOrWhiteSpace(options.NbaProxyUrl);

        var waves = DynamicSchedulePlanner.PlanWaves(sport, starts, now, lastFull, proxyConfigured);
        await observability.UpdatePlannedWavesAsync(sport, waves, ct);

        if (!options.EnableAutoScheduler)
            return;

        var jobConfigs = scope.ServiceProvider.GetRequiredService<ScheduledJobConfigService>();
        var waveConfigKey = string.Equals(sport, "NBA", StringComparison.OrdinalIgnoreCase)
            ? ScheduledJobKeys.NbaDynamicWaves
            : ScheduledJobKeys.NhlDynamicWaves;
        if (!await jobConfigs.IsEnabledAsync(waveConfigKey, ct))
            return;

        if (await observability.IsAutoSchedulePausedAsync(sport, ct))
            return;

        var dueWave = waves.FirstOrDefault(w => w.ScheduledUtc <= now);
        if (dueWave is null)
            return;

        // Deduplicate wave execution: 15-minute buckets for rapid PostGameWave / PreGameFreeze sweeps,
        // 90-minute hour buckets for PreGameInjuries / NightlyFull.
        var isRapidWave = string.Equals(dueWave.TriggerType, "PostGameWave", StringComparison.OrdinalIgnoreCase)
            || string.Equals(dueWave.TriggerType, "PreGameFreeze", StringComparison.OrdinalIgnoreCase);
        var waveKey = isRapidWave
            ? $"{sport}:{dueWave.TriggerType}:{dueWave.ScheduledUtc:yyyyMMddHH}:{dueWave.ScheduledUtc.Minute / 15}"
            : $"{sport}:{dueWave.TriggerType}:{dueWave.ScheduledUtc:yyyyMMddHH}";
        var dedupWindow = isRapidWave ? TimeSpan.FromMinutes(20) : TimeSpan.FromMinutes(90);
        if (_executedWaves.TryGetValue(waveKey, out var lastRan) && (now - lastRan) < dedupWindow)
            return;

        _executedWaves[waveKey] = now;
        PruneOldExecutedWaves(now);

        var jobs = dueWave.Jobs.Count == 1 && string.Equals(dueWave.Jobs[0], "all", StringComparison.OrdinalIgnoreCase)
            ? null
            : dueWave.Jobs;

        var isNba = string.Equals(sport, "NBA", StringComparison.OrdinalIgnoreCase);
        var maxGames = isNba
            ? (dueWave.TriggerType == "NightlyFull" ? 15 : 10)
            : (dueWave.TriggerType == "NightlyFull" ? 40 : 15);
        var delaySeconds = isNba ? 0.25 : 0.6;
        var lane = BackgroundJobService.DetermineLane(BackgroundJobTypes.ScrapeAndIngest, dueWave.TriggerType, forceIngest: false);

        var jobService = scope.ServiceProvider.GetRequiredService<BackgroundJobService>();
        var enqueueRes = await jobService.EnqueueAsync(
            jobType: BackgroundJobTypes.ScrapeAndIngest,
            lane: lane,
            scope: sport,
            label: $"{sport} {dueWave.Label}",
            payload: new ScrapeAndIngestJobPayload(
                Sport: sport,
                TriggerType: dueWave.TriggerType,
                Jobs: jobs,
                MaxGames: maxGames,
                ForceIngest: false,
                DelaySeconds: delaySeconds),
            requestedBy: "Scheduler",
            deduplicateExactQueued: true,
            cancellationToken: ct);

        if (enqueueRes.TryGetValue(out var queued))
        {
            logger.LogInformation(
                "Enqueued dynamic {Sport} wave '{Label}' as job #{JobId} on {Lane} lane.",
                sport, dueWave.Label, queued.Id, lane);
        }
        else if (enqueueRes.TryGetError(out var err))
        {
            logger.LogDebug("Skipped enqueueing {Sport} wave '{Label}': {Reason}", sport, dueWave.Label, err.Description);
        }
    }

    private async Task MaybeEnqueuePeriodicSystemJobsAsync(CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        await using var scope = scopeFactory.CreateAsyncScope();
        var jobConfigs = scope.ServiceProvider.GetRequiredService<ScheduledJobConfigService>();
        var jobService = scope.ServiceProvider.GetRequiredService<BackgroundJobService>();

        if ((now - _lastUsageRollupUtc) >= UsageRollupInterval)
        {
            _lastUsageRollupUtc = now;
            if (await jobConfigs.IsEnabledAsync(ScheduledJobKeys.UsageRollup, ct))
            {
                await TryEnqueuePeriodicAsync(jobService, BackgroundJobTypes.UsageRollup, BackgroundJobLanes.Fast,
                    "Usage Analytics Rollup", new UsageRollupJobPayload(RetentionDays: 30), ct);
            }
        }

        if ((now - _lastSelfHealUtc) >= SelfHealInterval)
        {
            _lastSelfHealUtc = now;
            if (await jobConfigs.IsEnabledAsync(ScheduledJobKeys.SelfHealIntegrity, ct))
            {
                await TryEnqueuePeriodicAsync(jobService, BackgroundJobTypes.SelfHealIntegrity, BackgroundJobLanes.Fast,
                    "Self-Healing Integrity Sweeper", new { }, ct);
            }
        }

        if ((now - _lastHousekeepingUtc) >= HousekeepingInterval)
        {
            _lastHousekeepingUtc = now;
            if (await jobConfigs.IsEnabledAsync(ScheduledJobKeys.DbHousekeeping, ct))
            {
                await TryEnqueuePeriodicAsync(jobService, BackgroundJobTypes.DbHousekeeping, BackgroundJobLanes.Fast,
                    "DB Housekeeping & Backups", new { }, ct);
            }
        }

        if ((now - _lastAnalyticsPrecomputeUtc) >= AnalyticsPrecomputeInterval)
        {
            _lastAnalyticsPrecomputeUtc = now;
            if (await jobConfigs.IsEnabledAsync(ScheduledJobKeys.AnalyticsPrecompute, ct))
            {
                await TryEnqueuePeriodicAsync(jobService, BackgroundJobTypes.AnalyticsPrecompute, BackgroundJobLanes.Heavy,
                    "Pre-Computed Analytics Rollup", new { }, ct);
            }
        }

        if ((now - _lastShareCardPrewarmUtc) >= ShareCardPrewarmInterval)
        {
            _lastShareCardPrewarmUtc = now;
            if (await jobConfigs.IsEnabledAsync(ScheduledJobKeys.ShareCardPrewarm, ct))
            {
                await TryEnqueuePeriodicAsync(jobService, BackgroundJobTypes.ShareCardPrewarm, BackgroundJobLanes.Fast,
                    "Share Card PNG Pre-Warming", new { }, ct);
            }
        }
    }

    private async Task TryEnqueuePeriodicAsync(
        BackgroundJobService jobService,
        string jobType,
        string lane,
        string label,
        object payload,
        CancellationToken ct)
    {
        try
        {
            await jobService.EnqueueAsync(
                jobType: jobType,
                lane: lane,
                scope: BackgroundJobScopes.System,
                label: label,
                payload: payload,
                requestedBy: "Scheduler",
                deduplicateExactQueued: true,
                cancellationToken: ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Failed to enqueue periodic job {JobType} (non-fatal).", jobType);
        }
    }

    private void PruneOldExecutedWaves(DateTime now)
    {
        foreach (var kv in _executedWaves)
        {
            if ((now - kv.Value) > TimeSpan.FromHours(12))
                _executedWaves.TryRemove(kv.Key, out _);
        }
    }
}
