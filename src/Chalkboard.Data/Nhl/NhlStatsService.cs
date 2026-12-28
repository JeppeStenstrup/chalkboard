using Chalkboard.Core.Common;
using Chalkboard.Core.Court;
using Chalkboard.Core.Nba;
using Chalkboard.Core.Nhl;
using Chalkboard.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Chalkboard.Data.Nhl;

public sealed record NhlTeamRowDto(
    NhlTeamEntity Team,
    double GoalsForPerGame,
    double GoalsAgainstPerGame,
    IReadOnlyList<NhlTeamRecentGameDto> RecentGames);

public sealed record NhlTeamHubDto(
    string Season,
    NhlTeamEntity Team,
    NhlTeamPulseWindowDto SeasonWindow,
    NhlTeamPulseWindowDto Last10Window,
    NhlLastGameSummaryDto? LastGame,
    int GoalsForRank,
    int GoalsAgainstRank,
    int PowerPlayRank,
    int PenaltyKillRank,
    int TotalTeams,
    IReadOnlyList<NhlSkaterSeasonStatEntity> SeasonLeaders,
    IReadOnlyList<NhlGoalieSeasonStatEntity> Goalies,
    IReadOnlyList<NhlTeamRecentGameDto> GameHistory,
    IReadOnlyList<NhlPlayerInjuryEntity> Injuries,
    IReadOnlyList<NhlGameEntity> UpcomingGames,
    NhlAssistWebDto? SeasonAssistWeb,
    IReadOnlyList<NhlPlayerConsistencyRowDto> SkaterConsistency);

public sealed class NhlStatsService(IDbContextFactory<ChalkboardDbContext> dbFactory)
{
    public async Task<Result<IReadOnlyList<NhlTeamRowDto>>> QueryTeamStatsAsync(
        string? conference = null,
        string? division = null,
        string? search = null,
        string sortBy = "pts",
        bool desc = true,
        CancellationToken ct = default)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(ct);
        var teams = await dbContext.NhlTeams.AsNoTracking().ToListAsync(ct);
        var games = await dbContext.NhlGames.AsNoTracking()
            .Where(g => g.GameStatus == 3)
            .OrderByDescending(g => g.GameDate).ThenByDescending(g => g.GameId)
            .ToListAsync(ct);
        var pbpIds = new HashSet<string>(
            await dbContext.NhlPlayByPlayEvents.AsNoTracking().Select(e => e.GameId).Distinct().ToListAsync(ct),
            StringComparer.OrdinalIgnoreCase);

