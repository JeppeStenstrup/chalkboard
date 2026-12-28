using System.Globalization;
using Chalkboard.Core.Common;
using Chalkboard.Core.Nba;
using Chalkboard.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Chalkboard.Data.Nba;

public sealed class TeamHubService(
    IDbContextFactory<ChalkboardDbContext> dbFactory,
    PbpAnalyticsService pbpAnalyticsService)
{
    public async Task<Result<TeamHubDto>> GetTeamHubAsync(
        string teamAbbreviation,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(teamAbbreviation))
        {
            return Result.Failure<TeamHubDto>(
                Error.BadRequest("TeamHub.InvalidTeam", "A team abbreviation is required."));
        }

        var abbr = teamAbbreviation.Trim().ToUpperInvariant();

        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);

        var latestSeason = await dbContext.PlayerGameLogs
            .AsNoTracking()
            .OrderByDescending(x => x.Season)
            .Select(x => x.Season)
            .FirstOrDefaultAsync(cancellationToken)
            ?? await dbContext.PlayerSeasonStats
                .AsNoTracking()
                .OrderByDescending(x => x.Season)
                .Select(x => x.Season)
                .FirstOrDefaultAsync(cancellationToken);

        if (string.IsNullOrWhiteSpace(latestSeason))
        {
            return Result.Failure<TeamHubDto>(
                Error.NotFound("TeamHub.NoData", "No season data has been ingested yet."));
        }

        var teamMeta = await dbContext.Teams
            .AsNoTracking()
            .ToDictionaryAsync(t => t.Abbreviation, StringComparer.OrdinalIgnoreCase, cancellationToken);

        var logs = await dbContext.PlayerGameLogs
            .AsNoTracking()
            .Where(l => l.Season == latestSeason)
            .ToListAsync(cancellationToken);

        var concludedGames = await dbContext.Games
            .AsNoTracking()
            .Where(g => g.Season == latestSeason && g.HomeScore.HasValue && g.AwayScore.HasValue)
            .ToListAsync(cancellationToken);

        var gamesById = concludedGames.ToDictionary(g => g.GameId, StringComparer.OrdinalIgnoreCase);

        // Group all teams' games so we can compute exact league ranks & conference rank
        var teamGamesByAbbr = logs
            .Where(l => !string.IsNullOrWhiteSpace(l.TeamAbbreviation))
            .GroupBy(l => new { Team = l.TeamAbbreviation.Trim().ToUpperInvariant(), l.GameId })
            .Select(g =>
            {
                var first = g.First();
                var matchup = first.Matchup ?? string.Empty;
                var isHome = matchup.Contains("vs.", StringComparison.OrdinalIgnoreCase);
                var opp = ParseOpponent(matchup, g.Key.Team);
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
                            opp = ge.AwayTeamAbbreviation.ToUpperInvariant();
                    }
                    else if (string.Equals(ge.AwayTeamAbbreviation, g.Key.Team, StringComparison.OrdinalIgnoreCase))
                    {
                        oppPts = ge.HomeScore;
                        isHome = false;
                        if (!string.IsNullOrWhiteSpace(ge.HomeTeamAbbreviation))
                            opp = ge.HomeTeamAbbreviation.ToUpperInvariant();
                    }
                }

                oppPts ??= (int)Math.Round(pts - plusMinus);

                return new GameRow(
                    TeamAbbreviation: g.Key.Team,
                    GameId: g.Key.GameId,
                    GameDate: first.GameDate,
                    OpponentAbbreviation: opp,
                    IsHome: isHome,
                    Win: g.Any(x => string.Equals(x.WinLoss, "W", StringComparison.OrdinalIgnoreCase)),
                    Loss: g.Any(x => string.Equals(x.WinLoss, "L", StringComparison.OrdinalIgnoreCase)),
                    Pts: pts,
                    OppPts: oppPts.Value,
                    PointDiff: pts - oppPts.Value,
                    Fgm: g.Sum(x => x.Fgm),
                    Fga: g.Sum(x => x.Fga),
                    Fg3m: g.Sum(x => x.Fg3m),
                    Fg3a: g.Sum(x => x.Fg3a),
                    Fta: g.Sum(x => x.Fta),
                    Reb: g.Sum(x => x.Reb),
                    Ast: g.Sum(x => x.Ast),
                    Tov: g.Sum(x => x.Tov),
                    HasGameDetail: gamesById.ContainsKey(g.Key.GameId));
            })
            .GroupBy(r => r.TeamAbbreviation, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                g => g.Key,
                g => g.OrderByDescending(r => r.GameDate, StringComparer.Ordinal)
                      .ThenByDescending(r => r.GameId, StringComparer.Ordinal)
                      .ToList(),
                StringComparer.OrdinalIgnoreCase);

        if (!teamGamesByAbbr.TryGetValue(abbr, out var teamGamesDesc) || teamGamesDesc.Count == 0)
        {
            return Result.Failure<TeamHubDto>(
                Error.NotFound("TeamHub.TeamNotFound", $"No game data found for team '{abbr}' in {latestSeason}."));
        }

        // Compute season windows for all teams to derive ranks
        var allWindows = teamGamesByAbbr.ToDictionary(
            kvp => kvp.Key,
            kvp => AggregateWindow("Whole Season", kvp.Value),
            StringComparer.OrdinalIgnoreCase);

        var seasonWindow = allWindows[abbr];
        var last10Window = AggregateWindow("Last 10", teamGamesDesc.Take(10).ToList());
        var alignment = NbaConferenceCatalog.GetAlignment(abbr);

        var confRank = allWindows
            .Where(kvp => string.Equals(NbaConferenceCatalog.GetAlignment(kvp.Key).Conference, alignment.Conference, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(kvp => kvp.Value.WinPct)
            .ThenByDescending(kvp => kvp.Value.PointDiff)
            .Select((kvp, idx) => (kvp.Key, Rank: idx + 1))
            .FirstOrDefault(x => string.Equals(x.Key, abbr, StringComparison.OrdinalIgnoreCase))
            .Rank;

        var ranks = ComputeLeagueRanks(abbr, allWindows);
        var (streak, streakDesc) = ComputeStreak(teamGamesDesc);

        var teamLogs = logs
            .Where(l => string.Equals(l.TeamAbbreviation, abbr, StringComparison.OrdinalIgnoreCase))
            .ToList();

        var lastGame = BuildLastGameSummary(teamGamesDesc, teamLogs);
        var seasonLeaders = BuildTopPlayers(teamGamesDesc, teamLogs, maxGames: null);
        var hotHand = BuildTopPlayers(teamGamesDesc, teamLogs, maxGames: 10);

        var gameHistory = teamGamesDesc
            .AsEnumerable()
            .Reverse()
            .Select(g => new TeamRecentGameDto(
                GameId: g.GameId,
                GameDate: g.GameDate,
                TeamAbbreviation: g.TeamAbbreviation,
                OpponentAbbreviation: g.OpponentAbbreviation,
                IsHome: g.IsHome,
                TeamScore: g.Pts,
                OpponentScore: g.OppPts,
                Won: g.Win,
                HasGameDetail: g.HasGameDetail))
            .ToList();

        // Injuries for this team
        var injuriesRaw = await dbContext.PlayerInjuries
            .AsNoTracking()
            .Where(i => i.TeamAbbreviation == abbr && i.Season == latestSeason)
            .ToListAsync(cancellationToken);

        if (injuriesRaw.Count == 0)
        {
            injuriesRaw = await dbContext.PlayerInjuries
                .AsNoTracking()
                .Where(i => i.TeamAbbreviation == abbr)
                .ToListAsync(cancellationToken);
        }

        var teamPlayerStats = await dbContext.PlayerSeasonStats
            .AsNoTracking()
            .Where(p => p.Season == latestSeason && p.TeamAbbreviation == abbr)
            .ToListAsync(cancellationToken);

        var statByName = new Dictionary<string, PlayerSeasonStatEntity>(StringComparer.OrdinalIgnoreCase);
        foreach (var s in teamPlayerStats)
        {
            statByName.TryAdd(NormalizeName(s.PlayerName), s);
        }

        var injuries = injuriesRaw
            .Select(i =>
            {
                statByName.TryGetValue(NormalizeName(i.PlayerName), out var stat);
                var impact = GamePrepPredictionEngine.EstimatePlayerInjuryImpact(
                    i.Status, stat?.MinutesPerGame, stat?.Pts, stat?.Pie);
                return new InjuredPlayerDto(
                    PlayerName: i.PlayerName,
                    TeamAbbreviation: abbr,
                    Position: i.Position,
                    Status: i.Status,
                    InjuryType: i.InjuryType,
                    ReturnDate: i.ReturnDate,
                    ShortComment: i.ShortComment,
                    UpdatedUtc: i.UpdatedUtc,
                    SeasonPtsPerGame: stat is not null ? Math.Round(stat.Pts, 1) : null,
                    SeasonMinutesPerGame: stat is not null ? Math.Round(stat.MinutesPerGame, 1) : null,
                    SeasonPie: stat?.Pie,
                    ImpactPoints: impact);
            })
            .OrderByDescending(i => i.ImpactPoints)
            .ThenBy(i => i.PlayerName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        // Next 5 upcoming games for this team
        var todayStr = DateTime.UtcNow.AddDays(-1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var scheduled = await dbContext.ScheduledGames
            .AsNoTracking()
            .Where(g => g.GameStatus == 1
                        && string.Compare(g.GameDate, todayStr) >= 0
                        && (g.HomeTeamAbbreviation == abbr || g.AwayTeamAbbreviation == abbr))
            .OrderBy(g => g.GameTimeUtc ?? g.GameDate)
            .ThenBy(g => g.GameId)
            .Take(5)
            .ToListAsync(cancellationToken);

        var upcoming = scheduled.Select(s =>
        {
            var isHome = string.Equals(s.HomeTeamAbbreviation, abbr, StringComparison.OrdinalIgnoreCase);
            var oppAbbr = isHome ? s.AwayTeamAbbreviation : s.HomeTeamAbbreviation;
            teamMeta.TryGetValue(oppAbbr, out var oppMeta);
            allWindows.TryGetValue(oppAbbr, out var oppWin);
            return new TeamUpcomingBriefDto(
                GameId: s.GameId,
                GameDate: s.GameDate,
                GameTimeUtc: s.GameTimeUtc,
                StatusText: s.StatusText,
                OpponentAbbreviation: oppAbbr,
                OpponentFullName: oppMeta?.FullName ?? oppAbbr,
                OpponentRecord: oppWin is not null ? $"{oppWin.Wins}-{oppWin.Losses}" : "—",
                IsHome: isHome,
                ArenaCity: s.ArenaCity,
                Broadcaster: s.Broadcaster);
        }).ToList();

        teamMeta.TryGetValue(abbr, out var meta);
        var homeGames = teamGamesDesc.Where(g => g.IsHome).ToList();
        var awayGames = teamGamesDesc.Where(g => !g.IsHome).ToList();

        var teamLogDtos = logs
            .Where(l => string.Equals(l.TeamAbbreviation, abbr, StringComparison.OrdinalIgnoreCase))
            .Select(MatchupBlueprintService.MapLog)
            .ToList();
        var consistency = PlayerConsistencyEngine.BuildTeamConsistency(teamLogDtos);

        var assistWebsRes = await pbpAnalyticsService.GetLeagueSeasonAssistWebsAsync(latestSeason, cancellationToken);
        AssistWebDto? seasonAssistWeb = null;
        if (assistWebsRes.TryGetValue(out var webs) && webs.TryGetValue(abbr, out var aw))
        {
            seasonAssistWeb = aw;
        }

        return Result.Success(new TeamHubDto(
            Season: latestSeason,
            Abbreviation: abbr,
            FullName: meta?.FullName ?? abbr,
            Nickname: meta?.Nickname ?? abbr,
            Conference: alignment.Conference,
            Division: alignment.Division,
            ConferenceRank: confRank,
            CurrentStreak: streak,
            StreakDescription: streakDesc,
            HomeWins: homeGames.Count(g => g.Win),
            HomeLosses: homeGames.Count(g => g.Loss),
            AwayWins: awayGames.Count(g => g.Win),
            AwayLosses: awayGames.Count(g => g.Loss),
            SeasonWindow: seasonWindow,
            Last10Window: last10Window,
            LastGame: lastGame,
            Ranks: ranks,
            SeasonLeaders: seasonLeaders,
            HotHandPlayers: hotHand,
            GameHistory: gameHistory,
            Injuries: injuries,
            UpcomingGames: upcoming,
            SeasonAssistWeb: seasonAssistWeb,
            PlayerConsistency: consistency));
    }

    private static TeamStatRanksDto ComputeLeagueRanks(
        string abbr,
        Dictionary<string, TeamPulseWindowDto> allWindows)
    {
        int RankDesc(Func<TeamPulseWindowDto, double> selector) =>
            allWindows
                .OrderByDescending(kvp => selector(kvp.Value))
                .Select((kvp, idx) => (kvp.Key, Rank: idx + 1))
                .FirstOrDefault(x => string.Equals(x.Key, abbr, StringComparison.OrdinalIgnoreCase))
                .Rank;

        int RankAsc(Func<TeamPulseWindowDto, double> selector) =>
            allWindows
                .OrderBy(kvp => selector(kvp.Value))
                .Select((kvp, idx) => (kvp.Key, Rank: idx + 1))
                .FirstOrDefault(x => string.Equals(x.Key, abbr, StringComparison.OrdinalIgnoreCase))
                .Rank;

        return new TeamStatRanksDto(
            TotalTeams: allWindows.Count,
            PtsRank: RankDesc(w => w.PtsPerGame),
            OppPtsRank: RankAsc(w => w.OppPtsPerGame ?? double.MaxValue),
            PointDiffRank: RankDesc(w => w.PointDiff),
            FgPctRank: RankDesc(w => w.FgPct),
            Fg3PctRank: RankDesc(w => w.Fg3Pct),
            TsPctRank: RankDesc(w => w.TsPct),
            RebRank: RankDesc(w => w.RebPerGame),
            AstRank: RankDesc(w => w.AstPerGame),
            TovRank: RankAsc(w => w.TovPerGame));
    }

    private static TeamPulseWindowDto AggregateWindow(string label, List<GameRow> games)
    {
        var gp = games.Count;
        if (gp == 0)
            return new TeamPulseWindowDto(label, 0, 0, 0, 0, 0, null, 0, 0, 0, 0, 0, 0, 0);

        var wins = games.Count(g => g.Win);
        var losses = games.Count(g => g.Loss);
        var totalPts = games.Sum(g => g.Pts);
        var totalFgm = games.Sum(g => g.Fgm);
        var totalFga = games.Sum(g => g.Fga);
        var total3m = games.Sum(g => g.Fg3m);
        var total3a = games.Sum(g => g.Fg3a);
        var totalFta = games.Sum(g => g.Fta);
        var totalReb = games.Sum(g => g.Reb);
        var totalAst = games.Sum(g => g.Ast);
        var totalTov = games.Sum(g => g.Tov);

        var ptsPg = Math.Round((double)totalPts / gp, 1);
        var oppPg = Math.Round(games.Average(g => g.OppPts), 1);
        var diff = Math.Round(games.Average(g => g.PointDiff), 1);
        var fgPct = totalFga > 0 ? Math.Round(totalFgm * 100.0 / totalFga, 1) : 0;
        var fg3Pct = total3a > 0 ? Math.Round(total3m * 100.0 / total3a, 1) : 0;
        var tsa = totalFga + 0.44 * totalFta;
        var tsPct = tsa > 0 ? Math.Round(totalPts * 100.0 / (2.0 * tsa), 1) : 0;

        return new TeamPulseWindowDto(
            Label: label,
            GamesPlayed: gp,
            Wins: wins,
            Losses: losses,
            WinPct: Math.Round(wins * 100.0 / gp, 1),
            PtsPerGame: ptsPg,
            OppPtsPerGame: oppPg,
            PointDiff: diff,
            FgPct: fgPct,
            Fg3Pct: fg3Pct,
            TsPct: tsPct,
            RebPerGame: Math.Round((double)totalReb / gp, 1),
            AstPerGame: Math.Round((double)totalAst / gp, 1),
            TovPerGame: Math.Round((double)totalTov / gp, 1));
    }

    private static (string Code, string Description) ComputeStreak(List<GameRow> gamesDesc)
    {
        if (gamesDesc.Count == 0) return ("—", "No games played");
        var firstIsWin = gamesDesc[0].Win;
        var count = 0;
        foreach (var g in gamesDesc)
        {
            if (g.Win == firstIsWin && (g.Win || g.Loss)) count++;
            else break;
        }
        if (count == 0) return ("—", "No active streak");
        var code = $"{(firstIsWin ? "W" : "L")}{count}";
        var desc = firstIsWin
            ? $"{count}-game winning streak"
            : $"{count}-game losing streak";
        return (code, desc);
    }

    private static LastGameSummaryDto? BuildLastGameSummary(
        List<GameRow> gamesDesc,
        List<PlayerGameLogEntity> teamLogs)
    {
        var last = gamesDesc.FirstOrDefault();
        if (last is null) return null;

        var topPerformers = teamLogs
            .Where(l => string.Equals(l.GameId, last.GameId, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(l => l.Pts)
            .ThenByDescending(l => l.Reb + l.Ast)
            .Take(3)
            .Select(l => new LastGamePerformerDto(
                l.PlayerId, l.PlayerName, Math.Round(l.Minutes, 1),
                l.Pts, l.Reb, l.Ast, l.Stl, l.Blk,
                l.Fgm, l.Fga, l.Fg3m, l.Fg3a, l.PlusMinus))
            .ToList();

        var fgPct = last.Fga > 0 ? Math.Round(last.Fgm * 100.0 / last.Fga, 1) : 0;
        var fg3Pct = last.Fg3a > 0 ? Math.Round(last.Fg3m * 100.0 / last.Fg3a, 1) : 0;
        var tsa = last.Fga + 0.44 * last.Fta;
        var tsPct = tsa > 0 ? Math.Round(last.Pts * 100.0 / (2.0 * tsa), 1) : 0;

        return new LastGameSummaryDto(
            last.GameId, last.GameDate, last.OpponentAbbreviation, last.IsHome,
            last.Pts, last.OppPts, last.Win, fgPct, fg3Pct, tsPct,
            last.Reb, last.Ast, last.Tov, topPerformers);
    }

    private static IReadOnlyList<HotHandPlayerDto> BuildTopPlayers(
        List<GameRow> gamesDesc,
        List<PlayerGameLogEntity> teamLogs,
        int? maxGames)
    {
        var windowGames = maxGames.HasValue ? gamesDesc.Take(maxGames.Value) : gamesDesc;
        var windowIds = windowGames.Select(g => g.GameId).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (windowIds.Count == 0) return [];

        var minGp = Math.Min(3, windowIds.Count);
        return teamLogs
            .Where(l => windowIds.Contains(l.GameId))
            .GroupBy(l => new { l.PlayerId, l.PlayerName })
            .Select(g =>
            {
                var gp = g.Count();
                var pts = g.Sum(x => x.Pts);
                var fga = g.Sum(x => x.Fga);
                var fta = g.Sum(x => x.Fta);
                var tsa = fga + 0.44 * fta;
                var tsPct = tsa > 0 ? Math.Round(pts * 100.0 / (2.0 * tsa), 1) : 0;
                return new HotHandPlayerDto(
                    g.Key.PlayerId, g.Key.PlayerName, gp,
                    Math.Round((double)pts / gp, 1),
                    Math.Round((double)g.Sum(x => x.Reb) / gp, 1),
                    Math.Round((double)g.Sum(x => x.Ast) / gp, 1),
                    tsPct,
                    Math.Round(g.Average(x => x.PlusMinus), 1));
            })
            .Where(p => p.GamesPlayed >= minGp)
            .OrderByDescending(p => p.PtsPerGame + p.AstPerGame * 0.6 + p.RebPerGame * 0.4)
            .Take(3)
            .ToList();
    }

    private static string ParseOpponent(string matchup, string teamAbbr)
    {
        var parts = matchup.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var last = parts.LastOrDefault()?.Trim().ToUpperInvariant();
        return !string.IsNullOrWhiteSpace(last) && !string.Equals(last, teamAbbr, StringComparison.OrdinalIgnoreCase)
            ? last
            : "OPP";
    }

    private static string NormalizeName(string name)
    {
        var cleaned = name.Trim().ToLowerInvariant()
            .Replace(".", string.Empty)
            .Replace("'", string.Empty)
            .Replace("-", " ");
        foreach (var suffix in new[] { " jr", " sr", " iii", " ii", " iv" })
        {
            if (cleaned.EndsWith(suffix, StringComparison.Ordinal))
                cleaned = cleaned[..^suffix.Length].TrimEnd();
        }
        return cleaned;
    }

    private sealed record GameRow(
        string TeamAbbreviation,
        string GameId,
        string GameDate,
        string OpponentAbbreviation,
        bool IsHome,
        bool Win,
        bool Loss,
        int Pts,
        int OppPts,
        int PointDiff,
        int Fgm,
        int Fga,
        int Fg3m,
        int Fg3a,
        int Fta,
        int Reb,
        int Ast,
        int Tov,
        bool HasGameDetail);
}
