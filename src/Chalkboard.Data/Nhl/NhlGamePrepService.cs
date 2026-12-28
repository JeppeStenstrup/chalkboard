using Chalkboard.Core.Common;
using Chalkboard.Core.Dna;
using Chalkboard.Core.Nhl;
using Chalkboard.Data.Dna;
using Chalkboard.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Chalkboard.Data.Nhl;

public sealed record NhlTeamPulseWindowDto(
    string Label,
    int GamesPlayed,
    int Wins,
    int Losses,
    int OtLosses,
    double PointPct,
    double GoalsForPerGame,
    double GoalsAgainstPerGame,
    double GoalDiffPerGame,
    double ShotsForPerGame,
    double ShotsAgainstPerGame,
    double PowerPlayPct,
    double PenaltyKillPct,
    double FaceoffWinPct);

public sealed record NhlTeamRecentGameDto(
    string GameId,
    string GameDate,
    string TeamAbbreviation,
    string OpponentAbbreviation,
    bool IsHome,
    int GoalsFor,
    int GoalsAgainst,
    bool Won,
    bool OtLoss,
    bool HasGameDetail)
{
    public int Margin => GoalsFor - GoalsAgainst;
    public string ResultCode => Won ? "W" : OtLoss ? "OTL" : "L";
    public string SignedMargin => Margin >= 0 ? $"+{Margin}" : $"{Margin}";
    public string Tooltip => $"{(IsHome ? "vs" : "@")} {OpponentAbbreviation} • {ResultCode} {GoalsFor}-{GoalsAgainst} ({SignedMargin}) • {GameDate}";
}

public sealed record NhlLastGameSummaryDto(
    string GameId,
    string GameDate,
    string OpponentAbbreviation,
    bool IsHome,
    int GoalsFor,
    int GoalsAgainst,
    bool Won,
    bool OtLoss,
    int ShotsFor,
    int ShotsAgainst,
    IReadOnlyList<NhlSkaterGameLogDto> TopSkaters,
    NhlGoalieGameLogDto? StartingGoalie)
{
    public string ResultCode => Won ? "W" : OtLoss ? "OTL" : "L";
}

public sealed record NhlFavoriteTeamPulseDto(
    string Season,
    string TeamAbbreviation,
    string FullName,
    string Nickname,
    string Conference,
    int ConferenceRank,
    string CurrentStreak,
    int HomeWins,
    int HomeLosses,
    int HomeOtLosses,
    int AwayWins,
    int AwayLosses,
    int AwayOtLosses,
    NhlTeamPulseWindowDto SeasonWindow,
    NhlTeamPulseWindowDto Last10Window,
    NhlLastGameSummaryDto? LastGame,
    IReadOnlyList<NhlSkaterSeasonStatEntity> SeasonLeaders,
    IReadOnlyList<NhlGoalieSeasonStatEntity> Goalies,
    IReadOnlyList<NhlPlayerInjuryEntity> ActiveInjuries);

public sealed record NhlTeamMatchupSnapshotDto(
    string Abbreviation,
    string FullName,
    string Nickname,
    int Wins,
    int Losses,
    int OtLosses,
    int Points,
    int Last10Wins,
    int Last10Losses,
    int Last10OtLosses,
    string SplitLabel,
    string SplitRecord,
    double GoalsForPerGame,
    double GoalsAgainstPerGame,
    double PowerPlayPct,
    double PenaltyKillPct,
    int? RestDays,
    bool IsBackToBack,
    IReadOnlyList<NhlPlayerInjuryEntity> Injuries,
    IReadOnlyList<NhlTeamRecentGameDto> RecentGames);

