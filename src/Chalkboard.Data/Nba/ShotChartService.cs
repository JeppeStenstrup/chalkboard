using Chalkboard.Core.Common;
using Microsoft.EntityFrameworkCore;

namespace Chalkboard.Data.Nba;

public sealed record ShotTeamOption(int TeamId, string Abbreviation, string FullName, int ShotCount);

public sealed record ShotPlayerOption(int PlayerId, string PlayerName, int TeamId, int ShotCount);

public sealed record ShotFilterOptions(
    IReadOnlyList<ShotTeamOption> Teams,
    IReadOnlyList<ShotPlayerOption> Players,
    IReadOnlyList<string> Zones);

public sealed record ShotChartFilter(
    int? TeamId = null,
    int? PlayerId = null,
    bool? Made = null,
    string? ShotZoneBasic = null,
    int MaxMarkers = 600);

public sealed record ShotMarkerDto(
    long Id,
    string GameId,
    string GameDate,
    int PlayerId,
    string PlayerName,
    int TeamId,
    int Period,
    int MinutesRemaining,
    int SecondsRemaining,
    string ActionType,
    string ShotType,
    string ShotZoneBasic,
    string ShotZoneArea,
    int ShotDistance,
    int LocX,
    int LocY,
    bool Made);

public sealed record ShotZoneBreakdown(
    string Zone,
    int Made,
    int Attempts,
    double FgPct);

public sealed record ShotChartResult(
    int TotalMatchingShots,
    int MadeCount,
    int MissedCount,
    double FieldGoalPct,
    int ThreePointMade,
    int ThreePointAttempts,
    double ThreePointPct,
    double AverageDistanceFeet,
    IReadOnlyList<ShotMarkerDto> Shots,
    IReadOnlyList<ShotZoneBreakdown> Zones);

public sealed class ShotChartService(IDbContextFactory<ChalkboardDbContext> dbFactory)
{
    public async Task<Result<ShotFilterOptions>> GetFilterOptionsAsync(
        int? teamId = null,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);

        var teamCounts = await dbContext.Shots
            .AsNoTracking()
            .GroupBy(s => s.TeamId)
            .Select(g => new { TeamId = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var teamLookup = await dbContext.Teams
            .AsNoTracking()
            .ToDictionaryAsync(t => t.TeamId, cancellationToken);

        var teams = teamCounts
            .Select(tc =>
            {
                var found = teamLookup.TryGetValue(tc.TeamId, out var t);
                return new ShotTeamOption(
                    TeamId: tc.TeamId,
                    Abbreviation: found && t is not null ? t.Abbreviation : tc.TeamId.ToString(),
                    FullName: found && t is not null ? t.FullName : $"Team {tc.TeamId}",
                    ShotCount: tc.Count);
            })
            .OrderBy(t => t.FullName)
            .ToList();

        var playersQuery = dbContext.Shots.AsNoTracking();
        if (teamId.HasValue)
        {
            playersQuery = playersQuery.Where(s => s.TeamId == teamId.Value);
        }

        var playerRows = await playersQuery
            .GroupBy(s => new { s.PlayerId, s.PlayerName, s.TeamId })
            .Select(g => new
            {
                g.Key.PlayerId,
                g.Key.PlayerName,
                g.Key.TeamId,
                ShotCount = g.Count()
            })
            .ToListAsync(cancellationToken);

        var players = playerRows
            .OrderByDescending(p => p.ShotCount)
            .ThenBy(p => p.PlayerName)
            .Select(p => new ShotPlayerOption(p.PlayerId, p.PlayerName, p.TeamId, p.ShotCount))
            .ToList();

        var zones = await dbContext.Shots
            .AsNoTracking()
            .Select(s => s.ShotZoneBasic)
            .Distinct()
            .OrderBy(z => z)
            .ToListAsync(cancellationToken);

        return Result.Success(new ShotFilterOptions(teams, players, zones));
    }

    public async Task<Result<ShotChartResult>> QueryShotsAsync(
        ShotChartFilter filter,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);

        var query = dbContext.Shots.AsNoTracking();

        if (filter.TeamId.HasValue)
        {
            query = query.Where(s => s.TeamId == filter.TeamId.Value);
        }

        if (filter.PlayerId.HasValue)
        {
            query = query.Where(s => s.PlayerId == filter.PlayerId.Value);
        }

        if (filter.Made.HasValue)
        {
            query = query.Where(s => s.Made == filter.Made.Value);
        }

        if (!string.IsNullOrWhiteSpace(filter.ShotZoneBasic))
        {
            query = query.Where(s => s.ShotZoneBasic == filter.ShotZoneBasic);
        }

        var totalMatching = await query.CountAsync(cancellationToken);
        if (totalMatching == 0)
        {
            return Result.Success(new ShotChartResult(0, 0, 0, 0, 0, 0, 0, 0, [], []));
        }

        var madeCount = await query.CountAsync(s => s.Made, cancellationToken);
        var missedCount = totalMatching - madeCount;
        var fgPct = Math.Round((double)madeCount * 100.0 / totalMatching, 1);

        var threePtQuery = query.Where(s => s.ShotType.Contains("3PT"));
        var threePtAttempts = await threePtQuery.CountAsync(cancellationToken);
        var threePtMade = threePtAttempts > 0
            ? await threePtQuery.CountAsync(s => s.Made, cancellationToken)
            : 0;
        var threePtPct = threePtAttempts > 0
            ? Math.Round((double)threePtMade * 100.0 / threePtAttempts, 1)
            : 0.0;

        var avgDistance = Math.Round(
            await query.AverageAsync(s => (double)s.ShotDistance, cancellationToken),
            1);

        var zoneRows = await query
            .GroupBy(s => s.ShotZoneBasic)
            .Select(g => new
            {
                Zone = g.Key,
                Attempts = g.Count(),
                Made = g.Sum(x => x.Made ? 1 : 0)
            })
            .ToListAsync(cancellationToken);

        var zones = zoneRows
            .OrderByDescending(z => z.Attempts)
            .Select(z => new ShotZoneBreakdown(
                z.Zone,
                z.Made,
                z.Attempts,
                z.Attempts > 0 ? Math.Round((double)z.Made * 100.0 / z.Attempts, 1) : 0.0))
            .ToList();

        var maxMarkers = Math.Clamp(filter.MaxMarkers, 50, 2000);
        var markers = await query
            .OrderByDescending(s => s.GameDate)
            .ThenByDescending(s => s.Id)
            .Take(maxMarkers)
            .Select(s => new ShotMarkerDto(
                s.Id,
                s.GameId,
                s.GameDate,
                s.PlayerId,
                s.PlayerName,
                s.TeamId,
                s.Period,
                s.MinutesRemaining,
                s.SecondsRemaining,
                s.ActionType,
                s.ShotType,
                s.ShotZoneBasic,
                s.ShotZoneArea,
                s.ShotDistance,
                s.LocX,
                s.LocY,
                s.Made))
            .ToListAsync(cancellationToken);

        return Result.Success(new ShotChartResult(
            TotalMatchingShots: totalMatching,
            MadeCount: madeCount,
            MissedCount: missedCount,
            FieldGoalPct: fgPct,
            ThreePointMade: threePtMade,
            ThreePointAttempts: threePtAttempts,
            ThreePointPct: threePtPct,
            AverageDistanceFeet: avgDistance,
            Shots: markers,
            Zones: zones));
    }
}
