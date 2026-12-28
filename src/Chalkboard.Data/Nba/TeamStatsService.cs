using Chalkboard.Core.Common;
using Chalkboard.Core.Nba;
using Microsoft.EntityFrameworkCore;

namespace Chalkboard.Data.Nba;

public sealed record TeamSeasonStatDto(
    string Season,
    string Abbreviation,
    string FullName,
    string Nickname,
    string Conference,
    string Division,
    int GamesPlayed,
    int Wins,
    int Losses,
    double WinPct,
    double PtsPerGame,
    double? OppPtsPerGame,
    double PointDiff,
    double FgPct,
    double Fg3mPerGame,
    double Fg3Pct,
    double FtPct,
    double EfgPct,
    double TsPct,
    double RebPerGame,
    double AstPerGame,
    double StlPerGame,
    double BlkPerGame,
    double TovPerGame,
    double AstToRatio,
    int PlayerCount,
    string CurrentStreak,
    string StreakDescription,
    int Last10Wins,
    int Last10Losses,
    int HomeWins,
    int HomeLosses,
    int AwayWins,
    int AwayLosses,
    IReadOnlyList<TeamRecentGameDto> RecentGames);

public sealed record TeamStatsQuery(
    string? Conference = null,
    string? Division = null,
    string? SearchTerm = null,
    string SortBy = "w_pct",
    bool SortDescending = true);

public sealed record TeamStatsQueryResult(
    string Season,
    int TotalTeams,
    int MatchingCount,
    double LeagueAvgPts,
    double LeagueAvgTsPct,
    IReadOnlyList<TeamSeasonStatDto> Teams);

public sealed class TeamStatsService(IDbContextFactory<ChalkboardDbContext> dbFactory)
{
    public async Task<Result<TeamStatsQueryResult>> QueryTeamStatsAsync(
        TeamStatsQuery query,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);

        var season = await dbContext.PlayerGameLogs
            .AsNoTracking()
            .OrderByDescending(x => x.Season)
            .Select(x => x.Season)
            .FirstOrDefaultAsync(cancellationToken)
            ?? await dbContext.PlayerSeasonStats
                .AsNoTracking()
                .OrderByDescending(x => x.Season)
                .Select(x => x.Season)
                .FirstOrDefaultAsync(cancellationToken);

        if (string.IsNullOrWhiteSpace(season))
        {
            return Result.Success(new TeamStatsQueryResult(
                Season: string.Empty,
                TotalTeams: 0,
                MatchingCount: 0,
                LeagueAvgPts: 0,
                LeagueAvgTsPct: 0,
                Teams: []));
        }

        var teamMeta = await dbContext.Teams
            .AsNoTracking()
            .ToDictionaryAsync(t => t.Abbreviation, StringComparer.OrdinalIgnoreCase, cancellationToken);