public sealed record NhlUpcomingPrepGameDto(
    string GameId,
    string Season,
    string GameDate,
    string? GameTimeUtc,
    string StatusText,
    bool FavoriteIsHome,
    string? ArenaName,
    string? Broadcaster,
    NhlTeamMatchupSnapshotDto FavoriteTeam,
    NhlTeamMatchupSnapshotDto OpponentTeam,
    IReadOnlyList<NhlGameEntity> HeadToHeadGames,
    int FavoriteH2hWins,
    int OpponentH2hWins,
    UnifiedMatchupPredictionDto? Prediction,
    NhlMatchupBlueprintDto? Blueprint);

public sealed record NhlGamePrepOverviewDto(
    string Season,
    bool HasInjuryData,
    NhlFavoriteTeamPulseDto? FavoritePulse,
    NhlUpcomingPrepGameDto? NextGame,
    IReadOnlyList<NhlUpcomingPrepGameDto> UpcomingGames);

public sealed class NhlGamePrepService(
    IDbContextFactory<ChalkboardDbContext> dbFactory,
    NhlStatsService nhlStatsService,
    TeamDnaService teamDnaService)
{
    public async Task<Result<NhlGamePrepOverviewDto>> GetOverviewAsync(string focusTeamAbbr, CancellationToken ct = default)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(ct);

        var abbr = focusTeamAbbr.Trim().ToUpperInvariant();
        var teams = await dbContext.NhlTeams.AsNoTracking().ToListAsync(ct);
        var teamMap = teams.ToDictionary(t => t.Abbreviation, StringComparer.OrdinalIgnoreCase);

        if (!teamMap.TryGetValue(abbr, out var focus))
        {
            return Result.Failure<NhlGamePrepOverviewDto>(
                Error.NotFound("Nhl.TeamNotFound", $"NHL team '{abbr}' not found. Run NHL scraper & ingest first."));
        }

        var season = await dbContext.NhlGames.AsNoTracking()
            .OrderByDescending(g => g.Season).Select(g => g.Season).FirstOrDefaultAsync(ct) ?? string.Empty;

        var allGames = await dbContext.NhlGames.AsNoTracking()
            .Where(g => string.IsNullOrEmpty(season) || g.Season == season)
            .ToListAsync(ct);

        var pbpGameIds = new HashSet<string>(
            await dbContext.NhlPlayByPlayEvents.AsNoTracking().Select(e => e.GameId).Distinct().ToListAsync(ct),
            StringComparer.OrdinalIgnoreCase);

        var allInjuries = await dbContext.NhlPlayerInjuries.AsNoTracking().ToListAsync(ct);
        var injByTeam = allInjuries.GroupBy(i => i.TeamAbbreviation.ToUpperInvariant())
            .ToDictionary(g => g.Key, g => (IReadOnlyList<NhlPlayerInjuryEntity>)g.ToList(), StringComparer.OrdinalIgnoreCase);

        var teamLogs = await dbContext.NhlTeamGameLogs.AsNoTracking()
            .Where(l => string.IsNullOrEmpty(season) || l.Season == season)
            .OrderByDescending(l => l.GameDate)
            .ToListAsync(ct);

        var focusSkaters = await dbContext.NhlSkaterSeasonStats.AsNoTracking()
            .Where(s => s.TeamAbbreviation == abbr && (string.IsNullOrEmpty(season) || s.Season == season))
            .OrderByDescending(s => s.Points).ThenByDescending(s => s.Goals)
            .Take(6).ToListAsync(ct);

        var focusGoalies = await dbContext.NhlGoalieSeasonStats.AsNoTracking()
            .Where(g => g.TeamAbbreviation == abbr && (string.IsNullOrEmpty(season) || g.Season == season))
            .OrderByDescending(g => g.GamesPlayed)
            .ToListAsync(ct);

        var focusHistory = BuildRecentGames(abbr, allGames, teamLogs, pbpGameIds);
        var seasonWindow = BuildWindow("Whole Season", focus, focusHistory, teamLogs.Where(l => l.TeamAbbreviation == abbr).ToList(), isL10: false);
        var l10Window = BuildWindow("Last 10", focus, focusHistory.Take(10).ToList(), teamLogs.Where(l => l.TeamAbbreviation == abbr).Take(10).ToList(), isL10: true);

        NhlLastGameSummaryDto? lastGame = null;
        if (focusHistory.FirstOrDefault() is { } lg)
        {
            var lgTeamLog = teamLogs.FirstOrDefault(l => l.GameId == lg.GameId && l.TeamAbbreviation == abbr);
            var lgSkaters = await dbContext.NhlSkaterGameLogs.AsNoTracking()
                .Where(s => s.GameId == lg.GameId && s.TeamAbbreviation == abbr)
                .OrderByDescending(s => s.Points).ThenByDescending(s => s.Goals).Take(5).ToListAsync(ct);
            var lgGoalie = await dbContext.NhlGoalieGameLogs.AsNoTracking()
                .Where(g => g.GameId == lg.GameId && g.TeamAbbreviation == abbr)
                .OrderByDescending(g => g.ToiSeconds).FirstOrDefaultAsync(ct);

            lastGame = new NhlLastGameSummaryDto(
                lg.GameId, lg.GameDate, lg.OpponentAbbreviation, lg.IsHome,
                lg.GoalsFor, lg.GoalsAgainst, lg.Won, lg.OtLoss,
                lgTeamLog?.ShotsFor ?? 0, lgTeamLog?.ShotsAgainst ?? 0,
                lgSkaters.Select(s => new NhlSkaterGameLogDto(
                    s.GameId, s.GameDate, s.PlayerId, s.PlayerName, s.TeamAbbreviation, s.OpponentAbbreviation,
                    s.IsHome, s.Position, s.Goals, s.Assists, s.Points, s.PlusMinus, s.PenaltyMinutes,
                    s.PowerPlayGoals, s.ShorthandedGoals, s.GameWinningGoals, s.Shots,
                    Math.Round(s.ToiSeconds / 60.0, 1), s.Shifts, s.FaceoffWinPct)).ToList(),
                lgGoalie is null ? null : new NhlGoalieGameLogDto(
                    lgGoalie.GameId, lgGoalie.GameDate, lgGoalie.PlayerId, lgGoalie.PlayerName,
                    lgGoalie.TeamAbbreviation, lgGoalie.OpponentAbbreviation, lgGoalie.IsHome,
                    lgGoalie.Decision, lgGoalie.ShotsAgainst, lgGoalie.Saves, lgGoalie.GoalsAgainst,
                    lgGoalie.SavePct ?? (lgGoalie.ShotsAgainst > 0 ? (double)lgGoalie.Saves / lgGoalie.ShotsAgainst : 0.0),
                    lgGoalie.Shutout, Math.Round(lgGoalie.ToiSeconds / 60.0, 1)));
        }

        var pulse = new NhlFavoriteTeamPulseDto(
            season, abbr, focus.FullName, focus.Nickname, focus.Conference, focus.ConferenceRank,
            $"{focus.StreakCode}{focus.StreakCount}",
            focus.HomeWins, focus.HomeLosses, focus.HomeOtLosses,
            focus.AwayWins, focus.AwayLosses, focus.AwayOtLosses,
            seasonWindow, l10Window, lastGame, focusSkaters, focusGoalies,
            injByTeam.GetValueOrDefault(abbr) ?? []);

        var upcoming = allGames
            .Where(g => g.GameStatus != 3 && (g.HomeTeamAbbreviation == abbr || g.AwayTeamAbbreviation == abbr))
            .OrderBy(g => g.GameDate).ThenBy(g => g.GameTimeUtc)
            .Take(10)
            .ToList();

        var prepGames = new List<NhlUpcomingPrepGameDto>(upcoming.Count);
        foreach (var g in upcoming)
        {
            var favIsHome = string.Equals(g.HomeTeamAbbreviation, abbr, StringComparison.OrdinalIgnoreCase);
            var oppAbbr = favIsHome ? g.AwayTeamAbbreviation : g.HomeTeamAbbreviation;
            teamMap.TryGetValue(oppAbbr, out var opp);

            var oppHistory = opp is not null ? BuildRecentGames(oppAbbr, allGames, teamLogs, pbpGameIds) : [];
            var favSnap = BuildSnapshot(focus, favIsHome, focusHistory, injByTeam.GetValueOrDefault(abbr) ?? [], g.GameDate);
            var oppSnap = opp is not null
                ? BuildSnapshot(opp, !favIsHome, oppHistory, injByTeam.GetValueOrDefault(oppAbbr) ?? [], g.GameDate)
                : new NhlTeamMatchupSnapshotDto(oppAbbr, oppAbbr, oppAbbr, 0, 0, 0, 0, 0, 0, 0, favIsHome ? "Road" : "Home", "0-0-0", 3.0, 3.0, 20.0, 80.0, null, false, [], []);

            var h2h = allGames
                .Where(x => x.GameStatus == 3 && ((x.HomeTeamAbbreviation == abbr && x.AwayTeamAbbreviation == oppAbbr) || (x.HomeTeamAbbreviation == oppAbbr && x.AwayTeamAbbreviation == abbr)))
                .OrderByDescending(x => x.GameDate)
                .ToList();
            var favH2h = h2h.Count(x => x.HomeTeamAbbreviation == abbr ? (x.HomeScore ?? 0) > (x.AwayScore ?? 0) : (x.AwayScore ?? 0) > (x.HomeScore ?? 0));

            UnifiedMatchupPredictionDto? pred = null;
            var unifiedRes = await teamDnaService.GetUnifiedGameAsync(SportKind.Nhl, g.GameId, ct);
            if (unifiedRes.TryGetValue(out var unified))
                pred = unified.Clash.Prediction;

            NhlMatchupBlueprintDto? bp = null;
            if (prepGames.Count == 0)
            {
                var bpRes = await nhlStatsService.GetMatchupBlueprintAsync(season, abbr, oppAbbr, favIsHome, ct);
                if (bpRes.TryGetValue(out var b)) bp = b;
            }

            prepGames.Add(new NhlUpcomingPrepGameDto(
                g.GameId, g.Season, g.GameDate, g.GameTimeUtc, g.StatusText, favIsHome,
                g.ArenaName, g.Broadcaster, favSnap, oppSnap, h2h, favH2h, h2h.Count - favH2h, pred, bp));
        }

        return Result.Success(new NhlGamePrepOverviewDto(
            season, allInjuries.Count > 0, pulse, prepGames.FirstOrDefault(), prepGames.Skip(1).ToList()));
    }

    private static List<NhlTeamRecentGameDto> BuildRecentGames(
        string abbr,
        List<NhlGameEntity> allGames,
        List<NhlTeamGameLogEntity> logs,
        HashSet<string> pbpIds)
    {
        return allGames
            .Where(g => g.GameStatus == 3 && (g.HomeTeamAbbreviation == abbr || g.AwayTeamAbbreviation == abbr))
            .OrderByDescending(g => g.GameDate).ThenByDescending(g => g.GameId)
            .Select(g =>
            {
                var isHome = g.HomeTeamAbbreviation == abbr;
                var gf = isHome ? (g.HomeScore ?? 0) : (g.AwayScore ?? 0);
                var ga = isHome ? (g.AwayScore ?? 0) : (g.HomeScore ?? 0);
                var opp = isHome ? g.AwayTeamAbbreviation : g.HomeTeamAbbreviation;
                var won = gf > ga;
                var otLoss = !won && g.LastPeriodType is "OT" or "SO";
                return new NhlTeamRecentGameDto(g.GameId, g.GameDate, abbr, opp, isHome, gf, ga, won, otLoss, pbpIds.Contains(g.GameId));
            })
            .ToList();
    }

    private static NhlTeamPulseWindowDto BuildWindow(
        string label,
        NhlTeamEntity team,
        List<NhlTeamRecentGameDto> games,
        List<NhlTeamGameLogEntity> logs,
        bool isL10)
    {
        if (!isL10)
        {
            var gp = Math.Max(1, team.GamesPlayed);
            return new NhlTeamPulseWindowDto(
                label, team.GamesPlayed, team.Wins, team.Losses, team.OtLosses,
                (team.PointPct ?? 0.5) * 100.0,
                (double)team.GoalsFor / gp, (double)team.GoalsAgainst / gp, (double)team.GoalDiff / gp,
                team.ShotsForPerGame ?? 29.5, team.ShotsAgainstPerGame ?? 29.5,
                team.PowerPlayPct ?? 20.0, team.PenaltyKillPct ?? 80.0, team.FaceoffWinPct ?? 50.0);
        }

        var n = Math.Max(1, games.Count);
        var w = games.Count(g => g.Won);
        var otl = games.Count(g => g.OtLoss);
        var l = games.Count - w - otl;
        var gf = games.Sum(g => g.GoalsFor) / (double)n;
        var ga = games.Sum(g => g.GoalsAgainst) / (double)n;
        var sf = logs.Count > 0 ? logs.Average(x => x.ShotsFor) : (team.ShotsForPerGame ?? 29.5);
        var sa = logs.Count > 0 ? logs.Average(x => x.ShotsAgainst) : (team.ShotsAgainstPerGame ?? 29.5);
        var ppOpp = logs.Sum(x => x.PpOpportunities);
        var ppPct = ppOpp > 0 ? (double)logs.Sum(x => x.PpGoals) / ppOpp * 100.0 : (team.PowerPlayPct ?? 20.0);
        var pkTimes = logs.Sum(x => x.PkTimesShorthanded);
        var pkPct = pkTimes > 0 ? (1.0 - (double)logs.Sum(x => x.PkGoalsAgainst) / pkTimes) * 100.0 : (team.PenaltyKillPct ?? 80.0);
        var foPct = logs.Any(x => x.FaceoffWinPct.HasValue) ? logs.Where(x => x.FaceoffWinPct.HasValue).Average(x => x.FaceoffWinPct!.Value) : (team.FaceoffWinPct ?? 50.0);

        return new NhlTeamPulseWindowDto(
            label, games.Count, w, l, otl, (w * 2.0 + otl) / (n * 2.0) * 100.0,
            gf, ga, gf - ga, sf, sa, ppPct, pkPct, foPct);
    }

    private static NhlTeamMatchupSnapshotDto BuildSnapshot(
        NhlTeamEntity team,
        bool isHome,
        List<NhlTeamRecentGameDto> history,
        IReadOnlyList<NhlPlayerInjuryEntity> injuries,
        string gameDate)
    {
        var gp = Math.Max(1, team.GamesPlayed);
        int? restDays = null;
        var isB2b = false;
        if (history.FirstOrDefault() is { } prev && DateOnly.TryParse(prev.GameDate, out var prevDt) && DateOnly.TryParse(gameDate, out var curDt))
        {
            restDays = curDt.DayNumber - prevDt.DayNumber;
            isB2b = restDays == 1;
        }

        return new NhlTeamMatchupSnapshotDto(
            team.Abbreviation, team.FullName, team.Nickname,
            team.Wins, team.Losses, team.OtLosses, team.Points,
            team.L10Wins, team.L10Losses, team.L10OtLosses,
            isHome ? "Home" : "Road",
            isHome ? $"{team.HomeWins}-{team.HomeLosses}-{team.HomeOtLosses}" : $"{team.AwayWins}-{team.AwayLosses}-{team.AwayOtLosses}",
            (double)team.GoalsFor / gp, (double)team.GoalsAgainst / gp,
            team.PowerPlayPct ?? 20.0, team.PenaltyKillPct ?? 80.0,
            restDays, isB2b, injuries, history.Take(10).Reverse().ToList());
    }
}
