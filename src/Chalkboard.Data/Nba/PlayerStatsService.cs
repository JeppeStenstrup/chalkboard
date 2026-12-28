using Chalkboard.Core.Common;
using Chalkboard.Core.Nba;
using Chalkboard.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Chalkboard.Data.Nba;

public sealed record PlayerStatsTeamOption(string Abbreviation, string FullName, int PlayerCount);

public sealed record PlayerStatsFilterOptions(
    string Season,
    int TotalPlayers,
    int TotalGameLogs,
    IReadOnlyList<PlayerStatsTeamOption> Teams);

public sealed record PlayerStatsQuery(
    string? TeamAbbreviation = null,
    string? SearchTerm = null,
    int? MinGamesPlayed = null,
    double? MinMinutesPerGame = null,
    IReadOnlyList<NumericStatRule>? NumericRules = null,
    string SortBy = "pts",
    bool SortDescending = true);

public sealed record PlayerStatsQueryResult(
    string Season,
    int TotalLeaguePlayers,
    int MatchingCount,
    int MatchingKnicksCount,
    double AveragePts,
    double AverageTsPct,
    IReadOnlyList<PlayerSeasonStatDto> Players);

public sealed record PlayerLeagueRankDto(
    string StatKey,
    string StatLabel,
    double Value,
    int Rank,
    int OutOf);

