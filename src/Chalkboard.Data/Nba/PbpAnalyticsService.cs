using System.Text.Json;
using System.Text.RegularExpressions;
using Chalkboard.Core.Common;
using Chalkboard.Core.Nba;
using Chalkboard.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Chalkboard.Data.Nba;

public sealed partial class PbpAnalyticsService(
    IDbContextFactory<ChalkboardDbContext> dbFactory,
    PbpAnalyticsCache cache)
{
    private static readonly JsonSerializerOptions SnapshotJsonOpts = new(JsonSerializerDefaults.Web);

    [GeneratedRegex(@"\(([^()]+?)(?:\s+\d+\s+AST|\s+assists)\)", RegexOptions.IgnoreCase)]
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

        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);

        var pbpCount = await dbContext.PlayByPlayEvents
            .AsNoTracking()
            .CountAsync(e => e.Game != null && e.Game.Season == season, cancellationToken);

        if (cache.TryGetSpatial(season, pbpCount, out var cached) && cached is not null)
        {
            return Result.Success(cached);
        }

        var spatialKey = $"nba:spatial:{season}";
        var precomputed = await TryReadPrecomputedAsync<LeagueSpatialSummaryDto>(dbContext, spatialKey, pbpCount, cancellationToken);
        if (precomputed is not null)
        {
            cache.SetSpatial(season, pbpCount, precomputed);
            return Result.Success(precomputed);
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
                e.ActionType,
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
                Made: string.Equals(s.ShotResult, "Made", StringComparison.OrdinalIgnoreCase),
                ActionType: s.ActionType));
        }

        var summary = PbpSpatialEngine.BuildLeagueSummary(season, inputs);
        cache.SetSpatial(season, pbpCount, summary);
        await SavePrecomputedSafeAsync(dbContext, spatialKey, "spatial", season, pbpCount, summary, cancellationToken);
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

        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);

        var pbpCount = await dbContext.PlayByPlayEvents
            .AsNoTracking()
            .CountAsync(e => e.Game != null && e.Game.Season == season, cancellationToken);

        if (cache.TryGetQuarterDna(season, pbpCount, out var cached) && cached is not null)
        {
            return Result.Success(cached);
        }

        var quarterKey = $"nba:quarter-dna:{season}";
        var precomputed = await TryReadPrecomputedAsync<Dictionary<string, TeamQuarterDnaDto>>(dbContext, quarterKey, pbpCount, cancellationToken);
        if (precomputed is not null)
        {
            var dict = new Dictionary<string, TeamQuarterDnaDto>(precomputed, StringComparer.OrdinalIgnoreCase);
            cache.SetQuarterDna(season, pbpCount, dict);
            return Result.Success<IReadOnlyDictionary<string, TeamQuarterDnaDto>>(dict);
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
        await SavePrecomputedSafeAsync(dbContext, quarterKey, "quarter-dna", season, pbpCount, dna, cancellationToken);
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

        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);

        var pbpCount = await dbContext.PlayByPlayEvents
            .AsNoTracking()
            .CountAsync(e => e.Game != null && e.Game.Season == season, cancellationToken);

        if (cache.TryGetSeasonAssistWebs(season, pbpCount, out var cached) && cached is not null)
        {
            return Result.Success(cached);
        }

        var assistKey = $"nba:assist-webs:{season}";
        var precomputed = await TryReadPrecomputedAsync<Dictionary<string, AssistWebDto>>(dbContext, assistKey, pbpCount, cancellationToken);
        if (precomputed is not null)
        {
            var dict = new Dictionary<string, AssistWebDto>(precomputed, StringComparer.OrdinalIgnoreCase);
            cache.SetSeasonAssistWebs(season, pbpCount, dict);
            return Result.Success<IReadOnlyDictionary<string, AssistWebDto>>(dict);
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
                e.ActionType,
                e.Description,
                e.SubType,
                e.IsClutch,
                e.XLegacy,
                e.YLegacy,
                e.Period,
                e.Clock
            })
            .ToListAsync(cancellationToken);

        var passingStats = await dbContext.PlayerPassingStats
            .AsNoTracking()
            .Where(p => p.Season == season)
            .ToListAsync(cancellationToken);

        var passingLookup = BuildPassingLookup(passingStats);

        var totalMakesByTeam = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var astMakesByTeam = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var astPtsByTeam = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var shotsByTeam = new Dictionary<string, List<AssistedShotPointDto>>(StringComparer.OrdinalIgnoreCase);
        var duosByTeam = new Dictionary<string, Dictionary<(string Passer, string Scorer), (int Count, int Threes, int Rims, int MidPaint, int Pts, double SumX, double SumY)>>(StringComparer.OrdinalIgnoreCase);
        var passersByTeam = new Dictionary<string, Dictionary<string, (int Count, int Pts, int Threes, int Rims)>>(StringComparer.OrdinalIgnoreCase);
        var receiversByTeam = new Dictionary<string, Dictionary<string, (int Count, int Pts, int Threes, int Rims)>>(StringComparer.OrdinalIgnoreCase);

        foreach (var s in madeShots)
        {
            var team = s.Team.Trim().ToUpperInvariant();
            totalMakesByTeam[team] = totalMakesByTeam.GetValueOrDefault(team) + 1;

            var match = AssistRegex().Match(s.Description);
            if (!match.Success) continue;

            var passer = match.Groups[1].Value.Trim();
            var scorer = string.IsNullOrWhiteSpace(s.PlayerName) ? "Scorer" : s.PlayerName.Trim();
            var isThree = PbpSpatialEngine.IsThreePoint(s.Description, s.ActionType);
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
                var zoneId = PbpSpatialEngine.ClassifyZone(x, y, s.Description, s.ActionType);
                var zoneLabel = CourtZoneId.All.FirstOrDefault(z => z.Id == zoneId).Label ?? zoneId;
                var creationType = GameDnaEngine.ClassifyAssistCreation(s.Description, s.SubType, isThree);
                shotList.Add(new AssistedShotPointDto(
                    team, passer, scorer, x, y, isThree, s.Period, PlayByPlayPlayMatcher.FormatClock(s.Clock), zoneLabel, pts, creationType, s.IsClutch));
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

            if (!receiversByTeam.TryGetValue(team, out var rDict))
            {
                rDict = new Dictionary<string, (int, int, int, int)>(StringComparer.OrdinalIgnoreCase);
                receiversByTeam[team] = rDict;
            }
            var rCur = rDict.GetValueOrDefault(scorer);
            rDict[scorer] = (
                rCur.Count + 1,
                rCur.Pts + pts,
                rCur.Threes + (isThree ? 1 : 0),
                rCur.Rims + (isRim ? 1 : 0));
        }

        var result = new Dictionary<string, AssistWebDto>(StringComparer.OrdinalIgnoreCase);
        foreach (var team in totalMakesByTeam.Keys)
        {
            var duos = duosByTeam.TryGetValue(team, out var dd)
                ? dd.OrderByDescending(k => k.Value.Count).ThenByDescending(k => k.Value.Pts).Take(5)
                    .Select(k =>
                    {
                        var pLast = LastNameKey(k.Key.Passer);
                        var sLast = LastNameKey(k.Key.Scorer);
                        var recip = dd
                            .Where(o => string.Equals(LastNameKey(o.Key.Passer), sLast, StringComparison.Ordinal)
                                        && string.Equals(LastNameKey(o.Key.Scorer), pLast, StringComparison.Ordinal))
                            .Sum(o => o.Value.Count);
                        return new AssistDuoDto(
                            team, k.Key.Passer, k.Key.Scorer, k.Value.Count, k.Value.Threes, k.Value.Rims,
                            k.Value.MidPaint, k.Value.Pts,
                            Math.Round(k.Value.SumX / k.Value.Count, 1),
                            Math.Round(k.Value.SumY / k.Value.Count, 1),
                            recip);
                    })
                    .ToList()
                : [];

            var passers = passersByTeam.TryGetValue(team, out var pd)
                ? pd.OrderByDescending(k => k.Value.Count).ThenByDescending(k => k.Value.Pts).Take(5)
                    .Select(k =>
                    {
                        var ps = ResolvePassingStat(passingLookup, team, k.Key);
                        var targets = duosByTeam.TryGetValue(team, out var tdd)
                            ? tdd.Where(d => string.Equals(d.Key.Passer, k.Key, StringComparison.OrdinalIgnoreCase))
                                .OrderByDescending(d => d.Value.Count)
                                .Take(2)
                                .Select(d => $"{d.Key.Scorer} ({d.Value.Count})")
                            : [];
                        var targetStr = string.Join(", ", targets);
                        return new PasserSummaryDto(
                            team, k.Key, k.Value.Count, k.Value.Pts, k.Value.Threes, k.Value.Rims,
                            ps?.PotentialAst,
                            ps?.SecondaryAst,
                            ps?.PassesMade,
                            ps?.AstToPassPct is double pct ? Math.Round(pct * 100.0, 1) : null,
                            string.IsNullOrEmpty(targetStr) ? null : $"→ {targetStr}");
                    })
                    .ToList()
                : [];

            var receivers = receiversByTeam.TryGetValue(team, out var rd)
                ? rd.OrderByDescending(k => k.Value.Count).ThenByDescending(k => k.Value.Pts).Take(5)
                    .Select(k =>
                    {
                        var feeders = duosByTeam.TryGetValue(team, out var fdd)
                            ? fdd.Where(d => string.Equals(d.Key.Scorer, k.Key, StringComparison.OrdinalIgnoreCase))
                                .OrderByDescending(d => d.Value.Count)
                                .Take(2)
                                .Select(d => $"{d.Key.Passer} ({d.Value.Count})")
                            : [];
                        var feederStr = string.Join(", ", feeders);
                        return new ReceiverSummaryDto(
                            team, k.Key, k.Value.Count, k.Value.Pts, k.Value.Threes, k.Value.Rims,
                            string.IsNullOrEmpty(feederStr) ? null : $"← {feederStr}");
                    })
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
                AwayReceivers: [],
                HomeReceivers: receivers,
                Shots: shotsByTeam.GetValueOrDefault(team) ?? []);
        }

        cache.SetSeasonAssistWebs(season, pbpCount, result);
        await SavePrecomputedSafeAsync(dbContext, assistKey, "assist-webs", season, pbpCount, result, cancellationToken);
        return Result.Success<IReadOnlyDictionary<string, AssistWebDto>>(result);
    }

    private static async Task<T?> TryReadPrecomputedAsync<T>(
        ChalkboardDbContext dbContext,
        string cacheKey,
        int expectedSourceCount,
        CancellationToken ct) where T : class
    {
        try
        {
            var row = await dbContext.PrecomputedAnalytics
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.CacheKey == cacheKey && x.SourceCount == expectedSourceCount, ct);
            if (row is null || string.IsNullOrWhiteSpace(row.PayloadJson))
                return null;
            return JsonSerializer.Deserialize<T>(row.PayloadJson, SnapshotJsonOpts);
        }
        catch
        {
            return null;
        }
    }

    private static async Task SavePrecomputedSafeAsync<T>(
        ChalkboardDbContext dbContext,
        string cacheKey,
        string category,
        string season,
        int sourceCount,
        T payload,
        CancellationToken ct)
    {
        try
        {
            var json = JsonSerializer.Serialize(payload, SnapshotJsonOpts);
            var existing = await dbContext.PrecomputedAnalytics.FirstOrDefaultAsync(x => x.CacheKey == cacheKey, ct);
            if (existing is null)
            {
                dbContext.PrecomputedAnalytics.Add(new PrecomputedAnalyticsEntity
                {
                    CacheKey = cacheKey,
                    Category = category,
                    Season = season,
                    SourceCount = sourceCount,
                    PayloadJson = json,
                    ComputedUtc = DateTime.UtcNow
                });
            }
            else
            {
                existing.Category = category;
                existing.Season = season;
                existing.SourceCount = sourceCount;
                existing.PayloadJson = json;
                existing.ComputedUtc = DateTime.UtcNow;
            }

            await dbContext.SaveChangesAsync(ct);
        }
        catch
        {
            // Best-effort snapshot persistence; in-memory cache already holds the result.
        }
    }

    public async Task<AssistWebDto> EnrichAssistWebWithPassingStatsAsync(
        string season,
        AssistWebDto web,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);

        var passingStats = await dbContext.PlayerPassingStats
            .AsNoTracking()
            .Where(p => p.Season == season)
            .ToListAsync(cancellationToken);

        if (passingStats.Count == 0)
        {
            return web;
        }

        var lookup = BuildPassingLookup(passingStats);
        IReadOnlyList<PasserSummaryDto> Enrich(IReadOnlyList<PasserSummaryDto> list) =>
            list.Select(p =>
            {
                var ps = ResolvePassingStat(lookup, p.TeamAbbreviation, p.PasserName);
                return ps is null
                    ? p
                    : p with
                    {
                        PotentialAstPerGame = ps.PotentialAst,
                        SecondaryAstPerGame = ps.SecondaryAst,
                        PassesMadePerGame = ps.PassesMade,
                        AstToPassPct = ps.AstToPassPct is double pct ? Math.Round(pct * 100.0, 1) : null
                    };
            }).ToList();

        return web with
        {
            AwayPassers = Enrich(web.AwayPassers),
            HomePassers = Enrich(web.HomePassers)
        };
    }

    private static Dictionary<string, Entities.PlayerPassingStatEntity> BuildPassingLookup(
        List<Entities.PlayerPassingStatEntity> stats)
    {
        var map = new Dictionary<string, Entities.PlayerPassingStatEntity>(StringComparer.OrdinalIgnoreCase);
        foreach (var s in stats)
        {
            map.TryAdd($"{s.TeamAbbreviation}|{LastNameKey(s.PlayerName)}", s);
            map.TryAdd($"*|{LastNameKey(s.PlayerName)}", s);
        }
        return map;
    }

    private static Entities.PlayerPassingStatEntity? ResolvePassingStat(
        Dictionary<string, Entities.PlayerPassingStatEntity> lookup,
        string team,
        string passerName)
    {
        var key = LastNameKey(passerName);
        if (lookup.TryGetValue($"{team}|{key}", out var exact)) return exact;
        return lookup.TryGetValue($"*|{key}", out var any) ? any : null;
    }

    private static string LastNameKey(string name)
    {
        var parts = name.Trim().ToLowerInvariant()
            .Replace(".", string.Empty)
            .Replace("'", string.Empty)
            .Replace("-", " ")
            .Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return string.Empty;
        if (parts.Length >= 2 && parts[^1] is "jr" or "sr" or "ii" or "iii" or "iv")
        {
            return $"{parts[^2]} {parts[^1]}";
        }
        return parts[^1];
    }
}
