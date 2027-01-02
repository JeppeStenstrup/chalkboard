using Chalkboard.Core.Admin;
using Chalkboard.Core.Common;
using Chalkboard.Data.Entities;
using Chalkboard.Data.Ingestion;
using Microsoft.EntityFrameworkCore;

namespace Chalkboard.Data.Admin;

public sealed class ScheduledJobConfigService(
    IDbContextFactory<ChalkboardDbContext> dbFactory,
    IngestionOptions options)
{
    public async Task EnsureSeededAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

        var existingKeys = await db.ScheduledJobConfigs
            .AsNoTracking()
            .Select(x => x.Key)
            .ToHashSetAsync(StringComparer.OrdinalIgnoreCase, cancellationToken);

        var now = DateTime.UtcNow;
        var added = false;

        foreach (var def in ScheduledJobCatalog.All)
        {
            if (existingKeys.Contains(def.Key))
                continue;

            db.ScheduledJobConfigs.Add(new ScheduledJobConfigEntity
            {
                Key = def.Key,
                IsEnabled = def.DefaultEnabled,
                UpdatedUtc = now,
                UpdatedBy = "System"
            });
            added = true;
        }

        if (added)
        {
            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                // Concurrent startup seed is benign.
            }
        }
    }

    public async Task<bool> IsEnabledAsync(string key, CancellationToken cancellationToken = default)
    {
        var defaultEnabled = ScheduledJobCatalog.TryGet(key, out var def) && def is not null
            ? def.DefaultEnabled
            : true;

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var entity = await db.ScheduledJobConfigs
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Key == key, cancellationToken);

        return entity?.IsEnabled ?? defaultEnabled;
    }

    public async Task<Result> SetEnabledAsync(
        string key,
        bool isEnabled,
        string? updatedBy,
        CancellationToken cancellationToken = default)
    {
        if (!ScheduledJobCatalog.IsValidKey(key))
        {
            return Result.Failure(Error.BadRequest("ScheduledJob.InvalidKey", $"Unknown scheduled job key '{key}'."));
        }

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var now = DateTime.UtcNow;
        var actor = string.IsNullOrWhiteSpace(updatedBy) ? "Admin" : updatedBy.Trim();
        if (actor.Length > 64) actor = actor[..64];

        var entity = await db.ScheduledJobConfigs.FirstOrDefaultAsync(x => x.Key == key, cancellationToken);
        if (entity is null)
        {
            db.ScheduledJobConfigs.Add(new ScheduledJobConfigEntity
            {
                Key = key,
                IsEnabled = isEnabled,
                UpdatedUtc = now,
                UpdatedBy = actor
            });
        }
        else
        {
            entity.IsEnabled = isEnabled;
            entity.UpdatedUtc = now;
            entity.UpdatedBy = actor;
        }

        // Keep ScraperScheduleStates.IsAutoSchedulePaused in sync for NBA/NHL dynamic wave jobs.
        if (string.Equals(key, ScheduledJobKeys.NbaDynamicWaves, StringComparison.OrdinalIgnoreCase)
            || string.Equals(key, ScheduledJobKeys.NhlDynamicWaves, StringComparison.OrdinalIgnoreCase))
        {
            var sportCode = string.Equals(key, ScheduledJobKeys.NhlDynamicWaves, StringComparison.OrdinalIgnoreCase)
                ? "NHL"
                : "NBA";
            var schedState = await db.ScraperScheduleStates
                .FirstOrDefaultAsync(s => s.Sport == sportCode, cancellationToken);
            if (schedState is null)
            {
                db.ScraperScheduleStates.Add(new ScraperScheduleStateEntity
                {
                    Sport = sportCode,
                    IsAutoSchedulePaused = !isEnabled,
                    UpdatedUtc = now
                });
            }
            else
            {
                schedState.IsAutoSchedulePaused = !isEnabled;
                schedState.UpdatedUtc = now;
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    public async Task<DateTime?> GetLastJobActivityUtcAsync(
        string jobType,
        CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.BackgroundJobs
            .AsNoTracking()
            .Where(j => j.JobType == jobType)
            .OrderByDescending(j => j.FinishedUtc ?? j.RequestedUtc)
            .Select(j => (DateTime?)(j.FinishedUtc ?? j.RequestedUtc))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<Result<IReadOnlyList<ScheduledJobAdminRowDto>>> GetAllForAdminAsync(
        CancellationToken cancellationToken = default)
    {
        await EnsureSeededAsync(cancellationToken);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

        var configs = await db.ScheduledJobConfigs
            .AsNoTracking()
            .ToDictionaryAsync(x => x.Key, StringComparer.OrdinalIgnoreCase, cancellationToken);

        var scheduleStates = await db.ScraperScheduleStates
            .AsNoTracking()
            .ToDictionaryAsync(x => x.Sport, StringComparer.OrdinalIgnoreCase, cancellationToken);

        var recentJobs = await db.BackgroundJobs
            .AsNoTracking()
            .OrderByDescending(j => j.RequestedUtc)
            .Take(120)
            .Select(j => new
            {
                j.Id,
                j.JobType,
                j.Scope,
                j.Status,
                j.RequestedUtc,
                j.StartedUtc,
                j.FinishedUtc,
                j.ResultSummary,
                j.ErrorMessage
            })
            .ToListAsync(cancellationToken);

        var nowUtc = DateTime.UtcNow;
        var latestHeartbeatUtc = scheduleStates.Values
            .Where(s => s.LastHeartbeatUtc.HasValue)
            .Select(s => DateTime.SpecifyKind(s.LastHeartbeatUtc!.Value, DateTimeKind.Utc))
            .OrderByDescending(t => t)
            .FirstOrDefault();
        var workerOnline = latestHeartbeatUtc != default && (nowUtc - latestHeartbeatUtc) <= TimeSpan.FromMinutes(5);

        var rows = new List<ScheduledJobAdminRowDto>(ScheduledJobCatalog.All.Count);
        foreach (var def in ScheduledJobCatalog.All.OrderBy(x => x.SortOrder))
        {
            configs.TryGetValue(def.Key, out var cfg);
            var isWaveJob = string.Equals(def.Key, ScheduledJobKeys.NbaDynamicWaves, StringComparison.OrdinalIgnoreCase)
                || string.Equals(def.Key, ScheduledJobKeys.NhlDynamicWaves, StringComparison.OrdinalIgnoreCase);

            scheduleStates.TryGetValue(def.Scope, out var schedState);
            var cfgEnabled = cfg?.IsEnabled ?? def.DefaultEnabled;
            var isEnabled = isWaveJob
                ? cfgEnabled && !(schedState?.IsAutoSchedulePaused ?? false)
                : cfgEnabled;

            var latest = recentJobs.FirstOrDefault(j =>
                string.Equals(j.JobType, def.JobType, StringComparison.OrdinalIgnoreCase)
                && string.Equals(j.Scope, def.Scope, StringComparison.OrdinalIgnoreCase));

            double? durationSec = latest is { StartedUtc: not null, FinishedUtc: not null }
                ? Math.Round((latest.FinishedUtc.Value - latest.StartedUtc.Value).TotalSeconds, 1)
                : null;

            DateTime? nextRunUtc = null;
            string? nextRunLabel = null;

            if (!isEnabled)
            {
                nextRunLabel = "Paused";
            }
            else if (!options.EnableAutoScheduler)
            {
                nextRunLabel = "Scheduler off";
            }
            else if (isWaveJob)
            {
                if (schedState is not null)
                {
                    nextRunUtc = schedState.NextRunUtc;
                    nextRunLabel = schedState.NextRunLabel;
                }
            }
            else if (string.Equals(def.Key, ScheduledJobKeys.LiveGamePulse, StringComparison.OrdinalIgnoreCase))
            {
                nextRunLabel = workerOnline ? "Active game windows (75s)" : "Worker offline";
            }
            else if (def.IntervalMinutes.HasValue)
            {
                var baseTime = latest?.FinishedUtc ?? latest?.RequestedUtc;
                if (baseTime.HasValue)
                {
                    var candidate = DateTime.SpecifyKind(baseTime.Value, DateTimeKind.Utc)
                        .AddMinutes(def.IntervalMinutes.Value);
                    if (candidate <= nowUtc && !workerOnline)
                    {
                        nextRunLabel = "Worker offline";
                    }
                    else
                    {
                        nextRunUtc = candidate;
                        nextRunLabel = $"Scheduled ({def.CadenceLabel})";
                    }
                }
                else if (!workerOnline)
                {
                    nextRunLabel = "Worker offline";
                }
                else
                {
                    nextRunUtc = nowUtc.AddMinutes(1);
                    nextRunLabel = "Initial scheduled run";
                }
            }

            rows.Add(new ScheduledJobAdminRowDto(
                Key: def.Key,
                DisplayName: def.DisplayName,
                Description: def.Description,
                Scope: def.Scope,
                Lane: def.Lane,
                CadenceLabel: def.CadenceLabel,
                JobType: def.JobType,
                CanRunManually: def.CanRunManually,
                IsEnabled: isEnabled,
                UpdatedUtc: cfg?.UpdatedUtc,
                UpdatedBy: cfg?.UpdatedBy,
                LastRunJobId: latest?.Id,
                LastRunStatus: latest?.Status,
                LastRunUtc: latest?.FinishedUtc ?? latest?.StartedUtc ?? latest?.RequestedUtc,
                LastRunDurationSeconds: durationSec,
                LastRunSummary: latest?.ResultSummary,
                LastRunError: latest?.ErrorMessage,
                NextRunUtc: nextRunUtc,
                NextRunLabel: nextRunLabel));
        }

        return Result.Success<IReadOnlyList<ScheduledJobAdminRowDto>>(rows);
    }
}