        IEnumerable<NhlTeamEntity> q = teams;
        if (!string.IsNullOrWhiteSpace(conference) && !string.Equals(conference, "All", StringComparison.OrdinalIgnoreCase))
            q = q.Where(t => string.Equals(t.Conference, conference, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(division) && !string.Equals(division, "All", StringComparison.OrdinalIgnoreCase))
            q = q.Where(t => string.Equals(t.Division, division, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            q = q.Where(t => t.FullName.Contains(term, StringComparison.OrdinalIgnoreCase)
                             || t.Abbreviation.Contains(term, StringComparison.OrdinalIgnoreCase)
                             || t.Division.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        var rows = q.Select(t =>
        {
            var gp = Math.Max(1, t.GamesPlayed);
            var recent = games
                .Where(g => g.HomeTeamAbbreviation == t.Abbreviation || g.AwayTeamAbbreviation == t.Abbreviation)
                .Take(10)
                .Select(g =>
                {
                    var isHome = g.HomeTeamAbbreviation == t.Abbreviation;
                    var gf = isHome ? (g.HomeScore ?? 0) : (g.AwayScore ?? 0);
                    var ga = isHome ? (g.AwayScore ?? 0) : (g.HomeScore ?? 0);
                    var won = gf > ga;
                    var otl = !won && g.LastPeriodType is "OT" or "SO";
                    return new NhlTeamRecentGameDto(g.GameId, g.GameDate, t.Abbreviation,
                        isHome ? g.AwayTeamAbbreviation : g.HomeTeamAbbreviation,
                        isHome, gf, ga, won, otl, pbpIds.Contains(g.GameId));
                })
                .Reverse().ToList();

            return new NhlTeamRowDto(t, (double)t.GoalsFor / gp, (double)t.GoalsAgainst / gp, recent);
        }).ToList();

        Func<NhlTeamRowDto, object> keySel = sortBy switch
        {
            "team" => r => r.Team.FullName,
            "gp" => r => r.Team.GamesPlayed,
            "w" => r => r.Team.Wins,
            "l" => r => r.Team.Losses,
            "otl" => r => r.Team.OtLosses,
            "p_pct" => r => r.Team.PointPct ?? 0,
            "gf" => r => r.GoalsForPerGame,
            "ga" => r => r.GoalsAgainstPerGame,
            "diff" => r => r.Team.GoalDiff,
            "sf" => r => r.Team.ShotsForPerGame ?? 0,
            "sa" => r => r.Team.ShotsAgainstPerGame ?? 0,
            "pp" => r => r.Team.PowerPlayPct ?? 0,
            "pk" => r => r.Team.PenaltyKillPct ?? 0,
            "fo" => r => r.Team.FaceoffWinPct ?? 0,
            _ => r => r.Team.Points
        };

        rows = (desc ? rows.OrderByDescending(keySel) : rows.OrderBy(keySel)).ToList();
        return Result.Success<IReadOnlyList<NhlTeamRowDto>>(rows);
    }

    public async Task<Result<NhlTeamHubDto>> GetTeamHubAsync(string teamAbbr, CancellationToken ct = default)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(ct);
        var abbr = teamAbbr.Trim().ToUpperInvariant();
        var teams = await dbContext.NhlTeams.AsNoTracking().ToListAsync(ct);
        var team = teams.FirstOrDefault(t => string.Equals(t.Abbreviation, abbr, StringComparison.OrdinalIgnoreCase));
        if (team is null)
            return Result.Failure<NhlTeamHubDto>(Error.NotFound("Nhl.TeamNotFound", $"NHL team '{abbr}' not found."));

        var season = await dbContext.NhlGames.AsNoTracking()
            .OrderByDescending(g => g.Season).Select(g => g.Season).FirstOrDefaultAsync(ct) ?? string.Empty;

        var completedGames = await dbContext.NhlGames.AsNoTracking()
            .Where(g => (string.IsNullOrEmpty(season) || g.Season == season) && g.GameStatus == 3
                        && (g.HomeTeamAbbreviation == abbr || g.AwayTeamAbbreviation == abbr))
            .OrderByDescending(g => g.GameDate).ThenByDescending(g => g.GameId)
            .ToListAsync(ct);

        var pbpIds = new HashSet<string>(
            await dbContext.NhlPlayByPlayEvents.AsNoTracking().Select(e => e.GameId).Distinct().ToListAsync(ct),
            StringComparer.OrdinalIgnoreCase);

        var history = completedGames.Select(g =>
        {
            var isHome = g.HomeTeamAbbreviation == abbr;
            var gf = isHome ? (g.HomeScore ?? 0) : (g.AwayScore ?? 0);
            var ga = isHome ? (g.AwayScore ?? 0) : (g.HomeScore ?? 0);
            var won = gf > ga;
            var otl = !won && g.LastPeriodType is "OT" or "SO";
            return new NhlTeamRecentGameDto(g.GameId, g.GameDate, abbr,
                isHome ? g.AwayTeamAbbreviation : g.HomeTeamAbbreviation, isHome, gf, ga, won, otl, pbpIds.Contains(g.GameId));
        }).ToList();

        var teamLogs = await dbContext.NhlTeamGameLogs.AsNoTracking()
            .Where(l => l.TeamAbbreviation == abbr && (string.IsNullOrEmpty(season) || l.Season == season))
            .OrderByDescending(l => l.GameDate).ToListAsync(ct);

        var gp = Math.Max(1, team.GamesPlayed);
        var seasonWin = new NhlTeamPulseWindowDto("Whole Season", team.GamesPlayed, team.Wins, team.Losses, team.OtLosses,
            (team.PointPct ?? 0.5) * 100.0, (double)team.GoalsFor / gp, (double)team.GoalsAgainst / gp, (double)team.GoalDiff / gp,
            team.ShotsForPerGame ?? 29.5, team.ShotsAgainstPerGame ?? 29.5,
            team.PowerPlayPct ?? 20.0, team.PenaltyKillPct ?? 80.0, team.FaceoffWinPct ?? 50.0);

        var l10Games = history.Take(10).ToList();
        var l10N = Math.Max(1, l10Games.Count);
        var l10W = l10Games.Count(g => g.Won);
        var l10Otl = l10Games.Count(g => g.OtLoss);
        var l10Logs = teamLogs.Take(10).ToList();
        var l10Win = new NhlTeamPulseWindowDto("Last 10", l10Games.Count, l10W, l10Games.Count - l10W - l10Otl, l10Otl,
            (l10W * 2.0 + l10Otl) / (l10N * 2.0) * 100.0,
            l10Games.Sum(g => g.GoalsFor) / (double)l10N, l10Games.Sum(g => g.GoalsAgainst) / (double)l10N,
            l10Games.Sum(g => g.Margin) / (double)l10N,
            l10Logs.Count > 0 ? l10Logs.Average(x => x.ShotsFor) : (team.ShotsForPerGame ?? 29.5),
            l10Logs.Count > 0 ? l10Logs.Average(x => x.ShotsAgainst) : (team.ShotsAgainstPerGame ?? 29.5),
            team.PowerPlayPct ?? 20.0, team.PenaltyKillPct ?? 80.0, team.FaceoffWinPct ?? 50.0);

        NhlLastGameSummaryDto? lastGame = null;
        if (history.FirstOrDefault() is { } lg)
        {
            var lgTeamLog = teamLogs.FirstOrDefault(l => l.GameId == lg.GameId);
            var lgSkaters = await dbContext.NhlSkaterGameLogs.AsNoTracking()
                .Where(s => s.GameId == lg.GameId && s.TeamAbbreviation == abbr)
                .OrderByDescending(s => s.Points).ThenByDescending(s => s.Goals).Take(4).ToListAsync(ct);
            lastGame = new NhlLastGameSummaryDto(
                lg.GameId, lg.GameDate, lg.OpponentAbbreviation, lg.IsHome, lg.GoalsFor, lg.GoalsAgainst, lg.Won, lg.OtLoss,
                lgTeamLog?.ShotsFor ?? 0, lgTeamLog?.ShotsAgainst ?? 0,
                lgSkaters.Select(MapSkaterLog).ToList(), null);
        }

        var gfRank = teams.OrderByDescending(t => (double)t.GoalsFor / Math.Max(1, t.GamesPlayed)).ToList().FindIndex(t => t.Abbreviation == abbr) + 1;
        var gaRank = teams.OrderBy(t => (double)t.GoalsAgainst / Math.Max(1, t.GamesPlayed)).ToList().FindIndex(t => t.Abbreviation == abbr) + 1;
        var ppRank = teams.OrderByDescending(t => t.PowerPlayPct ?? 0).ToList().FindIndex(t => t.Abbreviation == abbr) + 1;
        var pkRank = teams.OrderByDescending(t => t.PenaltyKillPct ?? 0).ToList().FindIndex(t => t.Abbreviation == abbr) + 1;

        var skaters = await dbContext.NhlSkaterSeasonStats.AsNoTracking()
            .Where(s => s.TeamAbbreviation == abbr).OrderByDescending(s => s.Points).Take(6).ToListAsync(ct);
        var goalies = await dbContext.NhlGoalieSeasonStats.AsNoTracking()
            .Where(g => g.TeamAbbreviation == abbr).OrderByDescending(g => g.GamesPlayed).ToListAsync(ct);
        var injuries = await dbContext.NhlPlayerInjuries.AsNoTracking()
            .Where(i => i.TeamAbbreviation == abbr).ToListAsync(ct);
        var upcoming = await dbContext.NhlGames.AsNoTracking()
            .Where(g => g.GameStatus != 3 && (g.HomeTeamAbbreviation == abbr || g.AwayTeamAbbreviation == abbr))
            .OrderBy(g => g.GameDate).Take(5).ToListAsync(ct);

        var teamGoalEvents = await dbContext.NhlPlayByPlayEvents.AsNoTracking()
            .Where(e => e.EventType == "goal" && e.TeamAbbreviation == abbr)
            .Select(e => new NhlPbpInput(e.EventId, e.Period, e.TimeInPeriod, e.TimeRemaining, e.SecondsRemaining,
                e.SituationCode, e.TeamAbbreviation, e.PlayerId, e.PlayerName, e.Assist1PlayerId, e.Assist1PlayerName,
                e.Assist2PlayerId, e.Assist2PlayerName, e.GoalieId, e.EventType, e.ShotType, e.ZoneCode,
                e.XCoord, e.YCoord, e.ScoreHome, e.ScoreAway, e.Description, e.HasGoalReplay))
            .ToListAsync(ct);

        var assistWeb = teamGoalEvents.Count > 0 ? NhlGameDnaEngine.BuildAssistWeb(abbr, abbr, teamGoalEvents) : null;

        var skaterLogs = await dbContext.NhlSkaterGameLogs.AsNoTracking()
            .Where(s => s.TeamAbbreviation == abbr && (string.IsNullOrEmpty(season) || s.Season == season))
            .ToListAsync(ct);
        var consistency = NhlPlayerConsistencyEngine.BuildTeamConsistency(skaterLogs.Select(MapSkaterLog).ToList());

        return Result.Success(new NhlTeamHubDto(
            season, team, seasonWin, l10Win, lastGame,
            gfRank, gaRank, ppRank, pkRank, teams.Count,
            skaters, goalies, history, injuries, upcoming, assistWeb, consistency));
    }

    public async Task<Result<(IReadOnlyList<NhlSkaterSeasonDto> Skaters, IReadOnlyList<NhlGoalieSeasonDto> Goalies)>>
        GetSeasonPlayerStatsAsync(
            string? teamAbbr = null,
            string? search = null,
            int minGp = 0,
            double minToi = 0,
            IReadOnlyList<NumericStatRule>? rules = null,
            string sortBy = "pts",
            bool desc = true,
            CancellationToken ct = default)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(ct);
        var bioMap = (await dbContext.NhlPlayers.AsNoTracking().ToListAsync(ct))
            .ToDictionary(p => p.PlayerId);

        var rawSkaters = await dbContext.NhlSkaterSeasonStats.AsNoTracking().ToListAsync(ct);
        var rawGoalies = await dbContext.NhlGoalieSeasonStats.AsNoTracking().ToListAsync(ct);

        var skaters = rawSkaters.Select(s =>
        {
            bioMap.TryGetValue(s.PlayerId, out var bio);
            return new NhlSkaterSeasonDto(
                s.PlayerId, s.PlayerName, s.TeamAbbreviation, s.Position, s.GamesPlayed,
                s.Goals, s.Assists, s.Points, s.PlusMinus, s.PenaltyMinutes,
                s.PowerPlayGoals, s.ShorthandedGoals, s.GameWinningGoals, s.OvertimeGoals,
                s.Shots, Math.Round((s.ShootingPct ?? 0.0) * 100.0, 1),
                Math.Round((s.AvgToiSeconds ?? 0.0) / 60.0, 1),
                Math.Round(s.AvgShiftsPerGame ?? 0.0, 1),
                Math.Round((s.FaceoffWinPct ?? 0.0) * 100.0, 1),
                bio?.BirthCountry, bio?.SweaterNumber, bio?.ShootsCatches);
        }).AsEnumerable();

        var goalies = rawGoalies.Select(g => new NhlGoalieSeasonDto(
            g.PlayerId, g.PlayerName, g.TeamAbbreviation, g.GamesPlayed, g.GamesStarted,
            g.Wins, g.Losses, g.OtLosses, g.GoalsAgainstAvg ?? 0.0, g.SavePct ?? 0.0,
            g.ShotsAgainst, g.Saves, g.GoalsAgainst, g.Shutouts, Math.Round(g.ToiSeconds / 60.0, 0))).AsEnumerable();

        if (!string.IsNullOrWhiteSpace(teamAbbr))
        {
            var abbr = teamAbbr.Trim().ToUpperInvariant();
            skaters = skaters.Where(s => s.TeamAbbreviation == abbr);
            goalies = goalies.Where(g => g.TeamAbbreviation == abbr);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            skaters = skaters.Where(s => s.PlayerName.Contains(term, StringComparison.OrdinalIgnoreCase)
                                         || s.TeamAbbreviation.Contains(term, StringComparison.OrdinalIgnoreCase)
                                         || (s.BirthCountry?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false));
            goalies = goalies.Where(g => g.PlayerName.Contains(term, StringComparison.OrdinalIgnoreCase)
                                         || g.TeamAbbreviation.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        if (minGp > 0)
        {
            skaters = skaters.Where(s => s.GamesPlayed >= minGp);
            goalies = goalies.Where(g => g.GamesPlayed >= minGp);
        }

        if (minToi > 0)
            skaters = skaters.Where(s => s.AvgToiMinutes >= minToi);

        if (rules is { Count: > 0 })
        {
            skaters = skaters.Where(s => rules.All(r =>
            {
                var v = NhlStatFieldCatalog.ReadSkaterSeason(s, r.StatKey);
                return v.HasValue && r.Operator switch
                {
                    StatComparisonOperator.GreaterThanOrEqual => v.Value >= r.Value,
                    StatComparisonOperator.LessThanOrEqual => v.Value <= r.Value,
                    StatComparisonOperator.Equal => Math.Abs(v.Value - r.Value) < 0.001,
                    _ => false
                };
            }));
        }

        Func<NhlSkaterSeasonDto, object> skSort = sortBy switch
        {
            "player" => s => s.PlayerName,
            "team" => s => s.TeamAbbreviation,
            "gp" => s => s.GamesPlayed,
            "g" => s => s.Goals,
            "a" => s => s.Assists,
            "plus_minus" => s => s.PlusMinus,
            "ppg" => s => s.PowerPlayGoals,
            "shg" => s => s.ShorthandedGoals,
            "gwg" => s => s.GameWinningGoals,
            "sog" => s => s.Shots,
            "sh_pct" => s => s.ShootingPct,
            "toi" => s => s.AvgToiMinutes,
            "fo_pct" => s => s.FaceoffWinPct,
            "pim" => s => s.PenaltyMinutes,
            _ => s => s.Points
        };

        var skList = (desc ? skaters.OrderByDescending(skSort) : skaters.OrderBy(skSort)).ToList();
        var glList = goalies.OrderByDescending(g => g.Wins).ThenByDescending(g => g.SavePct).ToList();
        return Result.Success<(IReadOnlyList<NhlSkaterSeasonDto>, IReadOnlyList<NhlGoalieSeasonDto>)>((skList, glList));
    }

    public async Task<Result<NhlLeagueSpatialSummaryDto>> GetLeagueSpatialSummaryAsync(string season, CancellationToken ct = default)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(ct);
        var games = await dbContext.NhlGames.AsNoTracking()
            .Where(g => string.IsNullOrEmpty(season) || g.Season == season)
            .Select(g => new { g.GameId, g.HomeTeamAbbreviation, g.AwayTeamAbbreviation })
            .ToDictionaryAsync(g => g.GameId, StringComparer.OrdinalIgnoreCase, ct);

        var rawShots = await dbContext.NhlShots.AsNoTracking()
            .Where(s => string.IsNullOrEmpty(season) || s.Season == season)
            .ToListAsync(ct);

        var inputs = new List<NhlShotInput>(rawShots.Count);
        foreach (var s in rawShots)
        {
            if (!games.TryGetValue(s.GameId, out var g)) continue;
            var opp = string.Equals(s.TeamAbbreviation, g.HomeTeamAbbreviation, StringComparison.OrdinalIgnoreCase)
                ? g.AwayTeamAbbreviation : g.HomeTeamAbbreviation;
            inputs.Add(new NhlShotInput(s.GameId, s.TeamAbbreviation, opp, s.PlayerName, s.PlayerId,
                s.EventType, s.ShotType, s.SituationCode, s.XCoord, s.YCoord, s.IsGoal));
        }

        return Result.Success(NhlSpatialEngine.BuildLeagueSummary(season, inputs));
    }

    public async Task<Result<NhlMatchupBlueprintDto>> GetMatchupBlueprintAsync(
        string season,
        string favoriteTeam,
        string opponentTeam,
        bool favoriteIsHome,
        CancellationToken ct = default)
    {
        var spatialRes = await GetLeagueSpatialSummaryAsync(season, ct);
        NhlTeamSpatialProfileDto? favSp = null, oppSp = null;
        if (spatialRes.TryGetValue(out var sp))
        {
            sp.Teams.TryGetValue(favoriteTeam, out favSp);
            sp.Teams.TryGetValue(opponentTeam, out oppSp);
        }

        var favAtk = NhlSpatialEngine.BuildRinkClash(favoriteTeam, opponentTeam, favSp, oppSp);
        var oppAtk = NhlSpatialEngine.BuildRinkClash(opponentTeam, favoriteTeam, oppSp, favSp);

        await using var dbContext = await dbFactory.CreateDbContextAsync(ct);
        var periodWave = await BuildPeriodWaveAsync(dbContext, season, favoriteTeam, opponentTeam, ct);
        var favRipples = await BuildInjuryRipplesAsync(dbContext, season, favoriteTeam, ct);
        var oppRipples = await BuildInjuryRipplesAsync(dbContext, season, opponentTeam, ct);

        var summary = favAtk is not null && oppAtk is not null
            ? $"Rink Clash: {favoriteTeam} ({favAtk.ExpectedGoalsEdgePer100Shots:+0.0;-0.0} vs lg/100) vs {opponentTeam} ({oppAtk.ExpectedGoalsEdgePer100Shots:+0.0;-0.0})"
            : null;

        return Result.Success(new NhlMatchupBlueprintDto(
            season, favoriteTeam, opponentTeam, favoriteIsHome, favAtk, oppAtk, favSp, oppSp,
            periodWave, favRipples, oppRipples, summary));
    }

    private static async Task<NhlMatchupPeriodWaveDto?> BuildPeriodWaveAsync(
        ChalkboardDbContext dbContext,
        string season,
        string favoriteTeam,
        string opponentTeam,
        CancellationToken ct)
    {
        var games = await dbContext.NhlGames.AsNoTracking()
            .Where(g => (string.IsNullOrEmpty(season) || g.Season == season) && g.GameStatus == 3
                        && (g.HomeTeamAbbreviation == favoriteTeam || g.AwayTeamAbbreviation == favoriteTeam
                            || g.HomeTeamAbbreviation == opponentTeam || g.AwayTeamAbbreviation == opponentTeam))
            .Select(g => new { g.GameId, g.HomeTeamAbbreviation, g.AwayTeamAbbreviation })
            .ToListAsync(ct);

        if (games.Count == 0) return null;
        var gIds = games.Select(g => g.GameId).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var goals = await dbContext.NhlPlayByPlayEvents.AsNoTracking()
            .Where(e => gIds.Contains(e.GameId) && e.EventType == "goal" && e.Period >= 1 && e.Period <= 4)
            .Select(e => new { e.GameId, e.Period, e.TeamAbbreviation })
            .ToListAsync(ct);

        if (goals.Count == 0) return null;

        var favGames = games.Where(g => g.HomeTeamAbbreviation == favoriteTeam || g.AwayTeamAbbreviation == favoriteTeam).Select(g => g.GameId).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var oppGames = games.Where(g => g.HomeTeamAbbreviation == opponentTeam || g.AwayTeamAbbreviation == opponentTeam).Select(g => g.GameId).ToHashSet(StringComparer.OrdinalIgnoreCase);

        double AvgPeriodDiff(HashSet<string> teamGameIds, string teamAbbr, int period)
        {
            if (teamGameIds.Count == 0) return 0.0;
            var pGoals = goals.Where(g => teamGameIds.Contains(g.GameId) && g.Period == period).ToList();
            var gf = pGoals.Count(g => string.Equals(g.TeamAbbreviation, teamAbbr, StringComparison.OrdinalIgnoreCase));
            var ga = pGoals.Count - gf;
            return Math.Round((double)(gf - ga) / teamGameIds.Count, 2);
        }

        var periods = new List<NhlPeriodWaveDto>();
        foreach (var p in new[] { 1, 2, 3, 4 })
        {
            var fDiff = AvgPeriodDiff(favGames, favoriteTeam, p);
            var oDiff = AvgPeriodDiff(oppGames, opponentTeam, p);
            periods.Add(new NhlPeriodWaveDto(p, NhlSituationFormatter.FormatPeriod(p), fDiff, oDiff, Math.Round(fDiff - oDiff, 2)));
        }

        var best = periods.OrderByDescending(x => Math.Abs(x.NetEdge)).First();
        var summary = $"Biggest period edge: {best.Label} ({(best.NetEdge >= 0 ? favoriteTeam : opponentTeam)} {Math.Abs(best.NetEdge):+0.00} GD/G)";
        return new NhlMatchupPeriodWaveDto(favoriteTeam, opponentTeam, periods, summary);
    }

    private static async Task<IReadOnlyList<NhlInjuryRippleDto>> BuildInjuryRipplesAsync(
        ChalkboardDbContext dbContext,
        string season,
        string teamAbbr,
        CancellationToken ct)
    {
        var injuries = await dbContext.NhlPlayerInjuries.AsNoTracking()
            .Where(i => i.TeamAbbreviation == teamAbbr)
            .Take(5)
            .ToListAsync(ct);

        if (injuries.Count == 0) return [];

        var skaters = await dbContext.NhlSkaterSeasonStats.AsNoTracking()
            .Where(s => s.TeamAbbreviation == teamAbbr && (string.IsNullOrEmpty(season) || s.Season == season))
            .ToListAsync(ct);
        var teamLogs = await dbContext.NhlTeamGameLogs.AsNoTracking()
            .Where(l => l.TeamAbbreviation == teamAbbr && (string.IsNullOrEmpty(season) || l.Season == season))
            .ToListAsync(ct);
        var skLogs = await dbContext.NhlSkaterGameLogs.AsNoTracking()
            .Where(l => l.TeamAbbreviation == teamAbbr && (string.IsNullOrEmpty(season) || l.Season == season))
            .ToListAsync(ct);

        var list = new List<NhlInjuryRippleDto>(injuries.Count);
        foreach (var inj in injuries)
        {
            var isGoalie = string.Equals(inj.Position, "G", StringComparison.OrdinalIgnoreCase);
            var sk = skaters.FirstOrDefault(s => string.Equals(s.PlayerName, inj.PlayerName, StringComparison.OrdinalIgnoreCase));
            double? ppg = sk is { GamesPlayed: > 0 } ? Math.Round((double)sk.Points / sk.GamesPlayed, 2) : null;

            int gamesWithout = 0;
            double gfWith = 0, gfWithout = 0;
            if (sk is not null && teamLogs.Count > 0)
            {
                var playedIds = skLogs.Where(l => l.PlayerId == sk.PlayerId).Select(l => l.GameId).ToHashSet(StringComparer.OrdinalIgnoreCase);
                var withGames = teamLogs.Where(t => playedIds.Contains(t.GameId)).ToList();
                var woGames = teamLogs.Where(t => !playedIds.Contains(t.GameId)).ToList();
                gamesWithout = woGames.Count;
                gfWith = withGames.Count > 0 ? Math.Round(withGames.Average(t => t.GoalsFor), 2) : 0;
                gfWithout = woGames.Count > 0 ? Math.Round(woGames.Average(t => t.GoalsFor), 2) : 0;
            }

            var impactSummary = gamesWithout > 0
                ? $"Team GF/G: {gfWith:0.00} with vs {gfWithout:0.00} w/o ({gamesWithout} GP)"
                : (ppg.HasValue ? $"{ppg.Value:0.00} P/GP" : inj.InjuryType ?? inj.Status);

            list.Add(new NhlInjuryRippleDto(inj.PlayerName, inj.Status, inj.InjuryType, isGoalie, ppg, gamesWithout, gfWithout, gfWith, impactSummary));
        }

        return list;
    }

    public async Task<Result<(string Season, IReadOnlyList<NhlSkaterSeasonDto> Skaters, IReadOnlyList<NhlGoalieSeasonDto> Goalies, IReadOnlyList<NhlSkaterGameLogDto> SkaterLogs, IReadOnlyList<NhlGoalieGameLogDto> GoalieLogs)>>
        GetFunStatsDataAsync(CancellationToken ct = default)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(ct);
        var season = await dbContext.NhlGames.AsNoTracking()
            .OrderByDescending(g => g.Season).Select(g => g.Season).FirstOrDefaultAsync(ct) ?? string.Empty;

        var playersRes = await GetSeasonPlayerStatsAsync(ct: ct);
        if (!playersRes.TryGetValue(out var players))
            return Result.Failure<(string, IReadOnlyList<NhlSkaterSeasonDto>, IReadOnlyList<NhlGoalieSeasonDto>, IReadOnlyList<NhlSkaterGameLogDto>, IReadOnlyList<NhlGoalieGameLogDto>)>(
                Error.Failure("Nhl.FunStats", "Failed to load NHL season stats."));

        var skLogs = await dbContext.NhlSkaterGameLogs.AsNoTracking()
            .Where(l => string.IsNullOrEmpty(season) || l.Season == season)
            .ToListAsync(ct);
        var glLogs = await dbContext.NhlGoalieGameLogs.AsNoTracking()
            .Where(g => string.IsNullOrEmpty(season) || g.Season == season)
            .ToListAsync(ct);

        return Result.Success((season, players.Skaters, players.Goalies,
            (IReadOnlyList<NhlSkaterGameLogDto>)skLogs.Select(MapSkaterLog).ToList(),
            (IReadOnlyList<NhlGoalieGameLogDto>)glLogs.Select(g => new NhlGoalieGameLogDto(
                g.GameId, g.GameDate, g.PlayerId, g.PlayerName, g.TeamAbbreviation, g.OpponentAbbreviation,
                g.IsHome, g.Decision, g.ShotsAgainst, g.Saves, g.GoalsAgainst,
                g.SavePct ?? (g.ShotsAgainst > 0 ? (double)g.Saves / g.ShotsAgainst : 0.0),
                g.Shutout, Math.Round(g.ToiSeconds / 60.0, 1))).ToList()));
    }

    public async Task<Result<IReadOnlyList<NhlShotProfileEntityOption>>> GetShotProfileEntitiesAsync(CancellationToken ct = default)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(ct);
        var teams = await dbContext.NhlTeams.AsNoTracking().OrderBy(t => t.FullName).ToListAsync(ct);
        var list = teams.Select(t => new NhlShotProfileEntityOption(
            $"team:{t.Abbreviation}", "Team", $"{t.FullName} ({t.Abbreviation})", t.Abbreviation, null)).ToList();

        var shooterIds = await dbContext.NhlShots.AsNoTracking()
            .Select(s => new { s.PlayerId, s.PlayerName, s.TeamAbbreviation })
            .Distinct().Take(80).ToListAsync(ct);

        foreach (var p in shooterIds.OrderBy(x => x.PlayerName))
        {
            list.Add(new NhlShotProfileEntityOption(
                $"player:{p.PlayerId}", "Skater", $"{p.PlayerName} ({p.TeamAbbreviation})", p.TeamAbbreviation, p.PlayerId));
        }

        return Result.Success<IReadOnlyList<NhlShotProfileEntityOption>>(list);
    }

