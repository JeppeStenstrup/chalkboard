using System.Text.Json;
using Chalkboard.Core.Admin;
using Chalkboard.Core.Common;
using Chalkboard.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Chalkboard.Data.Admin;

public sealed record ScrapeAndIngestJobPayload(
    string Sport,
    string TriggerType,
    IReadOnlyList<string>? Jobs,
    int MaxGames,
    bool ForceIngest,
    double DelaySeconds);

public sealed record IngestFromDiskJobPayload(
    string Sport,
    bool Force);

public sealed record SyncSnapshotsJobPayload(
    string Sport);

public sealed record UsageRollupJobPayload(
    int RetentionDays);

public sealed class BackgroundJobService(
    IDbContextFactory<ChalkboardDbContext> dbFactory)
{
    public const string NotifyChannel = "chalkboard_jobs";
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    public static string DetermineLane(string jobType, string? triggerType = null, bool forceIngest = false)
    {
        if (string.Equals(jobType, BackgroundJobTypes.IngestFromDisk, StringComparison.OrdinalIgnoreCase))
            return BackgroundJobLanes.Heavy;

        if (string.Equals(jobType, BackgroundJobTypes.ScrapeAndIngest, StringComparison.OrdinalIgnoreCase))
        {
            if (forceIngest
                || string.Equals(triggerType, "Backfill", StringComparison.OrdinalIgnoreCase)
                || string.Equals(triggerType, "NightlyFull", StringComparison.OrdinalIgnoreCase)
                || string.Equals(triggerType, "Manual", StringComparison.OrdinalIgnoreCase))
            {
                return BackgroundJobLanes.Heavy;
            }
        }

        return BackgroundJobLanes.Fast;
    }

    public async Task<Result<BackgroundJobDto>> EnqueueAsync(
        string jobType,
        string lane,
        string scope,
        string label,
        object payload,
        string requestedBy,
        bool deduplicateExactQueued = true,
        CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

        var normalizedScope = NormalizeScope(scope);
        var trimmedLabel = Truncate(label.Trim(), 160) ?? jobType;

        if (deduplicateExactQueued)
        {
            var alreadyQueued = await db.BackgroundJobs
                .AsNoTracking()
                .AnyAsync(j =>
                    j.Status == BackgroundJobStatuses.Queued
                    && j.JobType == jobType
                    && j.Scope == normalizedScope
                    && j.Label == trimmedLabel,
                    cancellationToken);

            if (alreadyQueued)
            {
                return Result.Failure<BackgroundJobDto>(
                    Error.Conflict("Jobs.AlreadyQueued", $"'{trimmedLabel}' is already queued."));
            }
        }

        var entity = new BackgroundJobEntity
        {
            JobType = jobType,
            Lane = lane,
            Scope = normalizedScope,
            Label = trimmedLabel,
            PayloadJson = JsonSerializer.Serialize(payload, JsonOpts),
            Status = BackgroundJobStatuses.Queued,
            Phase = "Queued",
            RequestedBy = Truncate(string.IsNullOrWhiteSpace(requestedBy) ? "System" : requestedBy.Trim(), 64) ?? "System",
            RequestedUtc = DateTime.UtcNow
        };

        db.BackgroundJobs.Add(entity);
        await db.SaveChangesAsync(cancellationToken);

        await NotifyChannelAsync(db, entity.Id.ToString(), cancellationToken);

        var queuePos = await db.BackgroundJobs
            .AsNoTracking()
            .CountAsync(j =>
                j.Status == BackgroundJobStatuses.Queued
                && (j.RequestedUtc < entity.RequestedUtc || (j.RequestedUtc == entity.RequestedUtc && j.Id <= entity.Id)),
                cancellationToken);

        return Result.Success(ToDto(entity, queuePos));
    }

    public async Task<BackgroundJobEntity?> ClaimNextJobAsync(
        string lane,
        string workerInstance,
        CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);

        var conn = (NpgsqlConnection)db.Database.GetDbConnection();

        await using (var lockCmd = new NpgsqlCommand("SELECT pg_advisory_xact_lock(hashtext('chalkboard_job_claim'));", conn))
        {
            await lockCmd.ExecuteNonQueryAsync(cancellationToken);
        }

        long? claimedId = null;
        const string claimSql = """
            WITH candidate AS (
                SELECT j."Id"
                FROM "BackgroundJobs" j
                WHERE j."Status" = 'Queued'
                  AND j."Lane" = @lane
                  AND NOT EXISTS (
                      SELECT 1
                      FROM "BackgroundJobs" r
                      WHERE r."Status" = 'Running'
                        AND r."Scope" = j."Scope"
                  )
                ORDER BY j."RequestedUtc" ASC, j."Id" ASC
                LIMIT 1
                FOR UPDATE SKIP LOCKED
            )
            UPDATE "BackgroundJobs" target
            SET "Status" = 'Running',
                "StartedUtc" = @now,
                "HeartbeatUtc" = @now,
                "WorkerInstance" = @worker,
                "Phase" = 'Starting'
            FROM candidate
            WHERE target."Id" = candidate."Id"
            RETURNING target."Id";
            """;

        await using (var cmd = new NpgsqlCommand(claimSql, conn))
        {
            cmd.Parameters.AddWithValue("lane", lane);
            cmd.Parameters.AddWithValue("now", DateTime.UtcNow);
            cmd.Parameters.AddWithValue("worker", Truncate(workerInstance, 80) ?? "worker");
            var scalar = await cmd.ExecuteScalarAsync(cancellationToken);
            if (scalar is long id)
                claimedId = id;
        }

        await tx.CommitAsync(cancellationToken);

        if (!claimedId.HasValue)
            return null;

        return await db.BackgroundJobs
            .AsNoTracking()
            .FirstOrDefaultAsync(j => j.Id == claimedId.Value, cancellationToken);
    }

    public async Task UpdateProgressAsync(
        long jobId,
        string phase,
        int? current,
        int? total,
        string? detail,
        IReadOnlyList<string>? logTail,
        CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var now = DateTime.UtcNow;
        var truncatedPhase = Truncate(phase, 48);
        var truncatedDetail = Truncate(detail, 240);

        if (logTail is not null)
        {
            var logText = Truncate(string.Join("\n", logTail), 12000);
            await db.BackgroundJobs
                .Where(j => j.Id == jobId && j.Status == BackgroundJobStatuses.Running)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(j => j.Phase, truncatedPhase)
                    .SetProperty(j => j.ProgressCurrent, current)
                    .SetProperty(j => j.ProgressTotal, total)
                    .SetProperty(j => j.ProgressDetail, truncatedDetail)
                    .SetProperty(j => j.LogTail, logText)
                    .SetProperty(j => j.HeartbeatUtc, now),
                    cancellationToken);
        }
        else
        {
            await db.BackgroundJobs
                .Where(j => j.Id == jobId && j.Status == BackgroundJobStatuses.Running)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(j => j.Phase, truncatedPhase)
                    .SetProperty(j => j.ProgressCurrent, current)
                    .SetProperty(j => j.ProgressTotal, total)
                    .SetProperty(j => j.ProgressDetail, truncatedDetail)
                    .SetProperty(j => j.HeartbeatUtc, now),
                    cancellationToken);
        }
    }

    public async Task TouchHeartbeatAsync(long jobId, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await db.BackgroundJobs
            .Where(j => j.Id == jobId && j.Status == BackgroundJobStatuses.Running)
            .ExecuteUpdateAsync(s => s.SetProperty(j => j.HeartbeatUtc, DateTime.UtcNow), cancellationToken);
    }

    public async Task<bool> IsCancelRequestedAsync(long jobId, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.BackgroundJobs
            .AsNoTracking()
            .Where(j => j.Id == jobId)
            .Select(j => j.CancelRequested)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task CompleteAsync(
        long jobId,
        string status,
        string? resultSummary,
        string? errorMessage,
        IReadOnlyList<string>? logTail,
        long? scraperRunId,
        CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var now = DateTime.UtcNow;
        var summaryText = Truncate(resultSummary, 500);
        var errorText = Truncate(errorMessage, 1000);
        var logText = logTail is { Count: > 0 } ? Truncate(string.Join("\n", logTail), 12000) : null;

        await db.BackgroundJobs
            .Where(j => j.Id == jobId)
            .ExecuteUpdateAsync(s => s
                .SetProperty(j => j.Status, status)
                .SetProperty(j => j.Phase, status)
                .SetProperty(j => j.FinishedUtc, now)
                .SetProperty(j => j.HeartbeatUtc, now)
                .SetProperty(j => j.ResultSummary, summaryText)
                .SetProperty(j => j.ErrorMessage, errorText)
                .SetProperty(j => j.LogTail, j => logText ?? j.LogTail)
                .SetProperty(j => j.ScraperRunId, j => scraperRunId ?? j.ScraperRunId),
                cancellationToken);

        await NotifyChannelAsync(db, $"done:{jobId}", cancellationToken);
    }

    public async Task<Result> RequestCancelAsync(long jobId, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var job = await db.BackgroundJobs.FirstOrDefaultAsync(j => j.Id == jobId, cancellationToken);
        if (job is null)
            return Result.Failure(Error.NotFound("Jobs.NotFound", $"Background job #{jobId} not found."));

        if (string.Equals(job.Status, BackgroundJobStatuses.Queued, StringComparison.OrdinalIgnoreCase))
        {
            var now = DateTime.UtcNow;
            job.Status = BackgroundJobStatuses.Cancelled;
            job.Phase = BackgroundJobStatuses.Cancelled;
            job.CancelRequested = true;
            job.FinishedUtc = now;
            job.ResultSummary = "Cancelled before start.";
            await db.SaveChangesAsync(cancellationToken);
            return Result.Success();
        }

        if (string.Equals(job.Status, BackgroundJobStatuses.Running, StringComparison.OrdinalIgnoreCase))
        {
            job.CancelRequested = true;
            await db.SaveChangesAsync(cancellationToken);
            await NotifyChannelAsync(db, $"cancel:{jobId}", cancellationToken);
            return Result.Success();
        }

        return Result.Failure(Error.Conflict("Jobs.AlreadyFinished", $"Job #{jobId} is already {job.Status}."));
    }

    public async Task<int> RecoverOrphanedJobsAsync(
        IReadOnlyList<string> lanes,
        TimeSpan staleAfter,
        CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var now = DateTime.UtcNow;
        var cutoff = now - staleAfter;

        return await db.BackgroundJobs
            .Where(j =>
                j.Status == BackgroundJobStatuses.Running
                && lanes.Contains(j.Lane)
                && (j.HeartbeatUtc == null || j.HeartbeatUtc < cutoff))
            .ExecuteUpdateAsync(s => s
                .SetProperty(j => j.Status, BackgroundJobStatuses.Failed)
                .SetProperty(j => j.Phase, BackgroundJobStatuses.Failed)
                .SetProperty(j => j.FinishedUtc, now)
                .SetProperty(j => j.ErrorMessage, "Worker restarted or lost heartbeat."),
                cancellationToken);
    }

    public async Task<Result<AdminOperationsSnapshotDto>> GetOperationsSnapshotAsync(
        CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var now = DateTime.UtcNow;

        var activeEntities = await db.BackgroundJobs
            .AsNoTracking()
            .Where(j => j.Status == BackgroundJobStatuses.Running || j.Status == BackgroundJobStatuses.Queued)
            .OrderBy(j => j.Status == BackgroundJobStatuses.Running ? 0 : 1)
            .ThenBy(j => j.RequestedUtc)
            .ThenBy(j => j.Id)
            .ToListAsync(cancellationToken);

        var finishedEntities = await db.BackgroundJobs
            .AsNoTracking()
            .Where(j =>
                j.Status == BackgroundJobStatuses.Succeeded
                || j.Status == BackgroundJobStatuses.Failed
                || j.Status == BackgroundJobStatuses.Cancelled)
            .OrderByDescending(j => j.FinishedUtc ?? j.RequestedUtc)
            .Take(15)
            .ToListAsync(cancellationToken);

        var queueIndex = 0;
        var activeDtos = new List<BackgroundJobDto>(activeEntities.Count);
        foreach (var e in activeEntities)
        {
            var pos = string.Equals(e.Status, BackgroundJobStatuses.Queued, StringComparison.OrdinalIgnoreCase)
                ? ++queueIndex
                : 0;
            activeDtos.Add(ToDto(e, pos));
        }

        var finishedDtos = finishedEntities.Select(e => ToDto(e, 0)).ToList();

        var scopeStates = new Dictionary<string, AdminJobState>(StringComparer.OrdinalIgnoreCase);
        foreach (var scope in new[] { BackgroundJobScopes.Nba, BackgroundJobScopes.Nhl, BackgroundJobScopes.System })
        {
            scopeStates[scope] = ComputeScopeState(scope, activeDtos, finishedDtos, now);
        }

        return Result.Success(new AdminOperationsSnapshotDto(
            ActiveJobs: activeDtos,
            RecentFinishedJobs: finishedDtos,
            ScopeStates: scopeStates,
            GeneratedUtc: now));
    }

    public static T? DeserializePayload<T>(string json) =>
        JsonSerializer.Deserialize<T>(json, JsonOpts);

    private static AdminJobState ComputeScopeState(
        string scope,
        IReadOnlyList<BackgroundJobDto> active,
        IReadOnlyList<BackgroundJobDto> finished,
        DateTime nowUtc)
    {
        var running = active.FirstOrDefault(j =>
            string.Equals(j.Scope, scope, StringComparison.OrdinalIgnoreCase)
            && string.Equals(j.Status, BackgroundJobStatuses.Running, StringComparison.OrdinalIgnoreCase));
        if (running is not null)
        {
            return new AdminJobState.Running(
                JobId: running.Id,
                Scope: scope,
                JobType: running.JobType,
                Label: running.Label,
                Phase: running.Phase ?? "Running",
                ProgressCurrent: running.ProgressCurrent,
                ProgressTotal: running.ProgressTotal,
                ProgressDetail: running.ProgressDetail,
                StartedUtc: running.StartedUtc ?? running.RequestedUtc,
                LogTail: running.LogTail,
                CancelRequested: running.CancelRequested);
        }

        var queued = active.FirstOrDefault(j =>
            string.Equals(j.Scope, scope, StringComparison.OrdinalIgnoreCase)
            && string.Equals(j.Status, BackgroundJobStatuses.Queued, StringComparison.OrdinalIgnoreCase));
        if (queued is not null)
        {
            return new AdminJobState.Queued(
                JobId: queued.Id,
                Scope: scope,
                JobType: queued.JobType,
                Label: queued.Label,
                RequestedUtc: queued.RequestedUtc,
                QueuePosition: queued.QueuePosition,
                CancelRequested: queued.CancelRequested);
        }

        var recent = finished.FirstOrDefault(j =>
            string.Equals(j.Scope, scope, StringComparison.OrdinalIgnoreCase)
            && j.FinishedUtc.HasValue
            && (nowUtc - DateTime.SpecifyKind(j.FinishedUtc.Value, DateTimeKind.Utc)) <= TimeSpan.FromMinutes(10));

        if (recent is not null)
        {
            if (string.Equals(recent.Status, BackgroundJobStatuses.Failed, StringComparison.OrdinalIgnoreCase))
            {
                return new AdminJobState.Failed(
                    JobId: recent.Id,
                    Scope: scope,
                    JobType: recent.JobType,
                    Label: recent.Label,
                    Error: recent.ErrorMessage ?? "Job failed.",
                    FinishedUtc: recent.FinishedUtc!.Value);
            }

            if (string.Equals(recent.Status, BackgroundJobStatuses.Succeeded, StringComparison.OrdinalIgnoreCase))
            {
                return new AdminJobState.Completed(
                    JobId: recent.Id,
                    Scope: scope,
                    JobType: recent.JobType,
                    Label: recent.Label,
                    Summary: recent.ResultSummary ?? "Completed.",
                    Duration: recent.Duration ?? TimeSpan.Zero,
                    FinishedUtc: recent.FinishedUtc!.Value);
            }
        }

        return new AdminJobState.Idle(scope);
    }

    private static BackgroundJobDto ToDto(BackgroundJobEntity e, int queuePosition)
    {
        var lines = string.IsNullOrWhiteSpace(e.LogTail)
            ? []
            : e.LogTail.Split('\n', StringSplitOptions.RemoveEmptyEntries);

        return new BackgroundJobDto(
            Id: e.Id,
            JobType: e.JobType,
            Lane: e.Lane,
            Scope: e.Scope,
            Label: e.Label,
            Status: e.Status,
            Phase: e.Phase,
            ProgressCurrent: e.ProgressCurrent,
            ProgressTotal: e.ProgressTotal,
            ProgressDetail: e.ProgressDetail,
            LogTail: lines,
            RequestedBy: e.RequestedBy,
            RequestedUtc: e.RequestedUtc,
            StartedUtc: e.StartedUtc,
            FinishedUtc: e.FinishedUtc,
            HeartbeatUtc: e.HeartbeatUtc,
            WorkerInstance: e.WorkerInstance,
            CancelRequested: e.CancelRequested,
            ErrorMessage: e.ErrorMessage,
            ResultSummary: e.ResultSummary,
            ScraperRunId: e.ScraperRunId,
            QueuePosition: queuePosition);
    }

    private static async Task NotifyChannelAsync(ChalkboardDbContext db, string payload, CancellationToken ct)
    {
        try
        {
            await db.Database.ExecuteSqlRawAsync(
                "SELECT pg_notify({0}, {1});",
                [NotifyChannel, payload],
                ct);
        }
        catch
        {
            // Non-fatal: workers also poll on a 5-second fallback timer.
        }
    }

    private static string NormalizeScope(string scope) =>
        scope.Trim().ToUpperInvariant() switch
        {
            "NBA" => BackgroundJobScopes.Nba,
            "NHL" => BackgroundJobScopes.Nhl,
            _ => BackgroundJobScopes.System
        };

    private static string? Truncate(string? value, int maxLen) =>
        string.IsNullOrEmpty(value) || value.Length <= maxLen
            ? value
            : value[..maxLen];
}
