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
    int ClutchEventCount,
    string? HighlightVideoUrl = null,
    string? HighlightVideoTitle = null);

public sealed record GameOverviewResult(
    GameListItemDto Game,
    GameBreakdownResult Breakdown,
    GameDnaDto? GameDna = null,
    IReadOnlyList<PlayerGameLogDto>? AwayBoxScore = null,
    IReadOnlyList<PlayerGameLogDto>? HomeBoxScore = null);

public sealed record UpcomingGameDto(
    string GameId,
    string Season,
    string GameDate,
    string? GameTimeUtc,
    string StatusText,
    string AwayTeamAbbreviation,
    string HomeTeamAbbreviation,
    string? ArenaName,
    string? ArenaCity,
    string? Broadcaster);

public sealed record UpcomingMatchupPreviewResult(
    UpcomingGameDto Game,
    TeamSeasonStatDto? AwayTeam,
    TeamSeasonStatDto? HomeTeam,
    IReadOnlyList<MiddleOutStatRow> SeasonMiddleOutStats,
    IReadOnlyList<PlayerSeasonStatDto> AwayKeyPlayers,
    IReadOnlyList<PlayerSeasonStatDto> HomeKeyPlayers,
    IReadOnlyList<GameListItemDto> PriorMeetings,
    MatchupBlueprintDto? Blueprint = null);

