using System.Diagnostics;
using Chalkboard.Core.Common;
using Chalkboard.Data.Ingestion;
using Microsoft.EntityFrameworkCore;

namespace Chalkboard.Data.Admin;

public sealed class ShareCardPrewarmService(
    IDbContextFactory<ChalkboardDbContext> dbFactory,
    IngestionOptions options)
{
    public async Task<Result<string>> RunPrewarmAsync(CancellationToken cancellationToken = default)
    {
        var baseUrl = options.WebInternalUrl?.Trim().TrimEnd('/');
        if (string.IsNullOrWhiteSpace(baseUrl))
            return Result.Success("Skipped: Chalkboard__WebInternalUrl not configured.");

        var sw = Stopwatch.StartNew();
        var paths = new List<string>
        {
            "/api/cards/nba/fun-stat/oddities.png",
            "/api/cards/nba/fun-stat/clubs.png"
        };

        if (options.EnableNhl)
            paths.Add("/api/cards/nhl/fun-stat/oddities.png");

        await using (var db = await dbFactory.CreateDbContextAsync(cancellationToken))
        {
            var recentNbaIds = await db.Games
                .AsNoTracking()
                .Where(g => g.HomeScore != null && g.AwayScore != null)
                .OrderByDescending(g => g.GameDate)
                .ThenByDescending(g => g.GameId)
                .Select(g => g.GameId)
                .Take(3)
                .ToListAsync(cancellationToken);

            var upcomingNbaIds = await db.ScheduledGames
                .AsNoTracking()
                .Where(g => g.GameStatus == 1)
                .OrderBy(g => g.GameDate)
                .ThenBy(g => g.GameTimeUtc)
                .Select(g => g.GameId)
                .Take(3)
                .ToListAsync(cancellationToken);

            foreach (var id in recentNbaIds.Concat(upcomingNbaIds).Distinct(StringComparer.Ordinal))
                paths.Add($"/api/cards/nba/game/{Uri.EscapeDataString(id)}/card.png");

            if (options.EnableNhl)
            {
                var recentNhlIds = await db.NhlGames
                    .AsNoTracking()
                    .Where(g => g.GameStatus == 3)
                    .OrderByDescending(g => g.GameDate)
                    .ThenByDescending(g => g.GameId)
                    .Select(g => g.GameId)
                    .Take(2)
                    .ToListAsync(cancellationToken);

                var upcomingNhlIds = await db.NhlGames
                    .AsNoTracking()
                    .Where(g => g.GameStatus == 1)
                    .OrderBy(g => g.GameDate)
                    .ThenBy(g => g.GameTimeUtc)
                    .Select(g => g.GameId)
                    .Take(2)
                    .ToListAsync(cancellationToken);

                foreach (var id in recentNhlIds.Concat(upcomingNhlIds).Distinct(StringComparer.Ordinal))
                    paths.Add($"/api/cards/nhl/game/{Uri.EscapeDataString(id)}/card.png");
            }
        }

        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(12) };
        var warmed = 0;

        foreach (var path in paths)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                using var resp = await http.GetAsync($"{baseUrl}{path}", cancellationToken);
                if (resp.IsSuccessStatusCode)
                    warmed++;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch
            {
                // Individual card failure or unreachable web server is non-fatal.
            }
        }

        sw.Stop();
        return Result.Success($"Pre-warmed {warmed}/{paths.Count} share card PNGs in {sw.Elapsed.TotalSeconds:0.0}s.");
    }
}