public sealed class PlayerStatsService(
    IDbContextFactory<ChalkboardDbContext> dbFactory,
    ChalkboardPreferences preferences)
{
    public async Task<Result<PlayerStatsFilterOptions>> GetFilterOptionsAsync(
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);

        var season = await dbContext.PlayerSeasonStats
            .AsNoTracking()
            .OrderByDescending(x => x.Season)
            .Select(x => x.Season)
            .FirstOrDefaultAsync(cancellationToken);

        if (string.IsNullOrWhiteSpace(season))
        {
            return Result.Success(new PlayerStatsFilterOptions(
                Season: string.Empty,
                TotalPlayers: 0,
                TotalGameLogs: 0,
                Teams: []));
        }

        var teamCounts = await dbContext.PlayerSeasonStats
            .AsNoTracking()
            .Where(x => x.Season == season)
            .GroupBy(x => x.TeamAbbreviation)
            .Select(g => new { Abbreviation = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var teamNames = await dbContext.Teams
            .AsNoTracking()
            .ToDictionaryAsync(t => t.Abbreviation, t => t.FullName, StringComparer.OrdinalIgnoreCase, cancellationToken);

        var teams = teamCounts
            .Where(t => !string.IsNullOrWhiteSpace(t.Abbreviation))
            .Select(t => new PlayerStatsTeamOption(
                t.Abbreviation,
                teamNames.GetValueOrDefault(t.Abbreviation, t.Abbreviation),
                t.Count))
            .OrderBy(t => t.FullName)
            .ToList();

        var totalLogs = await dbContext.PlayerGameLogs
            .AsNoTracking()
            .CountAsync(x => x.Season == season, cancellationToken);

        return Result.Success(new PlayerStatsFilterOptions(
            Season: season,
            TotalPlayers: teamCounts.Sum(t => t.Count),
            TotalGameLogs: totalLogs,
            Teams: teams));
    }

    public async Task<Result<PlayerStatsQueryResult>> QuerySeasonStatsAsync(
        PlayerStatsQuery query,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);

        var season = await dbContext.PlayerSeasonStats
            .AsNoTracking()
            .OrderByDescending(x => x.Season)
            .Select(x => x.Season)
            .FirstOrDefaultAsync(cancellationToken);

        if (string.IsNullOrWhiteSpace(season))
        {
            return Result.Success(new PlayerStatsQueryResult(
                Season: string.Empty,
                TotalLeaguePlayers: 0,
                MatchingCount: 0,
                MatchingKnicksCount: 0,
                AveragePts: 0,
                AverageTsPct: 0,
                Players: []));
        }

        var allEntities = await dbContext.PlayerSeasonStats
            .AsNoTracking()
            .Where(x => x.Season == season)
            .ToListAsync(cancellationToken);

        var dtos = allEntities.Select(MapSeasonStat).ToList();
        IEnumerable<PlayerSeasonStatDto> filtered = dtos;

        if (!string.IsNullOrWhiteSpace(query.TeamAbbreviation))
        {
            var abbr = query.TeamAbbreviation.Trim();
            filtered = filtered.Where(p => string.Equals(p.TeamAbbreviation, abbr, StringComparison.OrdinalIgnoreCase));
        }

        if (query.MinGamesPlayed.HasValue && query.MinGamesPlayed.Value > 0)
        {
            filtered = filtered.Where(p => p.GamesPlayed >= query.MinGamesPlayed.Value);
        }

        if (query.MinMinutesPerGame.HasValue && query.MinMinutesPerGame.Value > 0)
        {
            filtered = filtered.Where(p => p.MinutesPerGame >= query.MinMinutesPerGame.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.SearchTerm))
        {
            var term = query.SearchTerm.Trim();
            filtered = filtered.Where(p =>
                p.PlayerName.Contains(term, StringComparison.OrdinalIgnoreCase)
                || p.TeamAbbreviation.Contains(term, StringComparison.OrdinalIgnoreCase)
                || (p.College?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)
                || (p.Country?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)
                || (p.DraftRound?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        if (query.NumericRules is { Count: > 0 })
        {
            foreach (var rule in query.NumericRules)
            {
                filtered = filtered.Where(p => StatFieldCatalog.Matches(p.GetNumericValue(rule.StatKey), rule));
            }
        }

        var sorted = ApplySort(filtered, query.SortBy, query.SortDescending).ToList();
        var knicksCount = sorted.Count(p =>
            string.Equals(p.TeamAbbreviation, preferences.DefaultTeamAbbreviation, StringComparison.OrdinalIgnoreCase));

        var avgPts = sorted.Count > 0 ? Math.Round(sorted.Average(p => p.Pts), 1) : 0;
        var tsValues = sorted.Where(p => p.TsPct.HasValue).Select(p => p.TsPct!.Value * 100.0).ToList();
        var avgTs = tsValues.Count > 0 ? Math.Round(tsValues.Average(), 1) : 0;

        return Result.Success(new PlayerStatsQueryResult(
            Season: season,
            TotalLeaguePlayers: dtos.Count,
            MatchingCount: sorted.Count,
            MatchingKnicksCount: knicksCount,
            AveragePts: avgPts,
            AverageTsPct: avgTs,
            Players: sorted));
    }

    public async Task<Result<IReadOnlyList<PlayerSeasonStatDto>>> GetAllSeasonStatsAsync(
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);

        var season = await dbContext.PlayerSeasonStats
            .AsNoTracking()
            .OrderByDescending(x => x.Season)
            .Select(x => x.Season)
            .FirstOrDefaultAsync(cancellationToken);

        if (string.IsNullOrWhiteSpace(season))
        {
            return Result.Success<IReadOnlyList<PlayerSeasonStatDto>>([]);
        }

        var entities = await dbContext.PlayerSeasonStats
            .AsNoTracking()
            .Where(x => x.Season == season)
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<PlayerSeasonStatDto>>(
            entities.Select(MapSeasonStat).ToList());
    }

    public async Task<Result<IReadOnlyList<PlayerGameLogDto>>> GetAllGameLogsAsync(
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);

        var season = await dbContext.PlayerGameLogs
            .AsNoTracking()
            .OrderByDescending(x => x.Season)
            .Select(x => x.Season)
            .FirstOrDefaultAsync(cancellationToken);

        if (string.IsNullOrWhiteSpace(season))
        {
            return Result.Success<IReadOnlyList<PlayerGameLogDto>>([]);
        }

        var entities = await dbContext.PlayerGameLogs
            .AsNoTracking()
            .Where(x => x.Season == season)
            .OrderByDescending(x => x.GameDate)
            .ThenByDescending(x => x.Pts)
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<PlayerGameLogDto>>(
            entities.Select(MapGameLog).ToList());
    }

    public static IReadOnlyList<PlayerLeagueRankDto> ComputeLeagueRanks(
        IReadOnlyList<PlayerSeasonStatDto> leaguePlayers,
        int playerId,
        int minGames = 10)
    {
        var qualified = leaguePlayers.Where(p => p.GamesPlayed >= minGames).ToList();
        var target = qualified.FirstOrDefault(p => p.PlayerId == playerId)
            ?? leaguePlayers.FirstOrDefault(p => p.PlayerId == playerId);

        if (target is null)
        {
            return [];
        }

        if (!qualified.Any(p => p.PlayerId == playerId))
        {
            qualified.Add(target);
        }

        string[] keys = ["pts", "reb", "ast", "stl", "blk", "min", "fg3m", "ts_pct", "clutch_pts", "plus_minus"];
        var ranks = new List<PlayerLeagueRankDto>(keys.Length);

        foreach (var key in keys)
        {
            var targetVal = target.GetNumericValue(key);
            if (!targetVal.HasValue)
            {
                continue;
            }

            var pool = qualified
                .Select(p => (p.PlayerId, Val: p.GetNumericValue(key)))
                .Where(x => x.Val.HasValue)
                .OrderByDescending(x => x.Val!.Value)
                .ToList();

            var rank = pool.FindIndex(x => x.PlayerId == playerId) + 1;
            if (rank > 0)
            {
                ranks.Add(new PlayerLeagueRankDto(
                    StatKey: key,
                    StatLabel: StatFieldCatalog.GetLabel(key),
                    Value: Math.Round(targetVal.Value, 1),
                    Rank: rank,
                    OutOf: pool.Count));
            }
        }

        return ranks;
    }

    private static IEnumerable<PlayerSeasonStatDto> ApplySort(
        IEnumerable<PlayerSeasonStatDto> source,
        string sortBy,
        bool descending)
    {
        var key = sortBy.Trim().ToLowerInvariant();
        if (key == "player")
        {
            return descending
                ? source.OrderByDescending(p => p.PlayerName, StringComparer.OrdinalIgnoreCase)
                : source.OrderBy(p => p.PlayerName, StringComparer.OrdinalIgnoreCase);
        }

        if (key == "team")
        {
            return descending
                ? source.OrderByDescending(p => p.TeamAbbreviation, StringComparer.OrdinalIgnoreCase).ThenByDescending(p => p.Pts)
                : source.OrderBy(p => p.TeamAbbreviation, StringComparer.OrdinalIgnoreCase).ThenByDescending(p => p.Pts);
        }

        if (key == "college")
        {
            return descending
                ? source.OrderByDescending(p => p.College ?? string.Empty, StringComparer.OrdinalIgnoreCase)
                : source.OrderBy(p => p.College ?? "zzz", StringComparer.OrdinalIgnoreCase);
        }

        return descending
            ? source.OrderByDescending(p => p.GetNumericValue(key) ?? double.MinValue).ThenBy(p => p.PlayerName)
            : source.OrderBy(p => p.GetNumericValue(key) ?? double.MaxValue).ThenBy(p => p.PlayerName);
    }

    private static PlayerSeasonStatDto MapSeasonStat(PlayerSeasonStatEntity e) => new(
        Season: e.Season,
        SeasonType: e.SeasonType,
        PlayerId: e.PlayerId,
        PlayerName: e.PlayerName,
        TeamId: e.TeamId,
        TeamAbbreviation: e.TeamAbbreviation,
        Age: e.Age,
        GamesPlayed: e.GamesPlayed,
        Wins: e.Wins,
        Losses: e.Losses,
        WinPct: e.WinPct,
        MinutesPerGame: e.MinutesPerGame,
        Fgm: e.Fgm,
        Fga: e.Fga,
        FgPct: e.FgPct,
        Fg3m: e.Fg3m,
        Fg3a: e.Fg3a,
        Fg3Pct: e.Fg3Pct,
        Ftm: e.Ftm,
        Fta: e.Fta,
        FtPct: e.FtPct,
        Oreb: e.Oreb,
        Dreb: e.Dreb,
        Reb: e.Reb,
        Ast: e.Ast,
        Tov: e.Tov,
        Stl: e.Stl,
        Blk: e.Blk,
        Pf: e.Pf,
        Pts: e.Pts,
        PlusMinus: e.PlusMinus,
        DoubleDoubles: e.DoubleDoubles,
        TripleDoubles: e.TripleDoubles,
        OffRating: e.OffRating,
        DefRating: e.DefRating,
        NetRating: e.NetRating,
        AstPct: e.AstPct,
        AstToRatio: e.AstToRatio,
        RebPct: e.RebPct,
        EfgPct: e.EfgPct,
        TsPct: e.TsPct,
        UsgPct: e.UsgPct,
        Pace: e.Pace,
        Pie: e.Pie,
        ClutchGp: e.ClutchGp,
        ClutchMin: e.ClutchMin,
        ClutchPts: e.ClutchPts,
        ClutchFgPct: e.ClutchFgPct,
        ClutchFg3Pct: e.ClutchFg3Pct,
        ClutchPlusMinus: e.ClutchPlusMinus,
        Height: e.Height,
        Weight: e.Weight,
        College: e.College,
        Country: e.Country,
        DraftYear: e.DraftYear,
        DraftRound: e.DraftRound,
        DraftNumber: e.DraftNumber);

    private static PlayerGameLogDto MapGameLog(PlayerGameLogEntity e) => new(
        Season: e.Season,
        GameId: e.GameId,
        GameDate: e.GameDate,
        Matchup: e.Matchup,
        WinLoss: e.WinLoss,
        PlayerId: e.PlayerId,
        PlayerName: e.PlayerName,
        TeamAbbreviation: e.TeamAbbreviation,
        Minutes: e.Minutes,
        Fgm: e.Fgm,
        Fga: e.Fga,
        Fg3m: e.Fg3m,
        Fg3a: e.Fg3a,
        Ftm: e.Ftm,
        Fta: e.Fta,
        Oreb: e.Oreb,
        Dreb: e.Dreb,
        Reb: e.Reb,
        Ast: e.Ast,
        Tov: e.Tov,
        Stl: e.Stl,
        Blk: e.Blk,
        Pf: e.Pf,
        Pts: e.Pts,
        PlusMinus: e.PlusMinus);
}
