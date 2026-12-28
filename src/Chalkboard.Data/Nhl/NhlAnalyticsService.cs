using System.Text.Json;
using Chalkboard.Core.Common;
using Chalkboard.Core.Court;
using Chalkboard.Core.Nhl;
using Chalkboard.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Chalkboard.Data.Nhl;

public sealed record NhlDailyHubDto(
    string FocusTeamAbbreviation,
    NhlTeamEntity? FocusTeam,
    NhlGameEntity? NextGame,
    NhlTeamEntity? NextOpponent,
    NhlGameEntity? LastGame,
    IReadOnlyList<NhlGameEntity> RecentLeagueGames,
    IReadOnlyList<NhlGameEntity> UpcomingLeagueGames,
    IReadOnlyList<NhlGoalReplaySummaryDto> FeaturedReplays,
    IReadOnlyList<NhlSkaterSeasonStatEntity> TopSkaters,
    IReadOnlyList<NhlGoalieSeasonStatEntity> TopGoalies);

public sealed record NhlGoalReplaySummaryDto(
    string GameId,
    int EventId,
    int Period,
    string TimeInPeriod,
    string TeamAbbreviation,
    string ScorerName,
    string Description,
    string Matchup,
    int FrameCount);

public sealed record NhlShotChartResultDto(
    IReadOnlyList<NhlShotEntity> Shots,
    int TotalShots,
    int Goals,
    int ShotsOnGoal,
    int MissedShots,
    int BlockedShots,
    double ShootingPct,
    IReadOnlyList<NhlZoneBreakdownDto> ZoneBreakdown);

public sealed record NhlZoneBreakdownDto(
    string Zone,
    int Attempts,
    int Goals,
    double ConversionPct);

public sealed record NhlGameDetailDto(
    NhlGameEntity Game,
    NhlTeamEntity? HomeTeam,
    NhlTeamEntity? AwayTeam,
    IReadOnlyList<NhlPlayByPlayEventEntity> Events,
    IReadOnlyList<NhlShotEntity> Shots,
    IReadOnlyList<NhlShiftEntity> Shifts,
    IReadOnlyList<NhlGoalReplayDto> Replays,
    IReadOnlySet<int> GoaliePlayerIds);

public sealed record NhlGamePrepDto(
    NhlTeamEntity FocusTeam,
    IReadOnlyList<NhlUpcomingMatchupDto> UpcomingMatchups,
    IReadOnlyList<NhlSkaterSeasonStatEntity> FocusSkaters,
    IReadOnlyList<NhlGoalieSeasonStatEntity> FocusGoalies);

public sealed record NhlUpcomingMatchupDto(
    NhlGameEntity Game,
    bool FocusIsHome,
    NhlTeamEntity? Opponent,
    double FocusWinProbabilityPct,
    string EdgeSummary);

