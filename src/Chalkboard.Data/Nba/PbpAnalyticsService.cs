using System.Text.RegularExpressions;
using Chalkboard.Core.Common;
using Chalkboard.Core.Nba;
using Microsoft.EntityFrameworkCore;

namespace Chalkboard.Data.Nba;

public sealed partial class PbpAnalyticsService(
    ChalkboardDbContext dbContext,
    PbpAnalyticsCache cache)
{
    [GeneratedRegex(@"\(([^()]+?)\s+\d+\s+AST\)", RegexOptions.IgnoreCase)]
    private static partial Regex AssistRegex();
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

    public async Task<Result<IReadOnlyDictionary<string, AssistWebDto>>> GetLeagueSeasonAssistWebsAsync(
        string season,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(season))
        {
            return Result.Failure<IReadOnlyDictionary<string, AssistWebDto>>(
                Error.BadRequest("PbpAnalytics.InvalidSeason", "Season is required."));
        }

        var pbpCount = await dbContext.PlayByPlayEvents
            .AsNoTracking()
            .CountAsync(e => e.Game != null && e.Game.Season == season, cancellationToken);

        if (cache.TryGetSeasonAssistWebs(season, pbpCount, out var cached) && cached is not null)
        {
            return Result.Success(cached);
        }

        var madeShots = await dbContext.PlayByPlayEvents
            .AsNoTracking()
            .Where(e => e.Game != null
                        && e.Game.Season == season
                        && e.IsFieldGoal
                        && e.ShotResult == "Made"
                        && e.TeamAbbreviation != null)
            .OrderByDescending(e => e.Game!.GameDate)
            .ThenByDescending(e => e.ActionNumber)
            .Select(e => new
            {
                Team = e.TeamAbbreviation!,
                e.PlayerName,
                e.Description,
                e.XLegacy,
                e.YLegacy,
                e.Period,
                e.Clock
            })
            .ToListAsync(cancellationToken);

        var totalMakesByTeam = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var astMakesByTeam = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var astPtsByTeam = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var shotsByTeam = new Dictionary<string, List<AssistedShotPointDto>>(StringComparer.OrdinalIgnoreCase);
        var duosByTeam = new Dictionary<string, Dictionary<(string Passer, string Scorer), (int Count, int Threes, int Rims, int MidPaint, int Pts, double SumX, double SumY)>>(StringComparer.OrdinalIgnoreCase);
        var passersByTeam = new Dictionary<string, Dictionary<string, (int Count, int Pts, int Threes, int Rims)>>(StringComparer.OrdinalIgnoreCase);

        foreach (var s in madeShots)
        {
            var team = s.Team.Trim().ToUpperInvariant();
            totalMakesByTeam[team] = totalMakesByTeam.GetValueOrDefault(team) + 1;

            var match = AssistRegex().Match(s.Description);
            if (!match.Success) continue;

            var passer = match.Groups[1].Value.Trim();
            var scorer = string.IsNullOrWhiteSpace(s.PlayerName) ? "Scorer" : s.PlayerName.Trim();
            var isThree = s.Description.Contains("3PT", StringComparison.OrdinalIgnoreCase);
            var pts = isThree ? 3 : 2;
            var x = s.XLegacy ?? 0;
            var y = s.YLegacy ?? 20;
            var isRim = !isThree && (x * x + y * y) <= 2500;
            var isMidPaint = !isThree && !isRim;

            astMakesByTeam[team] = astMakesByTeam.GetValueOrDefault(team) + 1;
            astPtsByTeam[team] = astPtsByTeam.GetValueOrDefault(team) + pts;

            if (!shotsByTeam.TryGetValue(team, out var shotList))
            {
                shotList = [];
                shotsByTeam[team] = shotList;
            }
            if (shotList.Count < 150)
            {
                var zoneId = PbpSpatialEngine.ClassifyZone(x, y, s.Description);
                var zoneLabel = CourtZoneId.All.FirstOrDefault(z => z.Id == zoneId).Label ?? zoneId;
                shotList.Add(new AssistedShotPointDto(
                    team, passer, scorer, x, y, isThree, s.Period, PlayByPlayPlayMatcher.FormatClock(s.Clock), zoneLabel, pts));
            }

            if (!duosByTeam.TryGetValue(team, out var duoDict))
            {
                duoDict = new Dictionary<(string Passer, string Scorer), (int, int, int, int, int, double, double)>();
                duosByTeam[team] = duoDict;
            }
            var dCur = duoDict.GetValueOrDefault((passer, scorer));
            duoDict[(passer, scorer)] = (
                dCur.Count + 1,
                dCur.Threes + (isThree ? 1 : 0),
                dCur.Rims + (isRim ? 1 : 0),
                dCur.MidPaint + (isMidPaint ? 1 : 0),
                dCur.Pts + pts,
                dCur.SumX + x,
                dCur.SumY + y);

            if (!passersByTeam.TryGetValue(team, out var pDict))
            {
                pDict = new Dictionary<string, (int, int, int, int)>(StringComparer.OrdinalIgnoreCase);
                passersByTeam[team] = pDict;
            }
            var pCur = pDict.GetValueOrDefault(passer);
            pDict[passer] = (
                pCur.Count + 1,
                pCur.Pts + pts,
                pCur.Threes + (isThree ? 1 : 0),
                pCur.Rims + (isRim ? 1 : 0));
        }

        var result = new Dictionary<string, AssistWebDto>(StringComparer.OrdinalIgnoreCase);
        foreach (var team in totalMakesByTeam.Keys)
        {
            var duos = duosByTeam.TryGetValue(team, out var dd)
                ? dd.OrderByDescending(k => k.Value.Count).ThenByDescending(k => k.Value.Pts).Take(5)
                    .Select(k => new AssistDuoDto(
                        team, k.Key.Passer, k.Key.Scorer, k.Value.Count, k.Value.Threes, k.Value.Rims,
                        k.Value.MidPaint, k.Value.Pts,
                        Math.Round(k.Value.SumX / k.Value.Count, 1),
                        Math.Round(k.Value.SumY / k.Value.Count, 1)))
                    .ToList()
                : [];

            var passers = passersByTeam.TryGetValue(team, out var pd)
                ? pd.OrderByDescending(k => k.Value.Count).ThenByDescending(k => k.Value.Pts).Take(4)
                    .Select(k => new PasserSummaryDto(
                        team, k.Key, k.Value.Count, k.Value.Pts, k.Value.Threes, k.Value.Rims))
                    .ToList()
                : [];

            result[team] = new AssistWebDto(
                AwayAssistedMakes: 0,
                AwayTotalMakes: 0,
                HomeAssistedMakes: astMakesByTeam.GetValueOrDefault(team),
                HomeTotalMakes: totalMakesByTeam.GetValueOrDefault(team),
                AwayAssistedPts: 0,
                HomeAssistedPts: astPtsByTeam.GetValueOrDefault(team),
                AwayDuos: [],
                HomeDuos: duos,
                AwayPassers: [],
                HomePassers: passers,
                Shots: shotsByTeam.GetValueOrDefault(team) ?? []);
        }

        cache.SetSeasonAssistWebs(season, pbpCount, result);
        return Result.Success<IReadOnlyDictionary<string, AssistWebDto>>(result);
    }
}
