using Chalkboard.Core.Common;
using Chalkboard.Core.Nba;
using Microsoft.EntityFrameworkCore;

namespace Chalkboard.Data.Nba;

public sealed class PbpAnalyticsService(
    ChalkboardDbContext dbContext,
    PbpAnalyticsCache cache)
{
    public async Task<Result<LeagueSpatialSummaryDto>> GetLeagueSpatialSummaryAsync(
        string season,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(season))
        {
            return Result.Failure<LeagueSpatialSummaryDto>(
                Error.BadRequest("PbpAnalytics.InvalidSeason", "Season is required."));
        }

        var pbpCount = await dbContext.PlayByPlayEvents
            .AsNoTracking()
            .CountAsync(e => e.Game != null && e.Game.Season == season, cancellationToken);

        if (cache.TryGetSpatial(season, pbpCount, out var cached) && cached is not null)
        {
            return Result.Success(cached);
        }

        var rawShots = await dbContext.PlayByPlayEvents
            .AsNoTracking()
            .Where(e => e.Game != null
                        && e.Game.Season == season
                        && e.IsFieldGoal
                        && e.TeamAbbreviation != null
                        && e.XLegacy.HasValue
                        && e.YLegacy.HasValue)
            .Select(e => new
            {
                e.GameId,
                ShootingTeam = e.TeamAbbreviation!,
                HomeTeam = e.Game!.HomeTeamAbbreviation,
                AwayTeam = e.Game!.AwayTeamAbbreviation,
                X = e.XLegacy!.Value,
                Y = e.YLegacy!.Value,
                e.Description,
                e.ShotResult
            })
            .ToListAsync(cancellationToken);

        var inputs = new List<PbpShotInput>(rawShots.Count);
        foreach (var s in rawShots)
        {
            if (string.IsNullOrWhiteSpace(s.HomeTeam) || string.IsNullOrWhiteSpace(s.AwayTeam))
            {
                continue;
            }

            var defending = string.Equals(s.ShootingTeam, s.HomeTeam, StringComparison.OrdinalIgnoreCase)
                ? s.AwayTeam
                : string.Equals(s.ShootingTeam, s.AwayTeam, StringComparison.OrdinalIgnoreCase)
                    ? s.HomeTeam
                    : null;

            if (string.IsNullOrWhiteSpace(defending))
            {
                continue;
            }

            inputs.Add(new PbpShotInput(
                GameId: s.GameId,
                ShootingTeam: s.ShootingTeam,
                DefendingTeam: defending,
                XLegacy: s.X,
                YLegacy: s.Y,
                Description: s.Description,
                Made: string.Equals(s.ShotResult, "Made", StringComparison.OrdinalIgnoreCase)));
        }

        var summary = PbpSpatialEngine.BuildLeagueSummary(season, inputs);
        cache.SetSpatial(season, pbpCount, summary);
        return Result.Success(summary);
    }

    public async Task<Result<IReadOnlyDictionary<string, TeamQuarterDnaDto>>> GetLeagueQuarterDnaAsync(
        string season,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(season))
        {
            return Result.Failure<IReadOnlyDictionary<string, TeamQuarterDnaDto>>(
                Error.BadRequest("PbpAnalytics.InvalidSeason", "Season is required."));
        }

        var pbpCount = await dbContext.PlayByPlayEvents
            .AsNoTracking()
            .CountAsync(e => e.Game != null && e.Game.Season == season, cancellationToken);

        if (cache.TryGetQuarterDna(season, pbpCount, out var cached) && cached is not null)
        {
            return Result.Success(cached);
        }

        var games = await dbContext.Games
            .AsNoTracking()
            .Where(g => g.Season == season && g.HomeTeamAbbreviation != null && g.AwayTeamAbbreviation != null)
            .Select(g => new
            {
                g.GameId,
                HomeTeam = g.HomeTeamAbbreviation!,
                AwayTeam = g.AwayTeamAbbreviation!,
                g.HomeScore,
                g.AwayScore
            })
            .ToListAsync(cancellationToken);

        var gameLookup = games.ToDictionary(g => g.GameId, StringComparer.OrdinalIgnoreCase);
        var finalScores = games
            .Where(g => g.HomeScore.HasValue && g.AwayScore.HasValue)
            .ToDictionary(
                g => g.GameId,
                g => (g.HomeScore!.Value, g.AwayScore!.Value),
                StringComparer.OrdinalIgnoreCase);

        var periodMaxScores = await dbContext.PlayByPlayEvents
            .AsNoTracking()
            .Where(e => e.Game != null && e.Game.Season == season && e.Period >= 1 && e.Period <= 4)
            .GroupBy(e => new { e.GameId, e.Period })
            .Select(g => new
            {
                g.Key.GameId,
                g.Key.Period,
                ScoreHome = g.Max(x => x.ScoreHome),
                ScoreAway = g.Max(x => x.ScoreAway)
            })
            .ToListAsync(cancellationToken);

        var periodInputs = new List<GamePeriodScoreInput>(periodMaxScores.Count);
        foreach (var pm in periodMaxScores)
        {
            if (!gameLookup.TryGetValue(pm.GameId, out var g))
            {
                continue;
            }

            periodInputs.Add(new GamePeriodScoreInput(
                GameId: pm.GameId,
                HomeTeam: g.HomeTeam,
                AwayTeam: g.AwayTeam,
                Period: pm.Period,
                ScoreHome: pm.ScoreHome,
                ScoreAway: pm.ScoreAway));
        }

        var dna = QuarterDnaEngine.BuildLeagueQuarterDna(periodInputs, finalScores);
        cache.SetQuarterDna(season, pbpCount, dna);
        return Result.Success(dna);
    }
}
