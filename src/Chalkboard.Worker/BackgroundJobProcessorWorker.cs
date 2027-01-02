using System.Collections.Concurrent;
using Chalkboard.Core.Admin;
using Chalkboard.Core.Common;
using Chalkboard.Data;
using Chalkboard.Data.Admin;
using Chalkboard.Data.Dna;
using Chalkboard.Data.Entities;
using Chalkboard.Data.Ingestion;
using Npgsql;

namespace Chalkboard.Worker;

/// <summary>
/// Claims and executes durable PostgreSQL <c>BackgroundJobs</c> across role-scoped lanes
/// (<c>Fast</c> for Scheduler workers, <c>Heavy</c> for Ingest workers, or both for <c>All</c>).
/// Wakes immediately via PostgreSQL <c>LISTEN chalkboard_jobs</c> with a 5-second fallback poll.
/// </summary>
public sealed class BackgroundJobProcessorWorker(
    IServiceScopeFactory scopeFactory,
    IConfiguration configuration,
    IngestionOptions options,
    ILogger<BackgroundJobProcessorWorker> logger) : BackgroundService
{
    private static readonly TimeSpan FallbackPollInterval = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan OrphanStaleThreshold = TimeSpan.FromMinutes(3);
    private static readonly TimeSpan CancelPollInterval = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan ProgressFlushInterval = TimeSpan.FromMilliseconds(1200);

    private readonly SemaphoreSlim _wakeSignal = new(0, 64);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var role = (options.WorkerRole ?? "All").Trim();
        var workerInstance = $"{Environment.MachineName}:{role}:{Environment.ProcessId}";
        var lanes = ResolveLanes(role);

        logger.LogInformation(
            "BackgroundJobProcessorWorker starting (Role={Role}, Lanes={Lanes}, Instance={Instance}).",
            role, string.Join(",", lanes), workerInstance);

        await WaitForDatabaseReadyAsync(stoppingToken);
        await RecoverOrphansSafeAsync(lanes.Distinct(StringComparer.OrdinalIgnoreCase).ToList(), stoppingToken);

        var listenerTask = RunNotifyListenerAsync(stoppingToken);
        var processorTasks = lanes
            .Select((lane, idx) => RunLaneLoopAsync(lane, $"{workerInstance}#{idx + 1}", stoppingToken))
            .ToList();

        await Task.WhenAll(processorTasks.Append(listenerTask));
    }

    private static IReadOnlyList<string> ResolveLanes(string role)
    {
        if (string.Equals(role, "Scheduler", StringComparison.OrdinalIgnoreCase))
            return [BackgroundJobLanes.Fast];

        if (string.Equals(role, "Ingest", StringComparison.OrdinalIgnoreCase))
            return [BackgroundJobLanes.Heavy, BackgroundJobLanes.Heavy];

        // "All" (default for local dev / Aspire): one Fast lane + one Heavy lane.
        return [BackgroundJobLanes.Fast, BackgroundJobLanes.Heavy];
    }

    private async Task WaitForDatabaseReadyAsync(CancellationToken ct)
    {
        for (int attempt = 1; attempt <= 20 && !ct.IsCancellationRequested; attempt++)
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                await scope.ServiceProvider.InitializeChalkboardDatabaseAsync(ct, isWorker: true);
                logger.LogInformation("PostgreSQL database initialized and ready (worker mode).");
                return;
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                logger.LogWarning(ex, "Waiting for PostgreSQL (attempt {Attempt}/20)...", attempt);
                await Task.Delay(TimeSpan.FromSeconds(3), ct);
            }
        }
    }

    private async Task RecoverOrphansSafeAsync(IReadOnlyList<string> lanes, CancellationToken ct)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var jobs = scope.ServiceProvider.GetRequiredService<BackgroundJobService>();
            var recovered = await jobs.RecoverOrphanedJobsAsync(lanes, OrphanStaleThreshold, ct);
            if (recovered > 0)
            {
                logger.LogWarning("Recovered {Count} orphaned running background job(s) on startup.", recovered);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Failed to recover orphaned jobs on startup (non-fatal).");
        }
    }

    private async Task RunNotifyListenerAsync(CancellationToken ct)
    {
        var connString =
            configuration.GetConnectionString("chalkboard")
            ?? configuration.GetConnectionString("Chalkboard")
            ?? "Host=localhost;Port=5432;Database=chalkboard;Username=postgres;Password=postgres";

        while (!ct.IsCancellationRequested)
        {
            try
            {
                await using var conn = new NpgsqlConnection(connString);
                conn.Notification += (_, _) => SignalWake();
                await conn.OpenAsync(ct);

                await using (var cmd = new NpgsqlCommand($"LISTEN {BackgroundJobService.NotifyChannel};", conn))
                {
                    await cmd.ExecuteNonQueryAsync(ct);
                }

                // Wake loops immediately after (re)connecting so nothing queued during reconnect waits.
                SignalWake();

                while (!ct.IsCancellationRequested)
                {
                    await conn.WaitAsync(ct);
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogDebug(ex, "PostgreSQL LISTEN loop reconnecting in 5s...");
                try { await Task.Delay(TimeSpan.FromSeconds(5), ct); }
                catch (OperationCanceledException) { break; }
            }
        }
    }

    private void SignalWake()
    {
        try
        {
            if (_wakeSignal.CurrentCount < 8)
                _wakeSignal.Release(2);
        }
        catch (SemaphoreFullException)
        {
            // Already signalled.
        }
    }

    private async Task RunLaneLoopAsync(string lane, string workerInstance, CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            BackgroundJobEntity? claimed = null;
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var jobService = scope.ServiceProvider.GetRequiredService<BackgroundJobService>();
                claimed = await jobService.ClaimNextJobAsync(lane, workerInstance, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error claiming job on lane {Lane}.", lane);
                try { await Task.Delay(FallbackPollInterval, stoppingToken); }
                catch (OperationCanceledException) { break; }
                continue;
            }

            if (claimed is null)
            {
                try
                {
                    await _wakeSignal.WaitAsync(FallbackPollInterval, stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                continue;
            }

            await ExecuteClaimedJobAsync(claimed, stoppingToken);
            // Immediately signal in case another job in the same scope was waiting behind this one.
            SignalWake();
        }
    }

    private async Task ExecuteClaimedJobAsync(BackgroundJobEntity job, CancellationToken stoppingToken)
    {
        logger.LogInformation(
            "Executing background job #{Id} [{Lane}/{Scope}] {JobType}: {Label}",
            job.Id, job.Lane, job.Scope, job.JobType, job.Label);

        using var jobCts = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        var logQueue = new ConcurrentQueue<string>();
        var lastFlushUtc = DateTime.MinValue;
        var flushLock = new SemaphoreSlim(1, 1);

        var currentPhase = "Running";
        int? currentProgress = null;
        int? totalProgress = null;
        string? progressDetail = null;

        void AppendLog(string line)
        {
            if (string.IsNullOrWhiteSpace(line))
                return;
            logQueue.Enqueue(line);
            while (logQueue.Count > 50)
                logQueue.TryDequeue(out _);
            _ = TryFlushProgressAsync(force: false);
        }

        void ReportProgress(string phase, int? current, int? total, string? detail)
        {
            var phaseChanged = !string.Equals(currentPhase, phase, StringComparison.Ordinal);
            currentPhase = phase;
            currentProgress = current;
            totalProgress = total;
            progressDetail = detail;
            _ = TryFlushProgressAsync(force: phaseChanged);
        }

        async Task TryFlushProgressAsync(bool force)
        {
            var now = DateTime.UtcNow;
            if (!force && (now - lastFlushUtc) < ProgressFlushInterval)
                return;
            if (!await flushLock.WaitAsync(0))
                return;
            try
            {
                lastFlushUtc = DateTime.UtcNow;
                await using var scope = scopeFactory.CreateAsyncScope();
                var svc = scope.ServiceProvider.GetRequiredService<BackgroundJobService>();
                var lines = logQueue.Count > 0 ? logQueue.ToList() : null;
                await svc.UpdateProgressAsync(job.Id, currentPhase, currentProgress, totalProgress, progressDetail, lines, CancellationToken.None);
            }
            catch
            {
                // Best-effort live progress update.
            }
            finally
            {
                flushLock.Release();
            }
        }

        var watchdogTask = RunCancelAndHeartbeatWatchdogAsync(job.Id, jobCts, stoppingToken);

        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var sp = scope.ServiceProvider;
            var jobService = sp.GetRequiredService<BackgroundJobService>();

            var (succeeded, summary, error, scraperRunId) = job.JobType switch
            {
                BackgroundJobTypes.ScrapeAndIngest => await ExecuteScrapeAndIngestAsync(sp, job, AppendLog, ReportProgress, jobCts.Token),
                BackgroundJobTypes.IngestFromDisk => await ExecuteIngestFromDiskAsync(sp, job, ReportProgress, jobCts.Token),
                BackgroundJobTypes.SyncSnapshots => await ExecuteSyncSnapshotsAsync(sp, job, ReportProgress, jobCts.Token),
                BackgroundJobTypes.UsageRollup => await ExecuteUsageRollupAsync(sp, job, ReportProgress, jobCts.Token),
                BackgroundJobTypes.RefreshDiagnostics => await ExecuteRefreshDiagnosticsAsync(sp, ReportProgress, jobCts.Token),
                BackgroundJobTypes.SelfHealIntegrity => await ExecuteSelfHealAsync(sp, ReportProgress, jobCts.Token),
                BackgroundJobTypes.DbHousekeeping => await ExecuteDbHousekeepingAsync(sp, ReportProgress, jobCts.Token),
                BackgroundJobTypes.AnalyticsPrecompute => await ExecuteAnalyticsPrecomputeAsync(sp, ReportProgress, jobCts.Token),
                BackgroundJobTypes.ShareCardPrewarm => await ExecuteShareCardPrewarmAsync(sp, ReportProgress, jobCts.Token),
                BackgroundJobTypes.DetectNotableMoments => await ExecuteNotableMomentsAsync(sp, ReportProgress, jobCts.Token),
                BackgroundJobTypes.ModelCalibration => await ExecuteModelCalibrationAsync(sp, ReportProgress, jobCts.Token),
                BackgroundJobTypes.LiveGamePulse => await ExecuteLiveGamePulseAsync(sp, ReportProgress, jobCts.Token),
                _ => (false, (string?)null, $"Unsupported job type '{job.JobType}'.", (long?)null)
            };

            await jobService.CompleteAsync(
                job.Id,
                status: succeeded ? BackgroundJobStatuses.Succeeded : BackgroundJobStatuses.Failed,
                resultSummary: summary,
                errorMessage: error,
                logTail: logQueue.ToList(),
                scraperRunId: scraperRunId,
                cancellationToken: CancellationToken.None);

            logger.LogInformation(
                "Background job #{Id} finished with status {Status}: {Detail}",
                job.Id,
                succeeded ? BackgroundJobStatuses.Succeeded : BackgroundJobStatuses.Failed,
                succeeded ? summary : error);
        }
        catch (OperationCanceledException) when (!stoppingToken.IsCancellationRequested)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var jobService = scope.ServiceProvider.GetRequiredService<BackgroundJobService>();
            await jobService.CompleteAsync(
                job.Id,
                status: BackgroundJobStatuses.Cancelled,
                resultSummary: "Cancelled by user.",
                errorMessage: null,
                logTail: logQueue.ToList(),
                scraperRunId: null,
                cancellationToken: CancellationToken.None);

            logger.LogInformation("Background job #{Id} cancelled by user.", job.Id);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            logger.LogWarning("Background job #{Id} interrupted by worker shutdown.", job.Id);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unhandled exception while executing background job #{Id}.", job.Id);
            await using var scope = scopeFactory.CreateAsyncScope();
            var jobService = scope.ServiceProvider.GetRequiredService<BackgroundJobService>();
            await jobService.CompleteAsync(
                job.Id,
                status: BackgroundJobStatuses.Failed,
                resultSummary: null,
                errorMessage: ex.Message,
                logTail: logQueue.ToList(),
                scraperRunId: null,
                cancellationToken: CancellationToken.None);
        }
        finally
        {
            jobCts.Cancel();
            try { await watchdogTask; } catch { /* expected */ }
            flushLock.Dispose();
        }
    }

    private async Task RunCancelAndHeartbeatWatchdogAsync(
        long jobId,
        CancellationTokenSource jobCts,
        CancellationToken stoppingToken)
    {
        while (!jobCts.IsCancellationRequested && !stoppingToken.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(CancelPollInterval, jobCts.Token);
                await using var scope = scopeFactory.CreateAsyncScope();
                var svc = scope.ServiceProvider.GetRequiredService<BackgroundJobService>();
                if (await svc.IsCancelRequestedAsync(jobId, stoppingToken))
                {
                    jobCts.Cancel();
                    return;
                }
                await svc.TouchHeartbeatAsync(jobId, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch
            {
                // Keep watching.
            }
        }
    }

    private static async Task<(bool Succeeded, string? Summary, string? Error, long? ScraperRunId)> ExecuteScrapeAndIngestAsync(
        IServiceProvider sp,
        BackgroundJobEntity job,
        Action<string> appendLog,
        Action<string, int?, int?, string?> reportProgress,
        CancellationToken ct)
    {
        var payload = BackgroundJobService.DeserializePayload<ScrapeAndIngestJobPayload>(job.PayloadJson);
        if (payload is null)
            return (false, null, "Invalid ScrapeAndIngest payload.", null);

        var isNhl = string.Equals(payload.Sport, "NHL", StringComparison.OrdinalIgnoreCase);

        if (isNhl)
        {
            var runner = sp.GetRequiredService<NhlScraperRunnerService>();
            var res = await runner.RunScraperAndIngestAsync(
                forceIngest: payload.ForceIngest,
                maxGames: payload.MaxGames,
                onOutputLine: appendLog,
                jobs: payload.Jobs,
                delaySeconds: payload.DelaySeconds,
                triggerType: payload.TriggerType,
                onPhaseProgress: reportProgress,
                cancellationToken: ct);

            if (!res.TryGetValue(out var summary))
                return (false, null, res.TryGetError(out var e) ? e.Description : "NHL scrape failed.", null);

            reportProgress("Syncing Snapshots", null, null, "Updating NHL prediction ledger...");
            await SyncSnapshotsSafeAsync(sp, SportKind.Nhl, ct);
            await MaybeEnqueuePostWaveFollowUpsAsync(sp, isNba: false, recordsUpserted: summary.Ingestion.RecordsUpserted, ct);

            var text = $"Scrape {summary.ScrapeDuration.TotalSeconds:0.0}s · Ingest {summary.Ingestion.Duration.TotalSeconds:0.0}s · {summary.Ingestion.FilesIngested} files · {summary.Ingestion.RecordsUpserted:N0} rows";
            return (true, text, null, summary.RunId);
        }
        else
        {
            var runner = sp.GetRequiredService<NbaScraperRunnerService>();
            var res = await runner.RunScraperAndIngestAsync(
                forceIngest: payload.ForceIngest,
                maxGames: payload.MaxGames,
                onOutputLine: appendLog,
                jobs: payload.Jobs,
                delaySeconds: payload.DelaySeconds,
                triggerType: payload.TriggerType,
                onPhaseProgress: reportProgress,
                cancellationToken: ct);

            if (!res.TryGetValue(out var summary))
                return (false, null, res.TryGetError(out var e) ? e.Description : "NBA scrape failed.", null);

            reportProgress("Syncing Snapshots", null, null, "Updating NBA prediction ledger...");
            await SyncSnapshotsSafeAsync(sp, SportKind.Nba, ct);
            await MaybeEnqueuePostWaveFollowUpsAsync(sp, isNba: true, recordsUpserted: summary.Ingestion.RecordsUpserted, ct);

            var text = $"Scrape {summary.ScrapeDuration.TotalSeconds:0.0}s · Ingest {summary.Ingestion.Duration.TotalSeconds:0.0}s · {summary.Ingestion.FilesIngested} files · {summary.Ingestion.RecordsUpserted:N0} rows";
            return (true, text, null, summary.RunId);
        }
    }

    private static async Task<(bool Succeeded, string? Summary, string? Error, long? ScraperRunId)> ExecuteIngestFromDiskAsync(
        IServiceProvider sp,
        BackgroundJobEntity job,
        Action<string, int?, int?, string?> reportProgress,
        CancellationToken ct)
    {
        var payload = BackgroundJobService.DeserializePayload<IngestFromDiskJobPayload>(job.PayloadJson);
        if (payload is null)
            return (false, null, "Invalid IngestFromDisk payload.", null);

        var isNhl = string.Equals(payload.Sport, "NHL", StringComparison.OrdinalIgnoreCase);
        reportProgress("Ingesting", 0, null, $"Scanning {(isNhl ? "NHL" : "NBA")} manifest...");

        Result<IngestionSummary> res = isNhl
            ? await sp.GetRequiredService<NhlDataIngestionService>().IngestAsync(
                force: payload.Force,
                cancellationToken: ct,
                onProgress: p => reportProgress(
                    "Ingesting",
                    p.FilesProcessed,
                    p.FilesTotal,
                    $"{p.Dataset} · {p.FilesProcessed}/{p.FilesTotal} files · {p.RecordsUpserted:N0} rows"))
            : await sp.GetRequiredService<NbaDataIngestionService>().IngestAsync(
                force: payload.Force,
                cancellationToken: ct,
                onProgress: p => reportProgress(
                    "Ingesting",
                    p.FilesProcessed,
                    p.FilesTotal,
                    $"{p.Dataset} · {p.FilesProcessed}/{p.FilesTotal} files · {p.RecordsUpserted:N0} rows"));

        if (!res.TryGetValue(out var summary))
            return (false, null, res.TryGetError(out var e) ? e.Description : "Disk ingestion failed.", null);

        if (!isNhl && summary.RecordsUpserted > 0)
            await MaybeEnqueuePostWaveFollowUpsAsync(sp, isNba: true, recordsUpserted: summary.RecordsUpserted, ct);

        var text = $"{summary.FilesIngested} file(s) ingested ({summary.FilesSkipped} skipped), {summary.RecordsUpserted:N0} rows in {summary.Duration.TotalSeconds:0.0}s";
        return (true, text, null, null);
    }

    private static async Task<(bool Succeeded, string? Summary, string? Error, long? ScraperRunId)> ExecuteSyncSnapshotsAsync(
        IServiceProvider sp,
        BackgroundJobEntity job,
        Action<string, int?, int?, string?> reportProgress,
        CancellationToken ct)
    {
        var payload = BackgroundJobService.DeserializePayload<SyncSnapshotsJobPayload>(job.PayloadJson);
        var sport = string.Equals(payload?.Sport, "NHL", StringComparison.OrdinalIgnoreCase)
            ? SportKind.Nhl
            : SportKind.Nba;

        reportProgress("Syncing Snapshots", null, null, $"Synchronizing {sport.DisplayName()} predictions...");
        var dna = sp.GetRequiredService<TeamDnaService>();
        var count = await dna.SyncDailyPredictionSnapshotsAsync(sport, ct);

        reportProgress("Refreshing Views", null, null, "Refreshing admin diagnostics view...");
        var diagnostics = sp.GetRequiredService<AdminDiagnosticsService>();
        await diagnostics.TryRefreshMaterializedViewSafeAsync($"SnapshotSync:{sport}", ct);

        return (true, $"{sport.DisplayName()} snapshot sync complete: {count:N0} game(s) synchronized.", null, null);
    }

    private static async Task<(bool Succeeded, string? Summary, string? Error, long? ScraperRunId)> ExecuteUsageRollupAsync(
        IServiceProvider sp,
        BackgroundJobEntity job,
        Action<string, int?, int?, string?> reportProgress,
        CancellationToken ct)
    {
        var payload = BackgroundJobService.DeserializePayload<UsageRollupJobPayload>(job.PayloadJson);
        var retention = payload is { RetentionDays: > 0 } ? payload.RetentionDays : 30;

        reportProgress("Rolling Up Usage", null, null, $"Aggregating & pruning >{retention}d raw events...");
        var usage = sp.GetRequiredService<UsageAnalyticsService>();
        var res = await usage.RollupAndPruneAsync(retention, ct);
        if (!res.TryGetValue(out var summary))
            return (false, null, res.TryGetError(out var e) ? e.Description : "Usage rollup failed.", null);

        return (true, $"{summary.DaysRolledUp} day(s) rolled up, {summary.RawEventsPruned:N0} raw event(s) pruned.", null, null);
    }

    private static async Task<(bool Succeeded, string? Summary, string? Error, long? ScraperRunId)> ExecuteRefreshDiagnosticsAsync(
        IServiceProvider sp,
        Action<string, int?, int?, string?> reportProgress,
        CancellationToken ct)
    {
        reportProgress("Refreshing Views", null, null, "Refreshing admin_diagnostics_mv...");
        var diagnostics = sp.GetRequiredService<AdminDiagnosticsService>();
        await diagnostics.RefreshMaterializedViewAsync(ct);
        return (true, "Materialized admin diagnostics view refreshed.", null, null);
    }

    private static async Task<(bool Succeeded, string? Summary, string? Error, long? ScraperRunId)> ExecuteSelfHealAsync(
        IServiceProvider sp,
        Action<string, int?, int?, string?> reportProgress,
        CancellationToken ct)
    {
        reportProgress("Checking Integrity", null, null, "Scanning diagnostics for missing game data or ungraded snapshots...");
        var svc = sp.GetRequiredService<SelfHealIntegrityService>();
        var res = await svc.RunSweepAsync(ct);
        return res.TryGetValue(out var summary)
            ? (true, summary, null, null)
            : (false, null, res.TryGetError(out var e) ? e.Description : "Self-heal sweep failed.", null);
    }

    private static async Task<(bool Succeeded, string? Summary, string? Error, long? ScraperRunId)> ExecuteDbHousekeepingAsync(
        IServiceProvider sp,
        Action<string, int?, int?, string?> reportProgress,
        CancellationToken ct)
    {
        reportProgress("Housekeeping", null, null, "Pruning old logs, checking proxy, and writing compressed backup...");
        var svc = sp.GetRequiredService<DbHousekeepingService>();
        var res = await svc.RunHousekeepingAsync(ct);
        return res.TryGetValue(out var summary)
            ? (true, summary, null, null)
            : (false, null, res.TryGetError(out var e) ? e.Description : "DB housekeeping failed.", null);
    }

    private static async Task<(bool Succeeded, string? Summary, string? Error, long? ScraperRunId)> ExecuteAnalyticsPrecomputeAsync(
        IServiceProvider sp,
        Action<string, int?, int?, string?> reportProgress,
        CancellationToken ct)
    {
        reportProgress("Precomputing", null, null, "Materializing NBA spatial, quarter DNA, and assist-web snapshots...");
        var svc = sp.GetRequiredService<AnalyticsPrecomputeService>();
        var res = await svc.RunPrecomputeAsync(ct);
        return res.TryGetValue(out var summary)
            ? (true, summary, null, null)
            : (false, null, res.TryGetError(out var e) ? e.Description : "Analytics precompute failed.", null);
    }

    private static async Task<(bool Succeeded, string? Summary, string? Error, long? ScraperRunId)> ExecuteShareCardPrewarmAsync(
        IServiceProvider sp,
        Action<string, int?, int?, string?> reportProgress,
        CancellationToken ct)
    {
        reportProgress("Pre-Warming", null, null, "Pre-rendering key game and Fun Stats PNG share cards...");
        var svc = sp.GetRequiredService<ShareCardPrewarmService>();
        var res = await svc.RunPrewarmAsync(ct);
        return res.TryGetValue(out var summary)
            ? (true, summary, null, null)
            : (false, null, res.TryGetError(out var e) ? e.Description : "Share card pre-warming failed.", null);
    }

    private static async Task<(bool Succeeded, string? Summary, string? Error, long? ScraperRunId)> ExecuteNotableMomentsAsync(
        IServiceProvider sp,
        Action<string, int?, int?, string?> reportProgress,
        CancellationToken ct)
    {
        reportProgress("Detecting Moments", null, null, "Scanning recent NBA & NHL games for upsets, runs, and milestones...");
        var svc = sp.GetRequiredService<NotableMomentsService>();
        var res = await svc.DetectAndPersistAsync(lookbackDays: 10, cancellationToken: ct);
        return res.TryGetValue(out var summary)
            ? (true, summary, null, null)
            : (false, null, res.TryGetError(out var e) ? e.Description : "Notable moments detection failed.", null);
    }

    private static async Task<(bool Succeeded, string? Summary, string? Error, long? ScraperRunId)> ExecuteModelCalibrationAsync(
        IServiceProvider sp,
        Action<string, int?, int?, string?> reportProgress,
        CancellationToken ct)
    {
        reportProgress("Calibrating", null, null, "Computing Brier score, log loss, and reliability curves...");
        var svc = sp.GetRequiredService<ModelCalibrationService>();
        var res = await svc.ComputeAndPersistAllAsync(ct);
        return res.TryGetValue(out var summary)
            ? (true, summary, null, null)
            : (false, null, res.TryGetError(out var e) ? e.Description : "Model calibration failed.", null);
    }

    private static async Task<(bool Succeeded, string? Summary, string? Error, long? ScraperRunId)> ExecuteLiveGamePulseAsync(
        IServiceProvider sp,
        Action<string, int?, int?, string?> reportProgress,
        CancellationToken ct)
    {
        reportProgress("Polling Live Pulse", null, null, "Fetching live NBA & NHL scoreboards and pushing updates...");
        var svc = sp.GetRequiredService<LiveGamePulseService>();
        var res = await svc.PollOnceAsync(forceEvenIfDormant: true, cancellationToken: ct);
        return res.TryGetValue(out var summary)
            ? (true, summary, null, null)
            : (false, null, res.TryGetError(out var e) ? e.Description : "Live game pulse failed.", null);
    }

    private static async Task MaybeEnqueuePostWaveFollowUpsAsync(
        IServiceProvider sp,
        bool isNba,
        int recordsUpserted,
        CancellationToken ct)
    {
        try
        {
            var jobConfigs = sp.GetRequiredService<ScheduledJobConfigService>();
            var jobService = sp.GetRequiredService<BackgroundJobService>();

            if (isNba && recordsUpserted > 0 && await jobConfigs.IsEnabledAsync(ScheduledJobKeys.AnalyticsPrecompute, ct))
            {
                await jobService.EnqueueAsync(
                    jobType: BackgroundJobTypes.AnalyticsPrecompute,
                    lane: BackgroundJobLanes.Heavy,
                    scope: BackgroundJobScopes.System,
                    label: "Pre-Computed Analytics Rollup",
                    payload: new { },
                    requestedBy: "PostIngest",
                    deduplicateExactQueued: true,
                    cancellationToken: ct);
            }

            if (await jobConfigs.IsEnabledAsync(ScheduledJobKeys.ShareCardPrewarm, ct))
            {
                await jobService.EnqueueAsync(
                    jobType: BackgroundJobTypes.ShareCardPrewarm,
                    lane: BackgroundJobLanes.Fast,
                    scope: BackgroundJobScopes.System,
                    label: "Share Card PNG Pre-Warming",
                    payload: new { },
                    requestedBy: "PostWave",
                    deduplicateExactQueued: true,
                    cancellationToken: ct);
            }

            if (await jobConfigs.IsEnabledAsync(ScheduledJobKeys.NotableMoments, ct))
            {
                await jobService.EnqueueAsync(
                    jobType: BackgroundJobTypes.DetectNotableMoments,
                    lane: BackgroundJobLanes.Fast,
                    scope: BackgroundJobScopes.System,
                    label: "Post-Game Notable Moments Detector",
                    payload: new { },
                    requestedBy: "PostWave",
                    deduplicateExactQueued: true,
                    cancellationToken: ct);
            }

            if (await jobConfigs.IsEnabledAsync(ScheduledJobKeys.ModelCalibration, ct))
            {
                await jobService.EnqueueAsync(
                    jobType: BackgroundJobTypes.ModelCalibration,
                    lane: BackgroundJobLanes.Heavy,
                    scope: BackgroundJobScopes.System,
                    label: "Prediction Model Calibration Lab",
                    payload: new { },
                    requestedBy: "PostWave",
                    deduplicateExactQueued: true,
                    cancellationToken: ct);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Non-fatal follow-up enqueue.
        }
    }

    private static async Task SyncSnapshotsSafeAsync(IServiceProvider sp, SportKind sport, CancellationToken ct)
    {
        try
        {
            var dna = sp.GetRequiredService<TeamDnaService>();
            var count = await dna.SyncDailyPredictionSnapshotsAsync(sport, ct);
            if (count > 0)
            {
                var diagnostics = sp.GetRequiredService<AdminDiagnosticsService>();
                await diagnostics.TryRefreshMaterializedViewSafeAsync($"SnapshotSync:{sport}", ct);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Non-fatal post-scrape snapshot sync.
        }
    }
}
