using System.Diagnostics;
using Chalkboard.Core.Common;
using Chalkboard.Data.Nba;
using Microsoft.EntityFrameworkCore;

namespace Chalkboard.Data.Admin;

public sealed class AnalyticsPrecomputeService(
    IDbContextFactory<ChalkboardDbContext> dbFactory,
    PbpAnalyticsService pbpAnalytics)
{
    public async Task<Result<string>> RunPrecomputeAsync(CancellationToken cancellationToken = default)
    {
        var sw = Stopwatch.StartNew();

        string? season;
        await using (var db = await dbFactory.CreateDbContextAsync(cancellationToken))
        {
            season = await db.Games
                .AsNoTracking()
                .OrderByDescending(g => g.Season)
                .Select(g => g.Season)
                .FirstOrDefaultAsync(cancellationToken);
        }

        if (string.IsNullOrWhiteSpace(season))
            return Result.Success("No NBA season data found yet; skipped analytics precompute.");

        var completed = 0;

        var spatialRes = await pbpAnalytics.GetLeagueSpatialSummaryAsync(season, cancellationToken);
        if (spatialRes.TryGetValue(out _)) completed++;

        var quarterRes = await pbpAnalytics.GetLeagueQuarterDnaAsync(season, cancellationToken);
        if (quarterRes.TryGetValue(out _)) completed++;

        var assistRes = await pbpAnalytics.GetLeagueSeasonAssistWebsAsync(season, cancellationToken);
        if (assistRes.TryGetValue(out _)) completed++;

        sw.Stop();
        return Result.Success($"Materialized {completed}/3 NBA PBP analytics snapshots for {season} in {sw.Elapsed.TotalSeconds:0.0}s.");
    }
}
