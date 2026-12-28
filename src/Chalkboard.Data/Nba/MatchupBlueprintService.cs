using Chalkboard.Core.Common;
using Chalkboard.Core.Nba;
using Chalkboard.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Chalkboard.Data.Nba;

public sealed class MatchupBlueprintService(
    IDbContextFactory<ChalkboardDbContext> dbFactory,
    PbpAnalyticsService pbpAnalyticsService)
{
    public MatchupBlueprintDto BuildBlueprint(
        string season,
        string favoriteAbbr,
        string opponentAbbr,
        bool favoriteIsHome,
        LeagueSpatialSummaryDto? spatial,
        IReadOnlyDictionary<string, TeamQuarterDnaDto>? quarterDna,
        IReadOnlyList<InjuredPlayerDto> favInjuries,
        IReadOnlyList<InjuredPlayerDto> oppInjuries,
        IReadOnlyList<PlayerGameLogDto> favLogs,
        IReadOnlyList<PlayerGameLogDto> oppLogs)
    {
        var favKey = favoriteAbbr.Trim().ToUpperInvariant();
        var oppKey = opponentAbbr.Trim().ToUpperInvariant();

        CourtClashDto? favClash = null;
        CourtClashDto? oppClash = null;
        TeamSpatialProfileDto? favSpatial = null;
        TeamSpatialProfileDto? oppSpatial = null;

        if (spatial is not null)
        {
            favClash = PbpSpatialEngine.BuildClash(spatial, favKey, oppKey);
            oppClash = PbpSpatialEngine.BuildClash(spatial, oppKey, favKey);
            spatial.Teams.TryGetValue(favKey, out favSpatial);
            spatial.Teams.TryGetValue(oppKey, out oppSpatial);
        }

        var (spatialDelta, spatialSummary) = PbpSpatialEngine.ComputeSpatialPredictionDelta(favClash, oppClash);

        MatchupQuarterWaveDto? wave = null;
        if (quarterDna is not null
            && quarterDna.TryGetValue(favKey, out var favQ)
            && quarterDna.TryGetValue(oppKey, out var oppQ))
        {
            wave = QuarterDnaEngine.BuildMatchupWave(favQ, oppQ);
        }

        var favRipples = InjuryRippleEngine.AnalyzeTeamInjuries(favKey, favInjuries, favLogs);
        var oppRipples = InjuryRippleEngine.AnalyzeTeamInjuries(oppKey, oppInjuries, oppLogs);

        return new MatchupBlueprintDto(
            Season: season,
            FavoriteTeam: favKey,
            OpponentTeam: oppKey,
            FavoriteIsHome: favoriteIsHome,
            FavoriteAttackClash: favClash,
            OpponentAttackClash: oppClash,
            FavoriteSpatial: favSpatial,
            OpponentSpatial: oppSpatial,
            QuarterWave: wave,
            FavoriteInjuryRipples: favRipples,
            OpponentInjuryRipples: oppRipples,
            SpatialPredictionDelta: spatialDelta,
            SpatialPredictionSummary: spatialSummary);
    }

    public async Task<Result<MatchupBlueprintDto>> GetBlueprintAsync(
        string season,
        string favoriteAbbr,
        string opponentAbbr,
        bool favoriteIsHome,
        CancellationToken cancellationToken = default)
    {
        var favKey = favoriteAbbr.Trim().ToUpperInvariant();
        var oppKey = opponentAbbr.Trim().ToUpperInvariant();

        var spatialRes = await pbpAnalyticsService.GetLeagueSpatialSummaryAsync(season, cancellationToken);
        var quarterRes = await pbpAnalyticsService.GetLeagueQuarterDnaAsync(season, cancellationToken);

        var spatial = spatialRes.TryGetValue(out var sp) ? sp : null;
        var quarterDna = quarterRes.TryGetValue(out var qd) ? qd : null;

        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);

        var logs = await dbContext.PlayerGameLogs
            .AsNoTracking()
            .Where(l => l.Season == season
                        && (l.TeamAbbreviation == favKey || l.TeamAbbreviation == oppKey))
            .ToListAsync(cancellationToken);

        var favLogs = logs
            .Where(l => string.Equals(l.TeamAbbreviation, favKey, StringComparison.OrdinalIgnoreCase))
            .Select(MapLog)
            .ToList();
        var oppLogs = logs
            .Where(l => string.Equals(l.TeamAbbreviation, oppKey, StringComparison.OrdinalIgnoreCase))
            .Select(MapLog)
            .ToList();

        var injuries = await dbContext.PlayerInjuries
            .AsNoTracking()
            .Where(i => (i.Season == season || string.IsNullOrEmpty(season))
                        && (i.TeamAbbreviation == favKey || i.TeamAbbreviation == oppKey))
            .ToListAsync(cancellationToken);

        var seasonStats = await dbContext.PlayerSeasonStats
            .AsNoTracking()
            .Where(p => p.Season == season
                        && (p.TeamAbbreviation == favKey || p.TeamAbbreviation == oppKey))
            .ToListAsync(cancellationToken);

        var favInj = MapInjuries(injuries.Where(i => string.Equals(i.TeamAbbreviation, favKey, StringComparison.OrdinalIgnoreCase)), seasonStats);
        var oppInj = MapInjuries(injuries.Where(i => string.Equals(i.TeamAbbreviation, oppKey, StringComparison.OrdinalIgnoreCase)), seasonStats);

        var blueprint = BuildBlueprint(
            season,
            favKey,
            oppKey,
            favoriteIsHome,
            spatial,
            quarterDna,
            favInj,
            oppInj,
            favLogs,
            oppLogs);

        return Result.Success(blueprint);
    }

    public static PlayerGameLogDto MapLog(PlayerGameLogEntity e) => new(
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

    private static IReadOnlyList<InjuredPlayerDto> MapInjuries(
        IEnumerable<PlayerInjuryEntity> entities,
        List<PlayerSeasonStatEntity> seasonStats)
    {
        var statByName = new Dictionary<string, PlayerSeasonStatEntity>(StringComparer.OrdinalIgnoreCase);
        foreach (var s in seasonStats)
        {
            statByName.TryAdd(s.PlayerName, s);
        }

        return entities
            .Select(e =>
            {
                statByName.TryGetValue(e.PlayerName, out var stat);
                var impact = GamePrepPredictionEngine.EstimatePlayerInjuryImpact(
                    e.Status,
                    stat?.MinutesPerGame,
                    stat?.Pts,
                    stat?.Pie);
                return new InjuredPlayerDto(
                    PlayerName: e.PlayerName,
                    TeamAbbreviation: e.TeamAbbreviation,
                    Position: e.Position,
                    Status: e.Status,
                    InjuryType: e.InjuryType,
                    ReturnDate: e.ReturnDate,
                    ShortComment: e.ShortComment,
                    UpdatedUtc: e.UpdatedUtc,
                    SeasonPtsPerGame: stat is not null ? Math.Round(stat.Pts, 1) : null,
                    SeasonMinutesPerGame: stat is not null ? Math.Round(stat.MinutesPerGame, 1) : null,
                    SeasonPie: stat?.Pie,
                    ImpactPoints: impact);
            })
            .OrderByDescending(i => i.ImpactPoints)
            .ToList();
    }
}
