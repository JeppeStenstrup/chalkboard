using Chalkboard.Core.Admin;
using Chalkboard.Core.Common;
using Chalkboard.Data.Ingestion;
using Microsoft.EntityFrameworkCore;

namespace Chalkboard.Data.Admin;

public sealed class SelfHealIntegrityService(
    IDbContextFactory<ChalkboardDbContext> dbFactory,
    AdminDiagnosticsService diagnostics,
    BackgroundJobService backgroundJobs,
    IngestionOptions options)
{
    private const int MaxDailyAttemptsPerScope = 2;

    public async Task<Result<string>> RunSweepAsync(CancellationToken cancellationToken = default)
    {
        await diagnostics.TryRefreshMaterializedViewSafeAsync("SelfHealSweep", cancellationToken);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

        var snap = await db.AdminDiagnosticsView
            .AsNoTracking()
            .FirstOrDefaultAsync(cancellationToken);

        if (snap is null)
            return Result.Success("No diagnostics snapshot available yet; skipping self-heal sweep.");

        var sinceUtc = DateTime.UtcNow.AddHours(-24);
        var recentHeals = await db.BackgroundJobs
            .AsNoTracking()
            .Where(j => j.RequestedBy == "SelfHeal" && j.RequestedUtc >= sinceUtc)
            .Select(j => new { j.Scope, j.JobType })
            .ToListAsync(cancellationToken);

        var nbaScrapeHeals = recentHeals.Count(x =>
            string.Equals(x.Scope, BackgroundJobScopes.Nba, StringComparison.OrdinalIgnoreCase)
            && string.Equals(x.JobType, BackgroundJobTypes.ScrapeAndIngest, StringComparison.OrdinalIgnoreCase));
        var nhlScrapeHeals = recentHeals.Count(x =>
            string.Equals(x.Scope, BackgroundJobScopes.Nhl, StringComparison.OrdinalIgnoreCase)
            && string.Equals(x.JobType, BackgroundJobTypes.ScrapeAndIngest, StringComparison.OrdinalIgnoreCase));

        var actions = new List<string>();
        var skipped = new List<string>();

        if (snap.PastDueUngradedPredictions > 0)
        {
            var ungradedSports = await db.GamePredictionSnapshots
                .AsNoTracking()
                .Where(s => !s.IsGraded)
                .Select(s => s.Sport)
                .Distinct()
                .ToListAsync(cancellationToken);

            foreach (var sportRaw in ungradedSports)
            {
                var isNhl = string.Equals(sportRaw, "NHL", StringComparison.OrdinalIgnoreCase);
                if (isNhl && !options.EnableNhl)
                    continue;

                var scope = isNhl ? BackgroundJobScopes.Nhl : BackgroundJobScopes.Nba;
                var res = await backgroundJobs.EnqueueAsync(
                    jobType: BackgroundJobTypes.SyncSnapshots,
                    lane: BackgroundJobLanes.Fast,
                    scope: scope,
                    label: $"{scope} Self-Heal Snapshot Sync",
                    payload: new SyncSnapshotsJobPayload(scope),
                    requestedBy: "SelfHeal",
                    deduplicateExactQueued: true,
                    cancellationToken: cancellationToken);

                if (res.TryGetValue(out _))
                    actions.Add($"{scope} snapshot sync ({snap.PastDueUngradedPredictions} past-due)");
            }
        }

        if (snap.CompletedNbaGames > 0 && (snap.NbaMissingPbp > 0 || snap.NbaMissingLogs > 0 || snap.NbaMissingShots > 0))
        {
            if (nbaScrapeHeals >= MaxDailyAttemptsPerScope)
            {
                skipped.Add($"NBA gaps ({snap.NbaMissingPbp} pbp/{snap.NbaMissingLogs} logs/{snap.NbaMissingShots} shots) at daily cap ({MaxDailyAttemptsPerScope})");
            }
            else
            {
                var res = await backgroundJobs.EnqueueAsync(
                    jobType: BackgroundJobTypes.ScrapeAndIngest,
                    lane: BackgroundJobLanes.Heavy,
                    scope: BackgroundJobScopes.Nba,
                    label: "NBA Self-Heal Backfill",
                    payload: new ScrapeAndIngestJobPayload(
                        Sport: BackgroundJobScopes.Nba,
                        TriggerType: "SelfHeal",
                        Jobs: ["schedule", "pbp", "player_stats", "shots"],
                        MaxGames: 25,
                        ForceIngest: false,
                        DelaySeconds: 0.25),
                    requestedBy: "SelfHeal",
                    deduplicateExactQueued: true,
                    cancellationToken: cancellationToken);

                if (res.TryGetValue(out _))
                    actions.Add($"NBA backfill ({snap.NbaMissingPbp} pbp/{snap.NbaMissingLogs} logs/{snap.NbaMissingShots} shots)");
            }
        }

        if (options.EnableNhl && snap.CompletedNhlGames > 0 && (snap.NhlMissingPbp > 0 || snap.NhlMissingLogs > 0 || snap.NhlMissingShots > 0))
        {
            if (nhlScrapeHeals >= MaxDailyAttemptsPerScope)
            {
                skipped.Add($"NHL gaps ({snap.NhlMissingPbp} pbp/{snap.NhlMissingLogs} logs/{snap.NhlMissingShots} shots) at daily cap ({MaxDailyAttemptsPerScope})");
            }
            else
            {
                var res = await backgroundJobs.EnqueueAsync(
                    jobType: BackgroundJobTypes.ScrapeAndIngest,
                    lane: BackgroundJobLanes.Heavy,
                    scope: BackgroundJobScopes.Nhl,
                    label: "NHL Self-Heal Backfill",
                    payload: new ScrapeAndIngestJobPayload(
                        Sport: BackgroundJobScopes.Nhl,
                        TriggerType: "SelfHeal",
                        Jobs: ["schedule", "pbp", "game_logs"],
                        MaxGames: 30,
                        ForceIngest: false,
                        DelaySeconds: 0.4),
                    requestedBy: "SelfHeal",
                    deduplicateExactQueued: true,
                    cancellationToken: cancellationToken);

                if (res.TryGetValue(out _))
                    actions.Add($"NHL backfill ({snap.NhlMissingPbp} pbp/{snap.NhlMissingLogs} logs/{snap.NhlMissingShots} shots)");
            }
        }

        if (actions.Count == 0 && skipped.Count == 0)
            return Result.Success("All integrity checks clean; 0 repair jobs needed.");

        var parts = new List<string>();
        if (actions.Count > 0)
            parts.Add($"Enqueued {actions.Count} repair(s): {string.Join(", ", actions)}");
        if (skipped.Count > 0)
            parts.Add($"Skipped: {string.Join("; ", skipped)}");

        return Result.Success(string.Join(" · ", parts));
    }
}
