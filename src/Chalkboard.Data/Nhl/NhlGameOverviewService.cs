using System.Text.Json;
using Chalkboard.Core.Common;
using Chalkboard.Core.Nhl;
using Chalkboard.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Chalkboard.Data.Nhl;

public sealed record NhlGameOverviewResult(
    NhlGameEntity Game,
    NhlTeamEntity? AwayTeam,
    NhlTeamEntity? HomeTeam,
    NhlGameDnaDto? GameDna,
    IReadOnlyList<NhlSkaterGameLogDto> AwaySkaters,
    IReadOnlyList<NhlSkaterGameLogDto> HomeSkaters,
    IReadOnlyList<NhlGoalieGameLogDto> AwayGoalies,
    IReadOnlyList<NhlGoalieGameLogDto> HomeGoalies,
    IReadOnlyList<NhlShotEntity> Shots,
    IReadOnlyList<NhlGoalReplayDto> Replays,
    IReadOnlyList<NhlShotTypeSplitDto> AwayShotTypes,
    IReadOnlyList<NhlShotTypeSplitDto> HomeShotTypes,
    int EventCount);

public sealed record NhlUpcomingMatchupPreviewResult(
    NhlGameEntity Game,
    NhlTeamEntity? AwayTeam,
    NhlTeamEntity? HomeTeam,
    IReadOnlyList<NhlMiddleOutStatRow> SeasonMiddleOutStats,
    IReadOnlyList<NhlSkaterSeasonStatEntity> AwayKeySkaters,
    IReadOnlyList<NhlSkaterSeasonStatEntity> HomeKeySkaters,
    IReadOnlyList<NhlGoalieSeasonStatEntity> AwayKeyGoalies,
    IReadOnlyList<NhlGoalieSeasonStatEntity> HomeKeyGoalies,
    IReadOnlyList<NhlGameEntity> PriorMeetings,
    NhlMatchupBlueprintDto? Blueprint);