    public async Task<Result<NhlShotProfileBreakdownDto>> GetShotProfileBreakdownAsync(
        NhlShotProfileEntityOption entity,
        CancellationToken ct = default)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(ct);
        var q = dbContext.NhlShots.AsNoTracking().AsQueryable();
        q = entity.PlayerId.HasValue
            ? q.Where(s => s.PlayerId == entity.PlayerId.Value)
            : q.Where(s => s.TeamAbbreviation == entity.TeamAbbreviation);

        var shots = await q.ToListAsync(ct);
        var total = Math.Max(1, shots.Count);
        var season = shots.FirstOrDefault()?.Season ?? string.Empty;

        var strengthSplits = shots
            .GroupBy(s => NhlSituationFormatter.FormatStrength(s.SituationCode))
            .Select(g =>
            {
                var sog = g.Count(x => x.EventType is "goal" or "shot-on-goal");
                var goals = g.Count(x => x.IsGoal);
                var xg = Math.Round(g.Sum(x => NhlGameDnaEngine.EstimateShotXg(x.XCoord, x.YCoord, x.ShotType, x.SituationCode, x.EventType)), 2);
                return new NhlStrengthSplitDto(g.Key, g.Key, g.Count(), sog, goals, xg,
                    Math.Round((double)g.Count() / total * 100.0, 1),
                    sog > 0 ? Math.Round((double)goals / sog * 100.0, 1) : 0.0,
                    sog > 0 ? Math.Round(xg / sog * 100.0, 1) : 0.0);
            })
            .OrderByDescending(x => x.Attempts).ToList();