public sealed class NhlAnalyticsService(IDbContextFactory<ChalkboardDbContext> dbFactory)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public async Task<Result<IReadOnlyList<NhlTeamEntity>>> GetTeamsAsync(CancellationToken ct = default)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(ct);

        var teams = await dbContext.NhlTeams
            .AsNoTracking()
            .OrderByDescending(t => t.Points)
            .ThenByDescending(t => t.Wins)
            .ThenBy(t => t.FullName)
            .ToListAsync(ct);

        return Result.Success<IReadOnlyList<NhlTeamEntity>>(teams);
    }

    public async Task<Result<NhlDailyHubDto>> GetDailyHubAsync(
        string focusTeamAbbr,
        CancellationToken ct = default)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(ct);

        var abbr = focusTeamAbbr.Trim().ToUpperInvariant();
        var teams = await dbContext.NhlTeams.AsNoTracking().ToListAsync(ct);
        var teamMap = teams.ToDictionary(t => t.Abbreviation, StringComparer.OrdinalIgnoreCase);
        teamMap.TryGetValue(abbr, out var focusTeam);

        var recentFocusGames = await dbContext.NhlGames
            .AsNoTracking()
            .Where(g => g.GameStatus == 3 && (g.HomeTeamAbbreviation == abbr || g.AwayTeamAbbreviation == abbr))
            .OrderByDescending(g => g.GameDate)
            .ThenByDescending(g => g.GameId)
            .Take(1)
            .ToListAsync(ct);

        var upcomingFocusGames = await dbContext.NhlGames
            .AsNoTracking()
            .Where(g => g.GameStatus != 3 && (g.HomeTeamAbbreviation == abbr || g.AwayTeamAbbreviation == abbr))
            .OrderBy(g => g.GameDate)
            .ThenBy(g => g.GameTimeUtc)
            .Take(1)
            .ToListAsync(ct);

        var nextGame = upcomingFocusGames.FirstOrDefault();
        NhlTeamEntity? nextOpponent = null;
        if (nextGame is not null)
        {
            var oppAbbr = string.Equals(nextGame.HomeTeamAbbreviation, abbr, StringComparison.OrdinalIgnoreCase)
                ? nextGame.AwayTeamAbbreviation
                : nextGame.HomeTeamAbbreviation;
            teamMap.TryGetValue(oppAbbr, out nextOpponent);
        }

        var recentLeague = await dbContext.NhlGames
            .AsNoTracking()
            .Where(g => g.GameStatus == 3)
            .OrderByDescending(g => g.GameDate)
            .ThenByDescending(g => g.GameId)
            .Take(12)
            .ToListAsync(ct);

        var upcomingLeague = await dbContext.NhlGames
            .AsNoTracking()
            .Where(g => g.GameStatus != 3)
            .OrderBy(g => g.GameDate)
            .ThenBy(g => g.GameTimeUtc)
            .Take(12)
            .ToListAsync(ct);

        var replays = await dbContext.NhlGoalReplays
            .AsNoTracking()
            .OrderByDescending(r => r.GameId)
            .ThenBy(r => r.EventId)
            .Take(8)
            .Select(r => new NhlGoalReplaySummaryDto(
                r.GameId,
                r.EventId,
                r.Period,
                r.TimeInPeriod,
                r.TeamAbbreviation,
                r.ScorerName,
                r.Description,
                $"{r.AwayTeamAbbreviation} @ {r.HomeTeamAbbreviation}",
                r.FrameCount))
            .ToListAsync(ct);

        var topSkaters = await dbContext.NhlSkaterSeasonStats
            .AsNoTracking()
            .Where(s => s.TeamAbbreviation == abbr)
            .OrderByDescending(s => s.Points)
            .ThenByDescending(s => s.Goals)
            .Take(6)
            .ToListAsync(ct);

        var topGoalies = await dbContext.NhlGoalieSeasonStats
            .AsNoTracking()
            .Where(g => g.TeamAbbreviation == abbr)
            .OrderByDescending(g => g.GamesPlayed)
            .Take(2)
            .ToListAsync(ct);

        return Result.Success(new NhlDailyHubDto(
            FocusTeamAbbreviation: abbr,
            FocusTeam: focusTeam,
            NextGame: nextGame,
            NextOpponent: nextOpponent,
            LastGame: recentFocusGames.FirstOrDefault(),
            RecentLeagueGames: recentLeague,
            UpcomingLeagueGames: upcomingLeague,
            FeaturedReplays: replays,
            TopSkaters: topSkaters,
            TopGoalies: topGoalies));
    }

    public async Task<Result<NhlGamePrepDto>> GetGamePrepAsync(string focusTeamAbbr, CancellationToken ct = default)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(ct);

        var abbr = focusTeamAbbr.Trim().ToUpperInvariant();
        var teams = await dbContext.NhlTeams.AsNoTracking().ToListAsync(ct);
        var teamMap = teams.ToDictionary(t => t.Abbreviation, StringComparer.OrdinalIgnoreCase);

        if (!teamMap.TryGetValue(abbr, out var focus))
        {
            return Result.Failure<NhlGamePrepDto>(
                Error.NotFound("Nhl.TeamNotFound", $"NHL team '{abbr}' not found. Run NHL scraper & ingest first."));
        }

        var upcoming = await dbContext.NhlGames
            .AsNoTracking()
            .Where(g => g.GameStatus != 3 && (g.HomeTeamAbbreviation == abbr || g.AwayTeamAbbreviation == abbr))
            .OrderBy(g => g.GameDate)
            .ThenBy(g => g.GameTimeUtc)
            .Take(8)
            .ToListAsync(ct);

        var matchups = new List<NhlUpcomingMatchupDto>(upcoming.Count);
        foreach (var g in upcoming)
        {
            var isHome = string.Equals(g.HomeTeamAbbreviation, abbr, StringComparison.OrdinalIgnoreCase);
            var oppAbbr = isHome ? g.AwayTeamAbbreviation : g.HomeTeamAbbreviation;
            teamMap.TryGetValue(oppAbbr, out var opp);

            var focusPct = focus.PointPct ?? 0.5;
            var oppPct = opp?.PointPct ?? 0.5;
            var homeBonus = isHome ? 0.04 : -0.04;
            var diffEdge = ((focus.GoalDiff - (opp?.GoalDiff ?? 0)) / 100.0) * 0.15;
            var prob = Math.Clamp(0.5 + (focusPct - oppPct) * 0.75 + homeBonus + diffEdge, 0.18, 0.82) * 100.0;

            var edgeSummary = opp is null
                ? "Schedule matchup"
                : $"Goal diff: {focus.Abbreviation} {(focus.GoalDiff >= 0 ? "+" : "")}{focus.GoalDiff} vs {opp.Abbreviation} {(opp.GoalDiff >= 0 ? "+" : "")}{opp.GoalDiff} • L10: {focus.L10Wins}-{focus.L10Losses}-{focus.L10OtLosses} vs {opp.L10Wins}-{opp.L10Losses}-{opp.L10OtLosses}";

            matchups.Add(new NhlUpcomingMatchupDto(g, isHome, opp, prob, edgeSummary));
        }

        var skaters = await dbContext.NhlSkaterSeasonStats
            .AsNoTracking()
            .Where(s => s.TeamAbbreviation == abbr)
            .OrderByDescending(s => s.Points)
            .ThenByDescending(s => s.Goals)
            .Take(10)
            .ToListAsync(ct);

        var goalies = await dbContext.NhlGoalieSeasonStats
            .AsNoTracking()
            .Where(g => g.TeamAbbreviation == abbr)
            .OrderByDescending(g => g.GamesPlayed)
            .ToListAsync(ct);

        return Result.Success(new NhlGamePrepDto(focus, matchups, skaters, goalies));
    }

    public async Task<Result<(IReadOnlyList<NhlGameEntity> Concluded, IReadOnlyList<NhlGameEntity> Upcoming, IReadOnlySet<string> PbpGameIds)>>
        GetGamesListAsync(CancellationToken ct = default)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(ct);

        var concluded = await dbContext.NhlGames
            .AsNoTracking()
            .Where(g => g.GameStatus == 3)
            .OrderByDescending(g => g.GameDate)
            .ThenByDescending(g => g.GameId)
            .Take(120)
            .ToListAsync(ct);

        var upcoming = await dbContext.NhlGames
            .AsNoTracking()
            .Where(g => g.GameStatus != 3)
            .OrderBy(g => g.GameDate)
            .ThenBy(g => g.GameTimeUtc)
            .Take(80)
            .ToListAsync(ct);

        var pbpIds = await dbContext.NhlPlayByPlayEvents
            .AsNoTracking()
            .Select(e => e.GameId)
            .Distinct()
            .ToListAsync(ct);

        return Result.Success<(IReadOnlyList<NhlGameEntity>, IReadOnlyList<NhlGameEntity>, IReadOnlySet<string>)>(
            (concluded, upcoming, new HashSet<string>(pbpIds, StringComparer.OrdinalIgnoreCase)));
    }

    public async Task<Result<(IReadOnlyList<NhlGameEntity> Concluded, IReadOnlyList<NhlGameEntity> Upcoming, IReadOnlyDictionary<string, int> PbpEventCounts)>>
        GetGamesListWithCountsAsync(CancellationToken ct = default)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(ct);

        var concluded = await dbContext.NhlGames
            .AsNoTracking()
            .Where(g => g.GameStatus == 3)
            .OrderByDescending(g => g.GameDate)
            .ThenByDescending(g => g.GameId)
            .Take(200)
            .ToListAsync(ct);

        var upcoming = await dbContext.NhlGames
            .AsNoTracking()
            .Where(g => g.GameStatus != 3)
            .OrderBy(g => g.GameDate)
            .ThenBy(g => g.GameTimeUtc)
            .Take(100)
            .ToListAsync(ct);

        var counts = await dbContext.NhlPlayByPlayEvents
            .AsNoTracking()
            .GroupBy(e => e.GameId)
            .Select(g => new { GameId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.GameId, x => x.Count, StringComparer.OrdinalIgnoreCase, ct);

        return Result.Success<(IReadOnlyList<NhlGameEntity>, IReadOnlyList<NhlGameEntity>, IReadOnlyDictionary<string, int>)>(
            (concluded, upcoming, counts));
    }

    public async Task<Result<NhlGameDetailDto>> GetGameDetailAsync(string gameId, CancellationToken ct = default)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(ct);

        var game = await dbContext.NhlGames.AsNoTracking().FirstOrDefaultAsync(g => g.GameId == gameId, ct);
        if (game is null)
            return Result.Failure<NhlGameDetailDto>(Error.NotFound("Nhl.GameNotFound", $"NHL game '{gameId}' not found."));

        var homeTeam = await dbContext.NhlTeams.AsNoTracking()
            .FirstOrDefaultAsync(t => t.Abbreviation == game.HomeTeamAbbreviation, ct);
        var awayTeam = await dbContext.NhlTeams.AsNoTracking()
            .FirstOrDefaultAsync(t => t.Abbreviation == game.AwayTeamAbbreviation, ct);

        var events = await dbContext.NhlPlayByPlayEvents.AsNoTracking()
            .Where(e => e.GameId == gameId)
            .OrderBy(e => e.Period)
            .ThenBy(e => e.EventId)
            .ToListAsync(ct);

        var shots = await dbContext.NhlShots.AsNoTracking()
            .Where(s => s.GameId == gameId)
            .OrderBy(s => s.Period)
            .ThenBy(s => s.EventId)
            .ToListAsync(ct);

        var shifts = await dbContext.NhlShifts.AsNoTracking()
            .Where(s => s.GameId == gameId)
            .OrderBy(s => s.TeamAbbreviation)
            .ThenBy(s => s.PlayerName)
            .ThenBy(s => s.Period)
            .ThenBy(s => s.StartSeconds)
            .ToListAsync(ct);

        var replayEntities = await dbContext.NhlGoalReplays.AsNoTracking()
            .Where(r => r.GameId == gameId)
            .OrderBy(r => r.Period)
            .ThenBy(r => r.EventId)
            .ToListAsync(ct);

        var replays = replayEntities.Select(DeserializeReplay).ToList();

        var shiftPlayerIds = shifts.Select(s => s.PlayerId).Distinct().ToList();
        var goalieIdsFromRoster = await dbContext.NhlPlayers.AsNoTracking()
            .Where(p => shiftPlayerIds.Contains(p.PlayerId) && p.Position == "G")
            .Select(p => p.PlayerId)
            .ToListAsync(ct);
        var goalieIdsFromStats = await dbContext.NhlGoalieSeasonStats.AsNoTracking()
            .Where(g => shiftPlayerIds.Contains(g.PlayerId))
            .Select(g => g.PlayerId)
            .ToListAsync(ct);
        var goalieIds = new HashSet<int>(goalieIdsFromRoster.Concat(goalieIdsFromStats));

        return Result.Success(new NhlGameDetailDto(game, homeTeam, awayTeam, events, shots, shifts, replays, goalieIds));
    }

    public async Task<Result<(IReadOnlyList<NhlSkaterSeasonStatEntity> Skaters, IReadOnlyList<NhlGoalieSeasonStatEntity> Goalies)>>
        GetPlayerStatsAsync(string? teamAbbr = null, string? search = null, CancellationToken ct = default)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(ct);

        var skatersQ = dbContext.NhlSkaterSeasonStats.AsNoTracking().AsQueryable();
        var goaliesQ = dbContext.NhlGoalieSeasonStats.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(teamAbbr))
        {
            var abbr = teamAbbr.Trim().ToUpperInvariant();
            skatersQ = skatersQ.Where(s => s.TeamAbbreviation == abbr);
            goaliesQ = goaliesQ.Where(g => g.TeamAbbreviation == abbr);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            skatersQ = skatersQ.Where(s => s.PlayerName.ToLower().Contains(term) || s.TeamAbbreviation.ToLower().Contains(term));
            goaliesQ = goaliesQ.Where(g => g.PlayerName.ToLower().Contains(term) || g.TeamAbbreviation.ToLower().Contains(term));
        }

        var skaters = await skatersQ
            .OrderByDescending(s => s.Points)
            .ThenByDescending(s => s.Goals)
            .Take(250)
            .ToListAsync(ct);

        var goalies = await goaliesQ
            .OrderByDescending(g => g.Wins)
            .ThenByDescending(g => g.SavePct)
            .Take(100)
            .ToListAsync(ct);

        return Result.Success<(IReadOnlyList<NhlSkaterSeasonStatEntity>, IReadOnlyList<NhlGoalieSeasonStatEntity>)>((skaters, goalies));
    }

    public async Task<Result<NhlShotChartResultDto>> GetShotsAsync(
        string? teamAbbr = null,
        int? playerId = null,
        string? shotType = null,
        bool? goalsOnly = null,
        string? strength = null,
        string? dangerZone = null,
        CancellationToken ct = default)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(ct);

        var q = dbContext.NhlShots.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(teamAbbr))
        {
            var abbr = teamAbbr.Trim().ToUpperInvariant();
            q = q.Where(s => s.TeamAbbreviation == abbr);
        }

        if (playerId is > 0)
            q = q.Where(s => s.PlayerId == playerId.Value);

        if (!string.IsNullOrWhiteSpace(shotType))
            q = q.Where(s => s.ShotType == shotType);

        if (goalsOnly == true)
            q = q.Where(s => s.IsGoal);

        var rawShots = await q.OrderByDescending(s => s.GameDate).ThenByDescending(s => s.EventId).Take(1600).ToListAsync(ct);

        IEnumerable<NhlShotEntity> filtered = rawShots;
        if (!string.IsNullOrWhiteSpace(strength))
            filtered = filtered.Where(s => string.Equals(NhlSituationFormatter.FormatStrength(s.SituationCode), strength, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(dangerZone))
            filtered = filtered.Where(s => string.Equals(NhlRinkGeometry.ClassifyDangerZone(s.XCoord, s.YCoord), dangerZone, StringComparison.OrdinalIgnoreCase));

        var shots = filtered.Take(1200).ToList();

        var goals = shots.Count(s => s.IsGoal);
        var sog = shots.Count(s => s.EventType is "goal" or "shot-on-goal");
        var missed = shots.Count(s => s.EventType == "missed-shot");
        var blocked = shots.Count(s => s.EventType == "blocked-shot");
        var shPct = sog > 0 ? (double)goals / sog * 100.0 : 0.0;

        var zones = shots
            .GroupBy(s => NhlRinkGeometry.ClassifyDangerZone(s.XCoord, s.YCoord))
            .Select(g => new NhlZoneBreakdownDto(
                g.Key,
                g.Count(),
                g.Count(x => x.IsGoal),
                g.Any() ? (double)g.Count(x => x.IsGoal) / g.Count() * 100.0 : 0.0))
            .OrderByDescending(z => z.Attempts)
            .ToList();

        return Result.Success(new NhlShotChartResultDto(
            shots, shots.Count, goals, sog, missed, blocked, shPct, zones));
    }

    public async Task<Result<IReadOnlyList<NhlGameEntity>>> GetGamesWithPbpAsync(CancellationToken ct = default)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(ct);

        var pbpIds = await dbContext.NhlPlayByPlayEvents
            .AsNoTracking()
            .Select(e => e.GameId)
            .Distinct()
            .ToListAsync(ct);

        var games = await dbContext.NhlGames
            .AsNoTracking()
            .Where(g => pbpIds.Contains(g.GameId))
            .OrderByDescending(g => g.GameDate)
            .ThenByDescending(g => g.GameId)
            .ToListAsync(ct);

        return Result.Success<IReadOnlyList<NhlGameEntity>>(games);
    }

    private static NhlGoalReplayDto DeserializeReplay(NhlGoalReplayEntity entity)
    {
        List<NhlGoalReplayFrame> frames;
        try
        {
            frames = JsonSerializer.Deserialize<List<NhlGoalReplayFrame>>(entity.FramesJson, JsonOptions) ?? [];
        }
        catch (JsonException)
        {
            frames = [];
        }

        return new NhlGoalReplayDto(
            entity.GameId,
            entity.EventId,
            entity.Period,
            entity.TimeInPeriod,
            entity.TeamAbbreviation,
            entity.ScorerPlayerId,
            entity.ScorerName,
            entity.Description,
            entity.HomeTeamAbbreviation,
            entity.AwayTeamAbbreviation,
            frames);
    }
}