        var playerCounts = await dbContext.PlayerSeasonStats
            .AsNoTracking()
            .Where(x => x.Season == season)
            .GroupBy(x => x.TeamAbbreviation)
            .Select(g => new { Abbr = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Abbr, x => x.Count, StringComparer.OrdinalIgnoreCase, cancellationToken);

        var logs = await dbContext.PlayerGameLogs
            .AsNoTracking()
            .Where(x => x.Season == season)
            .ToListAsync(cancellationToken);

        var games = await dbContext.Games
            .AsNoTracking()
            .Where(g => g.Season == season && g.HomeScore.HasValue && g.AwayScore.HasValue)
            .ToListAsync(cancellationToken);

        // Compute opponent points per game and lookup from Games table when available
        var gamesById = games.ToDictionary(g => g.GameId, StringComparer.OrdinalIgnoreCase);
        var oppPtsByTeam = new Dictionary<string, (int OppPts, int Games)>(StringComparer.OrdinalIgnoreCase);
        foreach (var g in games)
        {
            if (!string.IsNullOrWhiteSpace(g.HomeTeamAbbreviation))
            {
                oppPtsByTeam.TryGetValue(g.HomeTeamAbbreviation, out var cur);
                oppPtsByTeam[g.HomeTeamAbbreviation] = (cur.OppPts + g.AwayScore!.Value, cur.Games + 1);
            }
            if (!string.IsNullOrWhiteSpace(g.AwayTeamAbbreviation))
            {
                oppPtsByTeam.TryGetValue(g.AwayTeamAbbreviation, out var cur);
                oppPtsByTeam[g.AwayTeamAbbreviation] = (cur.OppPts + g.HomeScore!.Value, cur.Games + 1);
            }
        }

        var allTeamRows = new List<TeamSeasonStatDto>();

        // Group player game logs by (TeamAbbreviation, GameId) to compute exact team game totals.
        var teamGameTotals = logs
            .Where(l => !string.IsNullOrWhiteSpace(l.TeamAbbreviation))
            .GroupBy(l => new { Team = l.TeamAbbreviation.Trim().ToUpperInvariant(), l.GameId })
            .Select(g =>
            {
                var first = g.First();
                var matchup = first.Matchup ?? string.Empty;
                var isHome = matchup.Contains("vs.", StringComparison.OrdinalIgnoreCase);
                var oppAbbr = ParseOpponent(matchup, g.Key.Team);
                var pts = g.Sum(x => x.Pts);
                var plusMinus = g.Sum(x => x.PlusMinus) / 5.0;

                int? oppPts = null;
                if (gamesById.TryGetValue(g.Key.GameId, out var ge))
                {
                    if (string.Equals(ge.HomeTeamAbbreviation, g.Key.Team, StringComparison.OrdinalIgnoreCase))
                    {
                        oppPts = ge.AwayScore;
                        isHome = true;
                        if (!string.IsNullOrWhiteSpace(ge.AwayTeamAbbreviation))
                            oppAbbr = ge.AwayTeamAbbreviation.ToUpperInvariant();
                    }
                    else if (string.Equals(ge.AwayTeamAbbreviation, g.Key.Team, StringComparison.OrdinalIgnoreCase))
                    {
                        oppPts = ge.HomeScore;
                        isHome = false;
                        if (!string.IsNullOrWhiteSpace(ge.HomeTeamAbbreviation))
                            oppAbbr = ge.HomeTeamAbbreviation.ToUpperInvariant();
                    }
                }

                oppPts ??= (int)Math.Round(pts - plusMinus);

                return new
                {
                    TeamAbbreviation = g.Key.Team,
                    g.Key.GameId,
                    first.GameDate,
                    OpponentAbbreviation = oppAbbr,
                    IsHome = isHome,
                    HasGameDetail = gamesById.ContainsKey(g.Key.GameId),
                    Win = g.Any(x => string.Equals(x.WinLoss, "W", StringComparison.OrdinalIgnoreCase)),
                    Loss = g.Any(x => string.Equals(x.WinLoss, "L", StringComparison.OrdinalIgnoreCase)),
                    Pts = pts,
                    OppPts = oppPts.Value,
                    Fgm = g.Sum(x => x.Fgm),
                    Fga = g.Sum(x => x.Fga),
                    Fg3m = g.Sum(x => x.Fg3m),
                    Fg3a = g.Sum(x => x.Fg3a),
                    Ftm = g.Sum(x => x.Ftm),
                    Fta = g.Sum(x => x.Fta),
                    Reb = g.Sum(x => x.Reb),
                    Ast = g.Sum(x => x.Ast),
                    Stl = g.Sum(x => x.Stl),
                    Blk = g.Sum(x => x.Blk),
                    Tov = g.Sum(x => x.Tov),
                    PlusMinus = plusMinus
                };
            })
            .ToList();

        foreach (var teamGroup in teamGameTotals.GroupBy(x => x.TeamAbbreviation, StringComparer.OrdinalIgnoreCase))
        {
            var abbr = teamGroup.Key.ToUpperInvariant();
            var list = teamGroup
                .OrderByDescending(x => x.GameDate, StringComparer.Ordinal)
                .ThenByDescending(x => x.GameId, StringComparer.Ordinal)
                .ToList();
            var gp = list.Count;
            if (gp == 0) continue;

            var wins = list.Count(x => x.Win);
            var losses = list.Count(x => x.Loss);
            var wPct = gp > 0 ? Math.Round(wins * 100.0 / gp, 1) : 0;

            var last10 = list.Take(10).ToList();
            var l10W = last10.Count(x => x.Win);
            var l10L = last10.Count(x => x.Loss);

            var homeW = list.Count(x => x.IsHome && x.Win);
            var homeL = list.Count(x => x.IsHome && x.Loss);
            var awayW = list.Count(x => !x.IsHome && x.Win);
            var awayL = list.Count(x => !x.IsHome && x.Loss);

            var streakCount = 0;
            var streakWin = list[0].Win;
            foreach (var row in list)
            {
                if (row.Win == streakWin && (row.Win || row.Loss)) streakCount++;
                else break;
            }
            var streakCode = streakCount > 0 ? $"{(streakWin ? "W" : "L")}{streakCount}" : "—";
            var streakDesc = streakCount > 0
                ? $"{streakCount}-game {(streakWin ? "winning" : "losing")} streak"
                : "No active streak";

            var recentGames = last10
                .AsEnumerable()
                .Reverse()
                .Select(g => new TeamRecentGameDto(
                    GameId: g.GameId,
                    GameDate: g.GameDate,
                    TeamAbbreviation: abbr,
                    OpponentAbbreviation: g.OpponentAbbreviation,
                    IsHome: g.IsHome,
                    TeamScore: g.Pts,
                    OpponentScore: g.OppPts,
                    Won: g.Win,
                    HasGameDetail: g.HasGameDetail))
                .ToList();

            var totalPts = list.Sum(x => x.Pts);
            var totalFgm = list.Sum(x => x.Fgm);
            var totalFga = list.Sum(x => x.Fga);
            var total3m = list.Sum(x => x.Fg3m);
            var total3a = list.Sum(x => x.Fg3a);
            var totalFtm = list.Sum(x => x.Ftm);
            var totalFta = list.Sum(x => x.Fta);
            var totalReb = list.Sum(x => x.Reb);
            var totalAst = list.Sum(x => x.Ast);
            var totalStl = list.Sum(x => x.Stl);
            var totalBlk = list.Sum(x => x.Blk);
            var totalTov = list.Sum(x => x.Tov);

            var ptsPg = Math.Round((double)totalPts / gp, 1);
            var oppPg = oppPtsByTeam.TryGetValue(abbr, out var opp) && opp.Games > 0
                ? Math.Round((double)opp.OppPts / opp.Games, 1)
                : (double?)null;
            var diff = oppPg.HasValue
                ? Math.Round(ptsPg - oppPg.Value, 1)
                : Math.Round(list.Average(x => x.PlusMinus), 1);

            var fgPct = totalFga > 0 ? Math.Round(totalFgm * 100.0 / totalFga, 1) : 0;
            var fg3Pct = total3a > 0 ? Math.Round(total3m * 100.0 / total3a, 1) : 0;
            var ftPct = totalFta > 0 ? Math.Round(totalFtm * 100.0 / totalFta, 1) : 0;
            var efgPct = totalFga > 0 ? Math.Round((totalFgm + 0.5 * total3m) * 100.0 / totalFga, 1) : 0;
            var tsa = totalFga + 0.44 * totalFta;
            var tsPct = tsa > 0 ? Math.Round(totalPts * 100.0 / (2.0 * tsa), 1) : 0;
            var astTo = totalTov > 0 ? Math.Round((double)totalAst / totalTov, 2) : totalAst;

            teamMeta.TryGetValue(abbr, out var meta);
            var alignment = NbaConferenceCatalog.GetAlignment(abbr);

            allTeamRows.Add(new TeamSeasonStatDto(
                Season: season,
                Abbreviation: abbr,
                FullName: meta?.FullName ?? abbr,
                Nickname: meta?.Nickname ?? abbr,
                Conference: alignment.Conference,
                Division: alignment.Division,
                GamesPlayed: gp,
                Wins: wins,
                Losses: losses,
                WinPct: wPct,
                PtsPerGame: ptsPg,
                OppPtsPerGame: oppPg,
                PointDiff: diff,
                FgPct: fgPct,
                Fg3mPerGame: Math.Round((double)total3m / gp, 1),
                Fg3Pct: fg3Pct,
                FtPct: ftPct,
                EfgPct: efgPct,
                TsPct: tsPct,
                RebPerGame: Math.Round((double)totalReb / gp, 1),
                AstPerGame: Math.Round((double)totalAst / gp, 1),
                StlPerGame: Math.Round((double)totalStl / gp, 1),
                BlkPerGame: Math.Round((double)totalBlk / gp, 1),
                TovPerGame: Math.Round((double)totalTov / gp, 1),
                AstToRatio: astTo,
                PlayerCount: playerCounts.GetValueOrDefault(abbr, 0),
                CurrentStreak: streakCode,
                StreakDescription: streakDesc,
                Last10Wins: l10W,
                Last10Losses: l10L,
                HomeWins: homeW,
                HomeLosses: homeL,
                AwayWins: awayW,
                AwayLosses: awayL,
                RecentGames: recentGames));
        }

        IEnumerable<TeamSeasonStatDto> filtered = allTeamRows;

        if (!string.IsNullOrWhiteSpace(query.Conference)
            && !string.Equals(query.Conference, "All", StringComparison.OrdinalIgnoreCase))
        {
            filtered = filtered.Where(t => string.Equals(t.Conference, query.Conference, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(query.Division)
            && !string.Equals(query.Division, "All", StringComparison.OrdinalIgnoreCase))
        {
            filtered = filtered.Where(t => string.Equals(t.Division, query.Division, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(query.SearchTerm))
        {
            var term = query.SearchTerm.Trim();
            filtered = filtered.Where(t =>
                t.FullName.Contains(term, StringComparison.OrdinalIgnoreCase)
                || t.Abbreviation.Contains(term, StringComparison.OrdinalIgnoreCase)
                || t.Nickname.Contains(term, StringComparison.OrdinalIgnoreCase)
                || t.Conference.Contains(term, StringComparison.OrdinalIgnoreCase)
                || t.Division.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        var sorted = ApplySort(filtered, query.SortBy, query.SortDescending).ToList();
        var avgPts = sorted.Count > 0 ? Math.Round(sorted.Average(t => t.PtsPerGame), 1) : 0;
        var avgTs = sorted.Count > 0 ? Math.Round(sorted.Average(t => t.TsPct), 1) : 0;

        return Result.Success(new TeamStatsQueryResult(
            Season: season,
            TotalTeams: allTeamRows.Count,
            MatchingCount: sorted.Count,
            LeagueAvgPts: avgPts,
            LeagueAvgTsPct: avgTs,
            Teams: sorted));
    }

    private static IEnumerable<TeamSeasonStatDto> ApplySort(
        IEnumerable<TeamSeasonStatDto> source,
        string sortBy,
        bool descending) =>
        sortBy.Trim().ToLowerInvariant() switch
        {
            "team" => descending
                ? source.OrderByDescending(t => t.FullName, StringComparer.OrdinalIgnoreCase)
                : source.OrderBy(t => t.FullName, StringComparer.OrdinalIgnoreCase),
            "conf" => descending
                ? source.OrderByDescending(t => t.Conference).ThenByDescending(t => t.WinPct)
                : source.OrderBy(t => t.Conference).ThenByDescending(t => t.WinPct),
            "gp" => descending ? source.OrderByDescending(t => t.GamesPlayed) : source.OrderBy(t => t.GamesPlayed),
            "w" => descending ? source.OrderByDescending(t => t.Wins) : source.OrderBy(t => t.Wins),
            "l" => descending ? source.OrderByDescending(t => t.Losses) : source.OrderBy(t => t.Losses),
            "pts" => descending ? source.OrderByDescending(t => t.PtsPerGame) : source.OrderBy(t => t.PtsPerGame),
            "opp_pts" => descending
                ? source.OrderByDescending(t => t.OppPtsPerGame ?? double.MinValue)
                : source.OrderBy(t => t.OppPtsPerGame ?? double.MaxValue),
            "diff" => descending ? source.OrderByDescending(t => t.PointDiff) : source.OrderBy(t => t.PointDiff),
            "fg_pct" => descending ? source.OrderByDescending(t => t.FgPct) : source.OrderBy(t => t.FgPct),
            "fg3m" => descending ? source.OrderByDescending(t => t.Fg3mPerGame) : source.OrderBy(t => t.Fg3mPerGame),
            "fg3_pct" => descending ? source.OrderByDescending(t => t.Fg3Pct) : source.OrderBy(t => t.Fg3Pct),
            "ft_pct" => descending ? source.OrderByDescending(t => t.FtPct) : source.OrderBy(t => t.FtPct),
            "efg_pct" => descending ? source.OrderByDescending(t => t.EfgPct) : source.OrderBy(t => t.EfgPct),
            "ts_pct" => descending ? source.OrderByDescending(t => t.TsPct) : source.OrderBy(t => t.TsPct),
            "reb" => descending ? source.OrderByDescending(t => t.RebPerGame) : source.OrderBy(t => t.RebPerGame),
            "ast" => descending ? source.OrderByDescending(t => t.AstPerGame) : source.OrderBy(t => t.AstPerGame),
            "stl" => descending ? source.OrderByDescending(t => t.StlPerGame) : source.OrderBy(t => t.StlPerGame),
            "blk" => descending ? source.OrderByDescending(t => t.BlkPerGame) : source.OrderBy(t => t.BlkPerGame),
            "tov" => descending ? source.OrderByDescending(t => t.TovPerGame) : source.OrderBy(t => t.TovPerGame),
            "ast_to" => descending ? source.OrderByDescending(t => t.AstToRatio) : source.OrderBy(t => t.AstToRatio),
            "l10" => descending ? source.OrderByDescending(t => t.Last10Wins) : source.OrderBy(t => t.Last10Wins),
            _ => descending
                ? source.OrderByDescending(t => t.WinPct).ThenByDescending(t => t.PointDiff)
                : source.OrderBy(t => t.WinPct).ThenBy(t => t.PointDiff)
        };

    private static string ParseOpponent(string matchup, string teamAbbr)
    {
        var parts = matchup.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var last = parts.LastOrDefault()?.Trim().ToUpperInvariant();
        return !string.IsNullOrWhiteSpace(last) && !string.Equals(last, teamAbbr, StringComparison.OrdinalIgnoreCase)
            ? last
            : "OPP";
    }
}
