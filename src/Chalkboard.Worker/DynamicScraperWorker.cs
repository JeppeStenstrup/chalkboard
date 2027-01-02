using System.Collections.Concurrent;
using Chalkboard.Core.Admin;
using Chalkboard.Core.Common;
using Chalkboard.Data;
using Chalkboard.Data.Admin;
using Chalkboard.Data.Dna;
using Chalkboard.Data.Ingestion;

namespace Chalkboard.Worker;

/// <summary>
/// Dynamic wave-based scheduler for NBA and NHL scraping + ingestion.
/// Computes pre-game injury pulls, coalesced post-game waves, and nightly full syncs
/// from scheduled UTC tip-off/puck-drop times and publishes live status to PostgreSQL
/// for the /admin dashboard.
/// </summary>
public sealed class DynamicScraperWorker(
    IServiceScopeFactory scopeFactory,
    IngestionOptions options,
    ILogger<DynamicScraperWorker> logger) : BackgroundService
{
    private static readonly TimeSpan TickInterval = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan UsageRollupInterval = TimeSpan.FromHours(6);
    private readonly ConcurrentDictionary<string, DateTime> _executedWaves = new(StringComparer.OrdinalIgnoreCase);
    private DateTime _lastUsageRollupUtc = DateTime.MinValue;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation(
            "Chalkboard.Worker started (AutoScheduler={Enabled}, EnableNhl={EnableNhl}, NbaProxy={Proxy}).",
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

                await MaybeRollupUsageAnalyticsAsync(stoppingToken);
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
                await scope.ServiceProvider.InitializeChalkboardDatabaseAsync(ct);
                logger.LogInformation("PostgreSQL database initialized and ready.");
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

        logger.LogInformation(
            "Executing dynamic {Sport} wave '{Label}' (Trigger={Trigger}, Jobs={Jobs})",
            sport, dueWave.Label, dueWave.TriggerType, string.Join(",", dueWave.Jobs));

        if (string.Equals(sport, "NBA", StringComparison.OrdinalIgnoreCase))
        {
            var runner = scope.ServiceProvider.GetRequiredService<NbaScraperRunnerService>();
            var res = await runner.RunScraperAndIngestAsync(
                forceIngest: false,
                maxGames: dueWave.TriggerType == "NightlyFull" ? 15 : 10,
                jobs: jobs,
                delaySeconds: 0.25,
                triggerType: dueWave.TriggerType,
                cancellationToken: ct);

            if (!res.TryGetValue(out var summary))
            {
                var err = res.TryGetError(out var e) ? e.Description : "Unknown error";
                logger.LogWarning("NBA wave '{Label}' failed: {Error}", dueWave.Label, err);
            }
            else
            {
                logger.LogInformation(
                    "NBA wave '{Label}' succeeded in {Seconds:0.0}s ({Records} records upserted).",
                    dueWave.Label, summary.ScrapeDuration.TotalSeconds, summary.Ingestion.RecordsUpserted);
                await SyncSnapshotsSafeAsync(scope.ServiceProvider, SportKind.Nba, ct);
            }
        }
        else
        {
            var runner = scope.ServiceProvider.GetRequiredService<NhlScraperRunnerService>();
            var res = await runner.RunScraperAndIngestAsync(
                forceIngest: false,
                maxGames: dueWave.TriggerType == "NightlyFull" ? 40 : 15,
                jobs: jobs,
                delaySeconds: 0.6,
                triggerType: dueWave.TriggerType,
                cancellationToken: ct);

            if (!res.TryGetValue(out var summary))
            {
                var err = res.TryGetError(out var e) ? e.Description : "Unknown error";
                logger.LogWarning("NHL wave '{Label}' failed: {Error}", dueWave.Label, err);
            }
            else
            {
                logger.LogInformation(
                    "NHL wave '{Label}' succeeded in {Seconds:0.0}s ({Records} records upserted).",
                    dueWave.Label, summary.ScrapeDuration.TotalSeconds, summary.Ingestion.RecordsUpserted);
                await SyncSnapshotsSafeAsync(scope.ServiceProvider, SportKind.Nhl, ct);
            }
        }
    }

    private async Task SyncSnapshotsSafeAsync(IServiceProvider sp, SportKind sport, CancellationToken ct)
    {
        try
        {
            var dna = sp.GetRequiredService<TeamDnaService>();
            var count = await dna.SyncDailyPredictionSnapshotsAsync(sport, ct);
            logger.LogInformation("Synchronized {Sport} prediction snapshots and autopsies for {Count} game(s).", sport.DisplayName(), count);
            if (count > 0)
            {
                var diagnostics = sp.GetRequiredService<AdminDiagnosticsService>();
                await diagnostics.TryRefreshMaterializedViewSafeAsync($"SnapshotSync:{sport}", ct);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Background {Sport} snapshot sync failed (non-fatal).", sport.DisplayName());
        }
    }

    private async Task MaybeRollupUsageAnalyticsAsync(CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        if ((now - _lastUsageRollupUtc) < UsageRollupInterval)
            return;

        _lastUsageRollupUtc = now;
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var usage = scope.ServiceProvider.GetRequiredService<UsageAnalyticsService>();
            var res = await usage.RollupAndPruneAsync(retentionDays: 30, cancellationToken: ct);
            if (res.TryGetValue(out var summary) && (summary.DaysRolledUp > 0 || summary.RawEventsPruned > 0))
            {
                logger.LogInformation(
                    "Usage analytics rollup complete: {Days} day(s) rolled up, {Pruned} old raw event(s) pruned.",
                    summary.DaysRolledUp, summary.RawEventsPruned);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Usage analytics rollup failed (non-fatal).");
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