public sealed class GameOverviewService(
    IDbContextFactory<ChalkboardDbContext> dbFactory,
    TeamStatsService teamStatsService,
    PlayerStatsService playerStatsService,
    PbpAnalyticsService pbpAnalyticsService,
    MatchupBlueprintService blueprintService)
{
    public async Task<Result<IReadOnlyList<GameListItemDto>>> GetGamesAsync(
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);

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
                    ClutchEventCount: stat?.ClutchCount ?? 0,
                    HighlightVideoUrl: g.HighlightVideoUrl,
                    HighlightVideoTitle: g.HighlightVideoTitle);
            })
            .ToList();

        return Result.Success<IReadOnlyList<GameListItemDto>>(items);
    }

    public async Task<Result<GameOverviewResult>> GetGameOverviewAsync(
        string gameId,
        int? userId = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(gameId))
        {
            return Result.Failure<GameOverviewResult>(
                Error.BadRequest("Games.InvalidGameId", "A game ID is required."));
        }

        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);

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

        var tagsByAction = userId is > 0
            ? await dbContext.PossessionTags
                .AsNoTracking()
                .Include(t => t.PlayDefinition)
                .Where(t => t.GameId == gameId && t.UserId == userId.Value && t.PlayDefinition != null)
                .GroupBy(t => t.ActionNumber)
                .Select(g => new { ActionNumber = g.Key, Slug = g.First().PlayDefinition!.Slug })
                .ToDictionaryAsync(x => x.ActionNumber, x => x.Slug, cancellationToken)
            : new Dictionary<int, string>();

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
            ClutchEventCount: pbpInputs.Count(e => e.IsClutch),
            HighlightVideoUrl: game.HighlightVideoUrl,
            HighlightVideoTitle: game.HighlightVideoTitle);

        GameDnaDto? gameDna = null;
        if (rawEvents.Count > 0)
        {
            var teams = await dbContext.Teams
                .AsNoTracking()
                .Where(t => t.Abbreviation == awayAbbr || t.Abbreviation == homeAbbr)
                .ToDictionaryAsync(t => t.Abbreviation, t => t.Nickname, StringComparer.OrdinalIgnoreCase, cancellationToken);

            var spatialRes = await pbpAnalyticsService.GetLeagueSpatialSummaryAsync(game.Season, cancellationToken);
            var leagueSpatial = spatialRes.TryGetValue(out var sp) ? sp : null;

            var dnaInputs = rawEvents.Select(e => new GameDnaPbpInput(
                ActionNumber: e.ActionNumber,
                Period: e.Period,
                Clock: e.Clock,
                SecondsRemaining: e.SecondsRemaining,
                TeamAbbreviation: e.TeamAbbreviation,
                PlayerId: e.PlayerId,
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
                IsClutch: ScoringRunDetector.IsClutchSituation(e.IsClutch, e.Period, e.SecondsRemaining, e.ScoreMargin)))
                .ToList();

            gameDna = GameDnaEngine.Analyze(
                game.GameId,
                awayAbbr,
                homeAbbr,
                teams.GetValueOrDefault(awayAbbr),
                teams.GetValueOrDefault(homeAbbr),
                awayFinal,
                homeFinal,
                dnaInputs,
                logDtos,
                leagueSpatial);

            var enrichedWeb = await pbpAnalyticsService.EnrichAssistWebWithPassingStatsAsync(
                game.Season,
                gameDna.AssistWeb,
                cancellationToken);
            gameDna = gameDna with { AssistWeb = enrichedWeb };
        }

        var awayBox = logDtos
            .Where(l => string.Equals(l.TeamAbbreviation, awayAbbr, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(l => l.Minutes)
            .ThenByDescending(l => l.Pts)
            .ToList();

        var homeBox = logDtos
            .Where(l => string.Equals(l.TeamAbbreviation, homeAbbr, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(l => l.Minutes)
            .ThenByDescending(l => l.Pts)
            .ToList();

        return Result.Success(new GameOverviewResult(summary, breakdown, gameDna, awayBox, homeBox));
    }

    public async Task<Result<IReadOnlyList<UpcomingGameDto>>> GetUpcomingGamesAsync(
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);

        var today = DateTime.UtcNow.AddDays(-1).ToString("yyyy-MM-dd");
        var scheduled = await dbContext.ScheduledGames
            .AsNoTracking()
            .Where(g => g.GameStatus == 1 && string.Compare(g.GameDate, today) >= 0)
            .OrderBy(g => g.GameTimeUtc ?? g.GameDate)
            .ThenBy(g => g.GameId)
            .ToListAsync(cancellationToken);

        var list = scheduled
            .Select(g => new UpcomingGameDto(
                GameId: g.GameId,
                Season: g.Season,
                GameDate: g.GameDate,
                GameTimeUtc: g.GameTimeUtc,
                StatusText: g.StatusText,
                AwayTeamAbbreviation: g.AwayTeamAbbreviation,
                HomeTeamAbbreviation: g.HomeTeamAbbreviation,
                ArenaName: g.ArenaName,
                ArenaCity: g.ArenaCity,
                Broadcaster: g.Broadcaster))
            .ToList();

        return Result.Success<IReadOnlyList<UpcomingGameDto>>(list);
    }

    public async Task<Result<UpcomingMatchupPreviewResult>> GetUpcomingMatchupPreviewAsync(
        string gameId,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);

        var scheduled = await dbContext.ScheduledGames
            .AsNoTracking()
            .FirstOrDefaultAsync(g => g.GameId == gameId, cancellationToken);

        if (scheduled is null)
        {
            return Result.Failure<UpcomingMatchupPreviewResult>(
                Error.NotFound("Games.ScheduleNotFound", $"Scheduled game '{gameId}' was not found."));
        }

        var teamStatsRes = await teamStatsService.QueryTeamStatsAsync(new TeamStatsQuery(), cancellationToken);
        var teamStats = teamStatsRes.TryGetValue(out var ts) ? ts.Teams : [];

        var awayTeam = teamStats.FirstOrDefault(t =>
            string.Equals(t.Abbreviation, scheduled.AwayTeamAbbreviation, StringComparison.OrdinalIgnoreCase));
        var homeTeam = teamStats.FirstOrDefault(t =>
            string.Equals(t.Abbreviation, scheduled.HomeTeamAbbreviation, StringComparison.OrdinalIgnoreCase));

        var middleOut = BuildSeasonMiddleOut(awayTeam, homeTeam);

        var awayPlayersRes = await playerStatsService.QuerySeasonStatsAsync(
            new PlayerStatsQuery(TeamAbbreviation: scheduled.AwayTeamAbbreviation, SortBy: "pts", SortDescending: true),
            cancellationToken);
        var homePlayersRes = await playerStatsService.QuerySeasonStatsAsync(
            new PlayerStatsQuery(TeamAbbreviation: scheduled.HomeTeamAbbreviation, SortBy: "pts", SortDescending: true),
            cancellationToken);

        var awayKey = awayPlayersRes.TryGetValue(out var ap) ? ap.Players.Take(4).ToList() : [];
        var homeKey = homePlayersRes.TryGetValue(out var hp) ? hp.Players.Take(4).ToList() : [];

        var allConcludedRes = await GetGamesAsync(cancellationToken);
        var priorMeetings = allConcludedRes.TryGetValue(out var concluded)
            ? concluded
                .Where(g =>
                    string.Equals(g.Season, scheduled.Season, StringComparison.OrdinalIgnoreCase)
                    && ((string.Equals(g.HomeTeamAbbreviation, scheduled.HomeTeamAbbreviation, StringComparison.OrdinalIgnoreCase)
                         && string.Equals(g.AwayTeamAbbreviation, scheduled.AwayTeamAbbreviation, StringComparison.OrdinalIgnoreCase))
                        || (string.Equals(g.HomeTeamAbbreviation, scheduled.AwayTeamAbbreviation, StringComparison.OrdinalIgnoreCase)
                            && string.Equals(g.AwayTeamAbbreviation, scheduled.HomeTeamAbbreviation, StringComparison.OrdinalIgnoreCase))))
                .ToList()
            : [];

        var dto = new UpcomingGameDto(
            GameId: scheduled.GameId,
            Season: scheduled.Season,
            GameDate: scheduled.GameDate,
            GameTimeUtc: scheduled.GameTimeUtc,
            StatusText: scheduled.StatusText,
            AwayTeamAbbreviation: scheduled.AwayTeamAbbreviation,
            HomeTeamAbbreviation: scheduled.HomeTeamAbbreviation,
            ArenaName: scheduled.ArenaName,
            ArenaCity: scheduled.ArenaCity,
            Broadcaster: scheduled.Broadcaster);

        var blueprintRes = await blueprintService.GetBlueprintAsync(
            scheduled.Season,
            scheduled.AwayTeamAbbreviation,
            scheduled.HomeTeamAbbreviation,
            favoriteIsHome: false,
            cancellationToken);
        var blueprint = blueprintRes.TryGetValue(out var bp) ? bp : null;

        return Result.Success(new UpcomingMatchupPreviewResult(
            Game: dto,
            AwayTeam: awayTeam,
            HomeTeam: homeTeam,
            SeasonMiddleOutStats: middleOut,
            AwayKeyPlayers: awayKey,
            HomeKeyPlayers: homeKey,
            PriorMeetings: priorMeetings,
            Blueprint: blueprint));
    }

    private static IReadOnlyList<MiddleOutStatRow> BuildSeasonMiddleOut(
        TeamSeasonStatDto? away,
        TeamSeasonStatDto? home)
    {
        if (away is null || home is null)
        {
            return [];
        }

        static MiddleOutStatRow Row(string key, double a, double h, string ad, string hd, bool lowerBetter = false)
        {
            var max = Math.Max(Math.Abs(a), Math.Abs(h));
            var aPct = max > 0 ? Math.Round(Math.Clamp(Math.Max(0, a) / max * 100.0, a > 0 ? 6 : 0, 100), 1) : 0;
            var hPct = max > 0 ? Math.Round(Math.Clamp(Math.Max(0, h) / max * 100.0, h > 0 ? 6 : 0, 100), 1) : 0;
            return new MiddleOutStatRow(key, key, a, h, ad, hd, aPct, hPct, lowerBetter);
        }

        return
        [
            Row("W%", away.WinPct, home.WinPct, $"{away.WinPct:0.0}% ({away.Wins}-{away.Losses})", $"{home.WinPct:0.0}% ({home.Wins}-{home.Losses})"),
            Row("PTS", away.PtsPerGame, home.PtsPerGame, $"{away.PtsPerGame:0.0}", $"{home.PtsPerGame:0.0}"),
            Row("OPP PTS", away.OppPtsPerGame ?? 0, home.OppPtsPerGame ?? 0, away.OppPtsPerGame.HasValue ? $"{away.OppPtsPerGame:0.0}" : "—", home.OppPtsPerGame.HasValue ? $"{home.OppPtsPerGame:0.0}" : "—", lowerBetter: true),
            Row("FG%", away.FgPct, home.FgPct, $"{away.FgPct:0.0}%", $"{home.FgPct:0.0}%"),
            Row("3P%", away.Fg3Pct, home.Fg3Pct, $"{away.Fg3Pct:0.0}%", $"{home.Fg3Pct:0.0}%"),
            Row("TS%", away.TsPct, home.TsPct, $"{away.TsPct:0.0}%", $"{home.TsPct:0.0}%"),
            Row("REB", away.RebPerGame, home.RebPerGame, $"{away.RebPerGame:0.0}", $"{home.RebPerGame:0.0}"),
            Row("AST", away.AstPerGame, home.AstPerGame, $"{away.AstPerGame:0.0}", $"{home.AstPerGame:0.0}"),
            Row("STL", away.StlPerGame, home.StlPerGame, $"{away.StlPerGame:0.0}", $"{home.StlPerGame:0.0}"),
            Row("BLK", away.BlkPerGame, home.BlkPerGame, $"{away.BlkPerGame:0.0}", $"{home.BlkPerGame:0.0}"),
            Row("TOV", away.TovPerGame, home.TovPerGame, $"{away.TovPerGame:0.0}", $"{home.TovPerGame:0.0}", lowerBetter: true)
        ];
    }
}
