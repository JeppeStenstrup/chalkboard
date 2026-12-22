using Chalkboard.Core.Common;
using Chalkboard.Core.Nba;
using Microsoft.EntityFrameworkCore;

namespace Chalkboard.Data.Nba;

public sealed record GameListItemDto(
    string GameId,
    string Season,
    string GameDate,
    string AwayTeamAbbreviation,
    string HomeTeamAbbreviation,
    int AwayScore,
    int HomeScore,
    int EventCount,
    int ClutchEventCount);

public sealed record GameOverviewResult(
    GameListItemDto Game,
    GameBreakdownResult Breakdown);

public sealed class GameOverviewService(ChalkboardDbContext dbContext)
{
    public async Task<Result<IReadOnlyList<GameListItemDto>>> GetGamesAsync(
        CancellationToken cancellationToken = default)
    {
        var games = await dbContext.Games
            .AsNoTracking()
            .OrderByDescending(g => g.GameDate)
            .ThenByDescending(g => g.GameId)
            .ToListAsync(cancellationToken);

        if (games.Count == 0)
        {
            return Result.Success<IReadOnlyList<GameListItemDto>>([]);
        }

        var eventStats = await dbContext.PlayByPlayEvents
            .AsNoTracking()
            .GroupBy(e => e.GameId)
            .Select(g => new
            {
                GameId = g.Key,
                Count = g.Count(),
                ClutchCount = g.Count(e =>
                    e.IsClutch || (e.Period >= 4 && e.SecondsRemaining <= 300.0 && Math.Abs(e.ScoreMargin) <= 5))
            })
            .ToDictionaryAsync(x => x.GameId, cancellationToken);

        var items = games
            .Select(g =>
            {
                eventStats.TryGetValue(g.GameId, out var stat);
                return new GameListItemDto(
                    GameId: g.GameId,
                    Season: g.Season,
                    GameDate: g.GameDate,
                    AwayTeamAbbreviation: g.AwayTeamAbbreviation ?? "AWAY",
                    HomeTeamAbbreviation: g.HomeTeamAbbreviation ?? "HOME",
                    AwayScore: g.AwayScore ?? 0,
                    HomeScore: g.HomeScore ?? 0,
                    EventCount: stat?.Count ?? 0,
                    ClutchEventCount: stat?.ClutchCount ?? 0);
            })
            .ToList();

        return Result.Success<IReadOnlyList<GameListItemDto>>(items);
    }

    public async Task<Result<GameOverviewResult>> GetGameOverviewAsync(
        string gameId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(gameId))
        {
            return Result.Failure<GameOverviewResult>(
                Error.BadRequest("Games.InvalidGameId", "A game ID is required."));
        }

        var game = await dbContext.Games
            .AsNoTracking()
            .FirstOrDefaultAsync(g => g.GameId == gameId, cancellationToken);

        if (game is null)
        {
            return Result.Failure<GameOverviewResult>(
                Error.NotFound("Games.NotFound", $"Game '{gameId}' was not found."));
        }

        var awayAbbr = game.AwayTeamAbbreviation ?? "AWAY";
        var homeAbbr = game.HomeTeamAbbreviation ?? "HOME";

        var rawEvents = await dbContext.PlayByPlayEvents
            .AsNoTracking()
            .Where(e => e.GameId == gameId)
            .OrderBy(e => e.Period)
            .ThenBy(e => e.ActionNumber)
            .ToListAsync(cancellationToken);

        var tagsByAction = await dbContext.PossessionTags
            .AsNoTracking()
            .Include(t => t.PlayDefinition)
            .Where(t => t.GameId == gameId && t.PlayDefinition != null)
            .GroupBy(t => t.ActionNumber)
            .Select(g => new { ActionNumber = g.Key, Slug = g.First().PlayDefinition!.Slug })
            .ToDictionaryAsync(x => x.ActionNumber, x => x.Slug, cancellationToken);

        var playCatalog = await dbContext.PlayDefinitions
            .AsNoTracking()
            .ToDictionaryAsync(
                p => p.Slug,
                p => (p.Name, p.Category),
                StringComparer.OrdinalIgnoreCase,
                cancellationToken);

        var logs = await dbContext.PlayerGameLogs
            .AsNoTracking()
            .Where(l => l.GameId == gameId)
            .ToListAsync(cancellationToken);

        var logDtos = logs.Select(l => new PlayerGameLogDto(
            Season: l.Season,
            GameId: l.GameId,
            GameDate: l.GameDate,
            Matchup: l.Matchup,
            WinLoss: l.WinLoss,
            PlayerId: l.PlayerId,
            PlayerName: l.PlayerName,
            TeamAbbreviation: l.TeamAbbreviation,
            Minutes: l.Minutes,
            Fgm: l.Fgm,
            Fga: l.Fga,
            Fg3m: l.Fg3m,
            Fg3a: l.Fg3a,
            Ftm: l.Ftm,
            Fta: l.Fta,
            Oreb: l.Oreb,
            Dreb: l.Dreb,
            Reb: l.Reb,
            Ast: l.Ast,
            Tov: l.Tov,
            Stl: l.Stl,
            Blk: l.Blk,
            Pf: l.Pf,
            Pts: l.Pts,
            PlusMinus: l.PlusMinus)).ToList();

        var pbpInputs = rawEvents.Select(e =>
        {
            var isClutch = ScoringRunDetector.IsClutchSituation(e.IsClutch, e.Period, e.SecondsRemaining, e.ScoreMargin);
            tagsByAction.TryGetValue(e.ActionNumber, out var taggedSlug);
            return new GamePbpInput(
                ActionNumber: e.ActionNumber,
                Period: e.Period,
                Clock: e.Clock,
                TeamAbbreviation: e.TeamAbbreviation,
                PlayerName: e.PlayerName,
                ActionType: e.ActionType,
                SubType: e.SubType,
                Description: e.Description,
                ScoreHome: e.ScoreHome,
                ScoreAway: e.ScoreAway,
                IsFieldGoal: e.IsFieldGoal,
                ShotResult: e.ShotResult,
                XLegacy: e.XLegacy,
                YLegacy: e.YLegacy,
                IsClutch: isClutch,
                TaggedPlaySlug: taggedSlug);
        }).ToList();

        var awayFinal = game.AwayScore ?? rawEvents.LastOrDefault()?.ScoreAway ?? 0;
        var homeFinal = game.HomeScore ?? rawEvents.LastOrDefault()?.ScoreHome ?? 0;

        var breakdown = GameBreakdownEngine.Analyze(
            awayAbbr,
            homeAbbr,
            awayFinal,
            homeFinal,
            pbpInputs,
            logDtos,
            playCatalog);

        var summary = new GameListItemDto(
            GameId: game.GameId,
            Season: game.Season,
            GameDate: game.GameDate,
            AwayTeamAbbreviation: awayAbbr,
            HomeTeamAbbreviation: homeAbbr,
            AwayScore: awayFinal,
            HomeScore: homeFinal,
            EventCount: rawEvents.Count,
            ClutchEventCount: pbpInputs.Count(e => e.IsClutch));

        return Result.Success(new GameOverviewResult(summary, breakdown));
    }
}