public sealed class NhlGameOverviewService(
    IDbContextFactory<ChalkboardDbContext> dbFactory,
    NhlStatsService nhlStatsService)
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public async Task<Result<NhlGameOverviewResult>> GetGameOverviewAsync(string gameId, CancellationToken ct = default)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(ct);

        var game = await dbContext.NhlGames.AsNoTracking().FirstOrDefaultAsync(g => g.GameId == gameId, ct);
        if (game is null)
            return Result.Failure<NhlGameOverviewResult>(Error.NotFound("Nhl.GameNotFound", $"NHL game '{gameId}' not found."));

        var awayTeam = await dbContext.NhlTeams.AsNoTracking().FirstOrDefaultAsync(t => t.Abbreviation == game.AwayTeamAbbreviation, ct);
        var homeTeam = await dbContext.NhlTeams.AsNoTracking().FirstOrDefaultAsync(t => t.Abbreviation == game.HomeTeamAbbreviation, ct);

        var events = await dbContext.NhlPlayByPlayEvents.AsNoTracking()
            .Where(e => e.GameId == gameId)
            .OrderBy(e => e.Period).ThenBy(e => e.EventId)
            .ToListAsync(ct);

        var shots = await dbContext.NhlShots.AsNoTracking()
            .Where(s => s.GameId == gameId)
            .OrderBy(s => s.Period).ThenBy(s => s.EventId)
            .ToListAsync(ct);

        var shifts = await dbContext.NhlShifts.AsNoTracking()
            .Where(s => s.GameId == gameId)
            .ToListAsync(ct);

        var replayEntities = await dbContext.NhlGoalReplays.AsNoTracking()
            .Where(r => r.GameId == gameId)
            .OrderBy(r => r.Period).ThenBy(r => r.EventId)
            .ToListAsync(ct);

        var replays = replayEntities.Select(DeserializeReplay).ToList();

        var shiftPlayerIds = shifts.Select(s => s.PlayerId).Distinct().ToList();
        var goalieIds = new HashSet<int>(await dbContext.NhlGoalieSeasonStats.AsNoTracking()
            .Where(g => shiftPlayerIds.Contains(g.PlayerId))
            .Select(g => g.PlayerId).ToListAsync(ct));

        NhlGameDnaDto? gameDna = null;
        if (events.Count > 0 || shots.Count > 0)
        {
            var pbpInputs = events.Select(e => new NhlPbpInput(
                e.EventId, e.Period, e.TimeInPeriod, e.TimeRemaining, e.SecondsRemaining, e.SituationCode,
                e.TeamAbbreviation, e.PlayerId, e.PlayerName, e.Assist1PlayerId, e.Assist1PlayerName,
                e.Assist2PlayerId, e.Assist2PlayerName, e.GoalieId, e.EventType, e.ShotType, e.ZoneCode,
                e.XCoord, e.YCoord, e.ScoreHome, e.ScoreAway, e.Description, e.HasGoalReplay)).ToList();

            var shotInputs = shots.Select(s => new NhlShotInput(
                s.GameId, s.TeamAbbreviation,
                string.Equals(s.TeamAbbreviation, game.HomeTeamAbbreviation, StringComparison.OrdinalIgnoreCase)
                    ? game.AwayTeamAbbreviation : game.HomeTeamAbbreviation,
                s.PlayerName, s.PlayerId, s.EventType, s.ShotType, s.SituationCode,
                s.XCoord, s.YCoord, s.IsGoal)).ToList();

            var shiftInputs = shifts.Select(s => new NhlShiftInput(
                s.PlayerId, s.PlayerName, s.TeamAbbreviation, s.Period,
                s.StartSeconds, s.EndSeconds, s.DurationSeconds, goalieIds.Contains(s.PlayerId))).ToList();

            gameDna = NhlGameDnaEngine.Build(
                game.GameId, game.AwayTeamAbbreviation, game.HomeTeamAbbreviation,
                game.AwayScore ?? 0, game.HomeScore ?? 0, pbpInputs, shotInputs, shiftInputs);
        }

        var skaterLogs = await dbContext.NhlSkaterGameLogs.AsNoTracking()
            .Where(l => l.GameId == gameId)
            .OrderByDescending(l => l.Points).ThenByDescending(l => l.Goals).ThenByDescending(l => l.ToiSeconds)
            .ToListAsync(ct);

        var goalieLogs = await dbContext.NhlGoalieGameLogs.AsNoTracking()
            .Where(g => g.GameId == gameId)
            .OrderByDescending(g => g.ToiSeconds)
            .ToListAsync(ct);

        var awaySkaters = skaterLogs
            .Where(l => string.Equals(l.TeamAbbreviation, game.AwayTeamAbbreviation, StringComparison.OrdinalIgnoreCase))
            .Select(MapSkaterLog).ToList();
        var homeSkaters = skaterLogs
            .Where(l => string.Equals(l.TeamAbbreviation, game.HomeTeamAbbreviation, StringComparison.OrdinalIgnoreCase))
            .Select(MapSkaterLog).ToList();
        var awayGoalies = goalieLogs
            .Where(g => string.Equals(g.TeamAbbreviation, game.AwayTeamAbbreviation, StringComparison.OrdinalIgnoreCase))
            .Select(MapGoalieLog).ToList();
        var homeGoalies = goalieLogs
            .Where(g => string.Equals(g.TeamAbbreviation, game.HomeTeamAbbreviation, StringComparison.OrdinalIgnoreCase))
            .Select(MapGoalieLog).ToList();

        var awayShotTypes = BuildShotTypes(shots.Where(s => string.Equals(s.TeamAbbreviation, game.AwayTeamAbbreviation, StringComparison.OrdinalIgnoreCase)).ToList());
        var homeShotTypes = BuildShotTypes(shots.Where(s => string.Equals(s.TeamAbbreviation, game.HomeTeamAbbreviation, StringComparison.OrdinalIgnoreCase)).ToList());

        return Result.Success(new NhlGameOverviewResult(
            game, awayTeam, homeTeam, gameDna,
            awaySkaters, homeSkaters, awayGoalies, homeGoalies,
            shots, replays, awayShotTypes, homeShotTypes, events.Count));
    }

    public async Task<Result<NhlUpcomingMatchupPreviewResult>> GetUpcomingMatchupPreviewAsync(string gameId, CancellationToken ct = default)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(ct);

        var game = await dbContext.NhlGames.AsNoTracking().FirstOrDefaultAsync(g => g.GameId == gameId, ct);
        if (game is null)
            return Result.Failure<NhlUpcomingMatchupPreviewResult>(Error.NotFound("Nhl.GameNotFound", $"NHL game '{gameId}' not found."));

        var awayTeam = await dbContext.NhlTeams.AsNoTracking().FirstOrDefaultAsync(t => t.Abbreviation == game.AwayTeamAbbreviation, ct);
        var homeTeam = await dbContext.NhlTeams.AsNoTracking().FirstOrDefaultAsync(t => t.Abbreviation == game.HomeTeamAbbreviation, ct);

        var middleOut = new List<NhlMiddleOutStatRow>();
        if (awayTeam is not null && homeTeam is not null)
        {
            void Add(string label, double a, double h, string fmt = "0.0")
            {
                var max = Math.Max(0.01, Math.Max(a, h));
                middleOut.Add(new NhlMiddleOutStatRow(label, a.ToString(fmt), h.ToString(fmt),
                    Math.Clamp(a / max * 100.0, 4, 100), Math.Clamp(h / max * 100.0, 4, 100), a > h, h > a));
            }

            var aGp = Math.Max(1, awayTeam.GamesPlayed);
            var hGp = Math.Max(1, homeTeam.GamesPlayed);
            Add("GF/G", (double)awayTeam.GoalsFor / aGp, (double)homeTeam.GoalsFor / hGp, "0.00");
            Add("GA/G", (double)awayTeam.GoalsAgainst / aGp, (double)homeTeam.GoalsAgainst / hGp, "0.00");
            if (awayTeam.ShotsForPerGame.HasValue && homeTeam.ShotsForPerGame.HasValue)
                Add("SF/G", awayTeam.ShotsForPerGame.Value, homeTeam.ShotsForPerGame.Value);
            if (awayTeam.PowerPlayPct.HasValue && homeTeam.PowerPlayPct.HasValue)
                Add("PP%", awayTeam.PowerPlayPct.Value, homeTeam.PowerPlayPct.Value);
            if (awayTeam.PenaltyKillPct.HasValue && homeTeam.PenaltyKillPct.HasValue)
                Add("PK%", awayTeam.PenaltyKillPct.Value, homeTeam.PenaltyKillPct.Value);
            if (awayTeam.FaceoffWinPct.HasValue && homeTeam.FaceoffWinPct.HasValue)
                Add("FO%", awayTeam.FaceoffWinPct.Value, homeTeam.FaceoffWinPct.Value);
        }

        var awaySkaters = await dbContext.NhlSkaterSeasonStats.AsNoTracking()
            .Where(s => s.Season == game.Season && s.TeamAbbreviation == game.AwayTeamAbbreviation)
            .OrderByDescending(s => s.Points).Take(5).ToListAsync(ct);
        var homeSkaters = await dbContext.NhlSkaterSeasonStats.AsNoTracking()
            .Where(s => s.Season == game.Season && s.TeamAbbreviation == game.HomeTeamAbbreviation)
            .OrderByDescending(s => s.Points).Take(5).ToListAsync(ct);
        var awayGoalies = await dbContext.NhlGoalieSeasonStats.AsNoTracking()
            .Where(g => g.Season == game.Season && g.TeamAbbreviation == game.AwayTeamAbbreviation)
            .OrderByDescending(g => g.GamesPlayed).Take(2).ToListAsync(ct);
        var homeGoalies = await dbContext.NhlGoalieSeasonStats.AsNoTracking()
            .Where(g => g.Season == game.Season && g.TeamAbbreviation == game.HomeTeamAbbreviation)
            .OrderByDescending(g => g.GamesPlayed).Take(2).ToListAsync(ct);

        var prior = await dbContext.NhlGames.AsNoTracking()
            .Where(g => g.Season == game.Season && g.GameStatus == 3
                        && ((g.HomeTeamAbbreviation == game.HomeTeamAbbreviation && g.AwayTeamAbbreviation == game.AwayTeamAbbreviation)
                            || (g.HomeTeamAbbreviation == game.AwayTeamAbbreviation && g.AwayTeamAbbreviation == game.HomeTeamAbbreviation)))
            .OrderByDescending(g => g.GameDate)
            .ToListAsync(ct);

        var bpRes = await nhlStatsService.GetMatchupBlueprintAsync(game.Season, game.AwayTeamAbbreviation, game.HomeTeamAbbreviation, favoriteIsHome: false, ct);
        var bp = bpRes.TryGetValue(out var b) ? b : null;

        return Result.Success(new NhlUpcomingMatchupPreviewResult(
            game, awayTeam, homeTeam, middleOut,
            awaySkaters, homeSkaters, awayGoalies, homeGoalies, prior, bp));
    }

    private static IReadOnlyList<NhlShotTypeSplitDto> BuildShotTypes(List<NhlShotEntity> shots)
    {
        var total = Math.Max(1, shots.Count);
        return shots
            .GroupBy(s => string.IsNullOrWhiteSpace(s.ShotType) ? "wrist" : s.ShotType)
            .Select(g =>
            {
                var sog = g.Count(x => x.EventType is "goal" or "shot-on-goal");
                var goals = g.Count(x => x.IsGoal);
                var xg = Math.Round(g.Sum(x => NhlGameDnaEngine.EstimateShotXg(x.XCoord, x.YCoord, x.ShotType, x.SituationCode, x.EventType)), 2);
                return new NhlShotTypeSplitDto(
                    g.Key, g.Count(), sog, goals, xg,
                    Math.Round((double)g.Count() / total * 100.0, 1),
                    sog > 0 ? Math.Round((double)goals / sog * 100.0, 1) : 0.0);
            })
            .OrderByDescending(x => x.Attempts)
            .ToList();
    }

    private static NhlSkaterGameLogDto MapSkaterLog(NhlSkaterGameLogEntity e) =>
        new(e.GameId, e.GameDate, e.PlayerId, e.PlayerName, e.TeamAbbreviation, e.OpponentAbbreviation,
            e.IsHome, e.Position, e.Goals, e.Assists, e.Points, e.PlusMinus, e.PenaltyMinutes,
            e.PowerPlayGoals, e.ShorthandedGoals, e.GameWinningGoals, e.Shots,
            Math.Round(e.ToiSeconds / 60.0, 1), e.Shifts, e.FaceoffWinPct);

    private static NhlGoalieGameLogDto MapGoalieLog(NhlGoalieGameLogEntity e) =>
        new(e.GameId, e.GameDate, e.PlayerId, e.PlayerName, e.TeamAbbreviation, e.OpponentAbbreviation,
            e.IsHome, e.Decision, e.ShotsAgainst, e.Saves, e.GoalsAgainst,
            e.SavePct ?? (e.ShotsAgainst > 0 ? (double)e.Saves / e.ShotsAgainst : 0.0),
            e.Shutout, Math.Round(e.ToiSeconds / 60.0, 1));

    private static NhlGoalReplayDto DeserializeReplay(NhlGoalReplayEntity entity)
    {
        List<NhlGoalReplayFrame> frames;
        try { frames = JsonSerializer.Deserialize<List<NhlGoalReplayFrame>>(entity.FramesJson, JsonOptions) ?? []; }
        catch (JsonException) { frames = []; }
        return new NhlGoalReplayDto(entity.GameId, entity.EventId, entity.Period, entity.TimeInPeriod,
            entity.TeamAbbreviation, entity.ScorerPlayerId, entity.ScorerName, entity.Description,
            entity.HomeTeamAbbreviation, entity.AwayTeamAbbreviation, frames);
    }
}