        var shotTypeSplits = shots
            .GroupBy(s => string.IsNullOrWhiteSpace(s.ShotType) ? "wrist" : s.ShotType)
            .Select(g =>
            {
                var sog = g.Count(x => x.EventType is "goal" or "shot-on-goal");
                var goals = g.Count(x => x.IsGoal);
                var xg = Math.Round(g.Sum(x => NhlGameDnaEngine.EstimateShotXg(x.XCoord, x.YCoord, x.ShotType, x.SituationCode, x.EventType)), 2);
                return new NhlShotTypeSplitDto(g.Key, g.Count(), sog, goals, xg,
                    Math.Round((double)g.Count() / total * 100.0, 1),
                    sog > 0 ? Math.Round((double)goals / sog * 100.0, 1) : 0.0);
            })
            .OrderByDescending(x => x.Attempts).ToList();

        var zoneSplits = shots
            .GroupBy(s => NhlRinkGeometry.ClassifyDangerZone(s.XCoord, s.YCoord))
            .Select(g =>
            {
                var cnt = g.Count();
                var goals = g.Count(x => x.IsGoal);
                var xg = g.Sum(x => NhlGameDnaEngine.EstimateShotXg(x.XCoord, x.YCoord, x.ShotType, x.SituationCode, x.EventType));
                var act = Math.Round((double)goals / cnt * 100.0, 1);
                var exp = Math.Round(xg / cnt * 100.0, 1);
                return new NhlZoneSpatialDto(g.Key, cnt, goals, act, exp, Math.Round(act - exp, 1));
            })
            .OrderByDescending(x => x.Attempts).ToList();

        return Result.Success(new NhlShotProfileBreakdownDto(
            season, entity.DisplayName, shots.Count, shots.Count(s => s.IsGoal),
            Math.Round(strengthSplits.Sum(x => x.ExpectedGoals), 2),
            strengthSplits, shotTypeSplits, zoneSplits));
    }

    private static NhlSkaterGameLogDto MapSkaterLog(NhlSkaterGameLogEntity e) =>
        new(e.GameId, e.GameDate, e.PlayerId, e.PlayerName, e.TeamAbbreviation, e.OpponentAbbreviation,
            e.IsHome, e.Position, e.Goals, e.Assists, e.Points, e.PlusMinus, e.PenaltyMinutes,
            e.PowerPlayGoals, e.ShorthandedGoals, e.GameWinningGoals, e.Shots,
            Math.Round(e.ToiSeconds / 60.0, 1), e.Shifts, e.FaceoffWinPct);
}
