using System.Globalization;
using System.Text.Json;
using Chalkboard.Core.Common;
using Chalkboard.Core.Dna;
using Chalkboard.Core.Nba;
using Chalkboard.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Chalkboard.Data.Dna;

public sealed record TonightSlateGameItemDto(
    string GameId,
    SportKind Sport,
    string Season,
    string GameDate,
    string? GameTimeUtc,
    string StatusText,
    bool IsCompleted,
    bool IsLive,
    string AwayTeam,
    string AwayFullName,
    string AwayRecord,
    int? AwayScore,
    bool AwayIsBackToBack,
    int AwayInjuryCount,
    string HomeTeam,
    string HomeFullName,
    string HomeRecord,
    int? HomeScore,
    bool HomeIsBackToBack,
    int HomeInjuryCount,
    string? ArenaName,
    string? Broadcaster,
    bool InvolvesFavoriteTeam,
    MatchupDnaClashDto Clash,
    PostGameAutopsyDto? Autopsy,
    int AwayConferenceRank = 0,
    int HomeConferenceRank = 0,
    string? HighlightVideoUrl = null,
    string? HighlightVideoTitle = null,
    SeasonModelAccuracyDto? ModelAccuracy = null);

public sealed record TonightSlateDto(
    SportKind Sport,
    string Season,
    string SelectedDate,
    string? FavoriteTeamAbbreviation,
    TonightSlateLayout PreferredLayout,
    IReadOnlyList<string> AvailableDates,
    IReadOnlyList<TonightSlateGameItemDto> Games);

public sealed record UnifiedGameDetailDto(
    string GameId,
    SportKind Sport,
    string Season,
    string GameDate,
    string? GameTimeUtc,
    string StatusText,
    bool IsCompleted,
    bool IsLive,
    string AwayTeam,
    string AwayFullName,
    string AwayRecord,
    int? AwayScore,
    bool AwayIsBackToBack,
    int? AwayRestDays,
    IReadOnlyList<TeamDnaInputInjury> AwayInjuries,
    string HomeTeam,
    string HomeFullName,
    string HomeRecord,
    int? HomeScore,
    bool HomeIsBackToBack,
    int? HomeRestDays,
    IReadOnlyList<TeamDnaInputInjury> HomeInjuries,
    string? ArenaName,
    string? Broadcaster,
    MatchupDnaClashDto Clash,
    PostGameAutopsyDto? Autopsy,
    int AwayConferenceRank = 0,
    int HomeConferenceRank = 0,
    string? HighlightVideoUrl = null,
    string? HighlightVideoTitle = null,
    SeasonModelAccuracyDto? ModelAccuracy = null);

public sealed record TeamDnaEvolutionPointDto(
    string SnapshotDate,
    string SummaryTagline,
    double VolatilityScore,
    string VolatilityLabel,
    IReadOnlyList<TeamArchetypeBadgeDto> Archetypes,
    IReadOnlyList<TeamDnaAxisDto> Axes);

public sealed record TeamDnaShiftSummaryDto(
    string TeamAbbreviation,
    string TeamFullName,
    string FirstDate,
    string LatestDate,
    int SnapshotCount,
    double TotalDriftScore,
    string BiggestAxisLabel,
    double BiggestAxisDelta,
    string FirstTagline,
    string LatestTagline,
    double AvgAxisDrift = 0,
    string BiggestAxisKey = "",
    string BiggestAxisFromValue = "—",
    string BiggestAxisToValue = "—",
    int? BiggestAxisFromRank = null,
    int? BiggestAxisToRank = null,
    bool BiggestAxisHigherIsBetter = true,
    double NetAxisDrift = 0);

public sealed record PredictionLedgerItemDto(
    string GameId,
    string GameDate,
    string AwayTeam,
    string HomeTeam,
    string FavoredTeam,
    double FavoredWinPct,
    string VolatilityLabel,
    bool IsGraded,
    bool HasStarted,
    int? ActualAwayScore,
    int? ActualHomeScore,
    bool? PredictionCorrect,
    bool? WasUpset);

public sealed record PredictionLedgerSummaryDto(
    SportKind Sport,
    string Season,
    int TotalSnapshots,
    int GradedCount,
    int CorrectCount,
    int UpsetCount,
    double AccuracyPct,
    IReadOnlyList<PredictionLedgerItemDto> Items,
    int ScheduledLaterCount = 0,
    int TotalCompletedSeasonGames = 0,
    string? TrackingSinceDate = null,
    bool IsPartialCurrentSeason = false);

public sealed class TeamDnaService(
    IDbContextFactory<ChalkboardDbContext> dbFactory,
    ChalkboardPreferences preferences)
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    private static readonly SemaphoreSlim SeasonSnapshotLock = new(1, 1);

    public async Task<Result<TonightSlateDto>> GetTonightSlateAsync(
        SportKind sport,
        string? dateOverride = null,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);
        return sport == SportKind.Nhl
            ? await GetNhlTonightSlateAsync(dbContext, dateOverride, cancellationToken)
            : await GetNbaTonightSlateAsync(dbContext, dateOverride, cancellationToken);
    }

    /// <summary>
    /// Background helper invoked once per scraper wave (and via /admin/jobs) to lock pre-game
    /// prediction snapshots for upcoming games and grade newly completed games.
    /// </summary>
    public async Task<int> SyncDailyPredictionSnapshotsAsync(
        SportKind sport,
        CancellationToken cancellationToken = default) =>
        await SyncNearTermPredictionsAsync(sport, horizonDays: 2, cancellationToken);

    public async Task<Result<UnifiedGameDetailDto>> GetUnifiedGameAsync(
        SportKind sport,
        string gameId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(gameId))
            return Result.Failure<UnifiedGameDetailDto>(Error.BadRequest("Game.InvalidId", "Game ID is required."));

        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);
        return sport == SportKind.Nhl
            ? await GetNhlUnifiedGameAsync(dbContext, gameId.Trim(), cancellationToken)
            : await GetNbaUnifiedGameAsync(dbContext, gameId.Trim(), cancellationToken);
    }

    public async Task<Result<IReadOnlyList<TeamDnaEvolutionPointDto>>> GetTeamDnaEvolutionAsync(
        SportKind sport,
        string teamAbbreviation,
        string? season = null,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);
        var resolvedSeason = string.IsNullOrWhiteSpace(season)
            ? await ResolveLatestSeasonAsync(dbContext, sport, cancellationToken)
            : season.Trim();

        await EnsureSeasonDnaSnapshotsAsync(dbContext, sport, resolvedSeason, cancellationToken);

        var sportCode = sport.ToCode();
        var abbr = teamAbbreviation.Trim().ToUpperInvariant();
        var query = dbContext.TeamDnaSnapshots
            .AsNoTracking()
            .Where(s => s.Sport == sportCode && s.TeamAbbreviation == abbr);

        if (!string.IsNullOrWhiteSpace(resolvedSeason))
            query = query.Where(s => s.Season == resolvedSeason);

        var rows = await query
            .OrderBy(s => s.SnapshotDate)
            .ToListAsync(cancellationToken);

        var points = rows.Select(r => new TeamDnaEvolutionPointDto(
            SnapshotDate: r.SnapshotDate,
            SummaryTagline: r.SummaryTagline,
            VolatilityScore: r.VolatilityScore,
            VolatilityLabel: r.VolatilityLabel,
            Archetypes: DeserializeOrEmpty<TeamArchetypeBadgeDto>(r.ArchetypesJson),
            Axes: DeserializeOrEmpty<TeamDnaAxisDto>(r.AxesJson))).ToList();

        return Result.Success<IReadOnlyList<TeamDnaEvolutionPointDto>>(points);
    }

    public async Task<Result<IReadOnlyList<TeamDnaShiftSummaryDto>>> GetBiggestDnaShiftsAsync(
        SportKind sport,
        string? season = null,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);
        var resolvedSeason = string.IsNullOrWhiteSpace(season)
            ? await ResolveLatestSeasonAsync(dbContext, sport, cancellationToken)
            : season.Trim();

        await EnsureSeasonDnaSnapshotsAsync(dbContext, sport, resolvedSeason, cancellationToken);

        var sportCode = sport.ToCode();
        var query = dbContext.TeamDnaSnapshots.AsNoTracking().Where(s => s.Sport == sportCode);
        if (!string.IsNullOrWhiteSpace(resolvedSeason))
            query = query.Where(s => s.Season == resolvedSeason);

        var rows = await query.OrderBy(s => s.SnapshotDate).ToListAsync(cancellationToken);
        var summaries = new List<TeamDnaShiftSummaryDto>();

        foreach (var grp in rows.GroupBy(r => r.TeamAbbreviation))
        {
            var list = grp.ToList();
            if (list.Count == 0) continue;
            var first = list.First();
            var last = list.Last();

            var firstAxes = DeserializeOrEmpty<TeamDnaAxisDto>(first.AxesJson).ToDictionary(a => a.Key);
            var lastAxes = DeserializeOrEmpty<TeamDnaAxisDto>(last.AxesJson);

            double totalDrift = 0;
            double netDrift = 0;
            int comparedCount = 0;
            string biggestKey = "";
            string biggestAxis = "—";
            double biggestDelta = 0;
            string biggestFromVal = "—";
            string biggestToVal = "—";
            int? biggestFromRank = null;
            int? biggestToRank = null;
            bool biggestHigherIsBetter = true;

            foreach (var ax in lastAxes)
            {
                if (!firstAxes.TryGetValue(ax.Key, out var fAx) || !ax.HasData || !fAx.HasData) continue;
                comparedCount++;
                var pctDelta = ax.Percentile - fAx.Percentile;
                totalDrift += Math.Abs(pctDelta);
                netDrift += pctDelta;
                if (Math.Abs(pctDelta) > Math.Abs(biggestDelta))
                {
                    biggestDelta = Math.Round(pctDelta, 0);
                    biggestKey = ax.Key;
                    biggestAxis = ax.Label;
                    biggestFromVal = fAx.FormattedBaseline;
                    biggestToVal = ax.FormattedBaseline;
                    biggestFromRank = fAx.LeagueRank;
                    biggestToRank = ax.LeagueRank;
                    biggestHigherIsBetter = ax.HigherIsBetter;
                }
            }

            var avgAxisDrift = comparedCount > 0 ? Math.Round(totalDrift / comparedCount, 1) : 0;
            var netAxisDrift = comparedCount > 0 ? Math.Round(netDrift / comparedCount, 1) : 0;

            summaries.Add(new TeamDnaShiftSummaryDto(
                TeamAbbreviation: first.TeamAbbreviation,
                TeamFullName: last.TeamFullName,
                FirstDate: first.SnapshotDate,
                LatestDate: last.SnapshotDate,
                SnapshotCount: list.Count,
                TotalDriftScore: Math.Round(totalDrift, 0),
                BiggestAxisLabel: biggestAxis,
                BiggestAxisDelta: biggestDelta,
                FirstTagline: first.SummaryTagline,
                LatestTagline: last.SummaryTagline,
                AvgAxisDrift: avgAxisDrift,
                BiggestAxisKey: biggestKey,
                BiggestAxisFromValue: biggestFromVal,
                BiggestAxisToValue: biggestToVal,
                BiggestAxisFromRank: biggestFromRank,
                BiggestAxisToRank: biggestToRank,
                BiggestAxisHigherIsBetter: biggestHigherIsBetter,
                NetAxisDrift: netAxisDrift));
        }

        return Result.Success<IReadOnlyList<TeamDnaShiftSummaryDto>>(
            summaries.OrderByDescending(s => s.AvgAxisDrift).ThenBy(s => s.TeamAbbreviation).ToList());
    }

    public async Task<int> SyncNearTermPredictionsAsync(
        SportKind sport,
        int horizonDays = 2,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);
        var season = await ResolveLatestSeasonAsync(dbContext, sport, cancellationToken);
        if (string.IsNullOrWhiteSpace(season))
            return 0;

        var nowUtc = DateTimeOffset.UtcNow;
        var todayUtc = DateOnly.FromDateTime(nowUtc.UtcDateTime);
        var startDate = todayUtc.AddDays(-1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var endDate = todayUtc.AddDays(Math.Max(1, horizonDays)).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var todayStr = todayUtc.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        var synced = 0;

        // Remove any legacy post-tipoff retroactive snapshots so the ledger stays strictly pre-game frozen.
        await PruneRetroactiveSnapshotsAsync(dbContext, sport, cancellationToken);

        if (sport == SportKind.Nba)
        {
            var upcoming = await dbContext.ScheduledGames
                .AsNoTracking()
                .Where(g => g.Season == season
                            && g.GameStatus == 1
                            && string.Compare(g.GameDate, startDate) >= 0
                            && string.Compare(g.GameDate, endDate) <= 0)
                .OrderBy(g => g.GameDate)
                .ThenBy(g => g.GameId)
                .ToListAsync(cancellationToken);

            if (upcoming.Count > 0)
            {
                var (rawInputs, dnaByTeam) = await BuildNbaLeagueDnaAsync(dbContext, season, todayStr, cancellationToken);
                foreach (var g in upcoming)
                {
                    var awayAbbr = g.AwayTeamAbbreviation.ToUpperInvariant();
                    var homeAbbr = g.HomeTeamAbbreviation.ToUpperInvariant();
                    if (!rawInputs.TryGetValue(awayAbbr, out var awayRaw) || !rawInputs.TryGetValue(homeAbbr, out var homeRaw)
                        || !dnaByTeam.TryGetValue(awayAbbr, out var awayDna) || !dnaByTeam.TryGetValue(homeAbbr, out var homeDna))
                        continue;

                    var hasStarted = HasGameStarted(g.GameStatus, g.GameTimeUtc, g.GameDate, nowUtc, todayUtc);
                    var clash = TeamDnaEngine.BuildNbaMatchupClash(awayRaw, homeRaw, awayDna, homeDna);
                    await EnsurePredictionSnapshotSavedAsync(
                        dbContext, SportKind.Nba, season, g.GameId, g.GameDate, awayAbbr, homeAbbr,
                        clash, isLocked: hasStarted, cancellationToken);
                    synced++;
                }
            }
        }
        else
        {
            var upcoming = await dbContext.NhlGames
                .AsNoTracking()
                .Where(g => g.Season == season
                            && g.GameStatus == 1
                            && string.Compare(g.GameDate, startDate) >= 0
                            && string.Compare(g.GameDate, endDate) <= 0)
                .OrderBy(g => g.GameDate)
                .ThenBy(g => g.GameId)
                .ToListAsync(cancellationToken);

            if (upcoming.Count > 0)
            {
                var (rawInputs, dnaByTeam) = await BuildNhlLeagueDnaAsync(dbContext, season, todayStr, cancellationToken);
                foreach (var g in upcoming)
                {
                    var awayAbbr = g.AwayTeamAbbreviation.ToUpperInvariant();
                    var homeAbbr = g.HomeTeamAbbreviation.ToUpperInvariant();
                    if (!rawInputs.TryGetValue(awayAbbr, out var awayRaw) || !rawInputs.TryGetValue(homeAbbr, out var homeRaw)
                        || !dnaByTeam.TryGetValue(awayAbbr, out var awayDna) || !dnaByTeam.TryGetValue(homeAbbr, out var homeDna))
                        continue;

                    var hasStarted = HasGameStarted(g.GameStatus, g.GameTimeUtc, g.GameDate, nowUtc, todayUtc);
                    var clash = TeamDnaEngine.BuildNhlMatchupClash(awayRaw, homeRaw, awayDna, homeDna);
                    await EnsurePredictionSnapshotSavedAsync(
                        dbContext, SportKind.Nhl, season, g.GameId, g.GameDate, awayAbbr, homeAbbr,
                        clash, isLocked: hasStarted, cancellationToken);
                    synced++;
                }
            }
        }

        // Reconcile and auto-grade any ungraded snapshots whose final scores are now in the DB.
        var sportCode = sport.ToCode();
        var ungraded = await dbContext.GamePredictionSnapshots
            .Where(s => s.Sport == sportCode && !s.IsGraded)
            .ToListAsync(cancellationToken);
        var newlyGraded = await ReconcilePredictionSnapshotsAsync(dbContext, sport, ungraded, cancellationToken);

        return synced + newlyGraded;
    }

    public async Task<Result<PredictionLedgerSummaryDto>> GetPredictionLedgerAsync(
        SportKind sport,
        string? season = null,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);
        var sportCode = sport.ToCode();
        var baseQuery = dbContext.GamePredictionSnapshots
            .AsNoTracking()
            .Where(s => s.Sport == sportCode);
        if (!string.IsNullOrWhiteSpace(season))
            baseQuery = baseQuery.Where(s => s.Season == season);

        var ungradedRows = await baseQuery
            .Where(s => !s.IsGraded)
            .OrderBy(s => s.GameDate)
            .ThenBy(s => s.GameId)
            .ToListAsync(cancellationToken);

        var allGradedMeta = await baseQuery
            .Where(s => s.IsGraded)
            .Select(s => new { s.Season, s.GameDate, s.PredictionCorrect, s.WasUpset })
            .ToListAsync(cancellationToken);

        var gradedRows = await baseQuery
            .Where(s => s.IsGraded)
            .OrderByDescending(s => s.GameDate)
            .ThenByDescending(s => s.CapturedUtc)
            .Take(100)
            .ToListAsync(cancellationToken);

        var stillUngraded = ungradedRows;
        var combinedRows = stillUngraded
            .Concat(gradedRows)
            .GroupBy(r => r.GameId, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .ToList();

        var ungradedGameIds = stillUngraded
            .Select(r => r.GameId)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var scheduleStateById = new Dictionary<string, (int GameStatus, string? GameTimeUtc)>(StringComparer.OrdinalIgnoreCase);
        if (ungradedGameIds.Count > 0)
        {
            if (sport == SportKind.Nba)
            {
                var schedRows = await dbContext.ScheduledGames
                    .AsNoTracking()
                    .Where(g => ungradedGameIds.Contains(g.GameId))
                    .Select(g => new { g.GameId, g.GameStatus, g.GameTimeUtc })
                    .ToListAsync(cancellationToken);

                foreach (var grp in schedRows.GroupBy(x => x.GameId, StringComparer.OrdinalIgnoreCase))
                {
                    var maxStatus = grp.Max(x => x.GameStatus);
                    var timeUtc = grp.Select(x => x.GameTimeUtc).FirstOrDefault(t => !string.IsNullOrWhiteSpace(t));
                    scheduleStateById[grp.Key] = (maxStatus, timeUtc);
                }
            }
            else
            {
                var nhlRows = await dbContext.NhlGames
                    .AsNoTracking()
                    .Where(g => ungradedGameIds.Contains(g.GameId))
                    .Select(g => new { g.GameId, g.GameStatus, g.GameTimeUtc })
                    .ToListAsync(cancellationToken);

                foreach (var g in nhlRows)
                {
                    scheduleStateById[g.GameId] = (g.GameStatus, g.GameTimeUtc);
                }
            }
        }

        var nowUtc = DateTimeOffset.UtcNow;
        var todayUtc = DateOnly.FromDateTime(nowUtc.UtcDateTime);
        var todayStr = todayUtc.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        var rawItems = combinedRows.Select(r =>
        {
            var hasStarted = r.IsGraded;
            if (!hasStarted)
            {
                if (scheduleStateById.TryGetValue(r.GameId, out var sched))
                {
                    hasStarted = HasGameStarted(sched.GameStatus, sched.GameTimeUtc, r.GameDate, nowUtc, todayUtc);
                }
                else
                {
                    hasStarted = HasGameStarted(1, null, r.GameDate, nowUtc, todayUtc);
                }
            }

            return new PredictionLedgerItemDto(
                GameId: r.GameId,
                GameDate: r.GameDate,
                AwayTeam: r.AwayTeamAbbreviation,
                HomeTeam: r.HomeTeamAbbreviation,
                FavoredTeam: r.FavoredTeamAbbreviation,
                FavoredWinPct: Math.Max(r.HomeWinProbabilityPct, r.AwayWinProbabilityPct),
                VolatilityLabel: r.VolatilityLabel,
                IsGraded: r.IsGraded,
                HasStarted: hasStarted,
                ActualAwayScore: r.ActualAwayScore,
                ActualHomeScore: r.ActualHomeScore,
                PredictionCorrect: r.PredictionCorrect,
                WasUpset: r.WasUpset);
        }).ToList();
        // Pending (started, awaiting final) -> Upcoming (soonest first) -> Graded (most recent first)
        var items = rawItems
            .Where(i => !i.IsGraded && i.HasStarted)
            .OrderByDescending(i => i.GameDate, StringComparer.Ordinal)
            .Concat(rawItems
                .Where(i => !i.IsGraded && !i.HasStarted)
                .OrderBy(i => i.GameDate, StringComparer.Ordinal))
            .Concat(rawItems
                .Where(i => i.IsGraded)
                .OrderByDescending(i => i.GameDate, StringComparer.Ordinal))
            .ToList();

        var resolvedSeason = season
            ?? combinedRows.FirstOrDefault()?.Season
            ?? await ResolveLatestSeasonAsync(dbContext, sport, cancellationToken);

        var ungradedIdSet = ungradedGameIds.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var scheduledLaterCount = 0;
        if (!string.IsNullOrWhiteSpace(resolvedSeason))
        {
            if (sport == SportKind.Nba)
            {
                var futureIds = await dbContext.ScheduledGames
                    .AsNoTracking()
                    .Where(g => g.Season == resolvedSeason
                                && g.GameStatus == 1
                                && string.Compare(g.GameDate, todayStr) >= 0)
                    .Select(g => g.GameId)
                    .Distinct()
                    .ToListAsync(cancellationToken);
                scheduledLaterCount = futureIds.Count(id => !ungradedIdSet.Contains(id));
            }
            else
            {
                var futureIds = await dbContext.NhlGames
                    .AsNoTracking()
                    .Where(g => g.Season == resolvedSeason
                                && g.GameStatus == 1
                                && string.Compare(g.GameDate, todayStr) >= 0)
                    .Select(g => g.GameId)
                    .Distinct()
                    .ToListAsync(cancellationToken);
                scheduledLaterCount = futureIds.Count(id => !ungradedIdSet.Contains(id));
            }
        }

        var seasonGradedMeta = string.IsNullOrWhiteSpace(resolvedSeason)
            ? allGradedMeta
            : allGradedMeta.Where(x => string.Equals(x.Season, resolvedSeason, StringComparison.OrdinalIgnoreCase)).ToList();

        var graded = seasonGradedMeta.Count;
        var correct = seasonGradedMeta.Count(i => i.PredictionCorrect == true);
        var upsets = seasonGradedMeta.Count(i => i.WasUpset == true);
        var acc = graded > 0 ? Math.Round((double)correct / graded * 100.0, 1) : 0.0;

        var (totalCompletedSeasonGames, trackingSinceDate, isPartialCurrentSeason) =
            await ComputeSeasonCoverageAsync(
                dbContext,
                sport,
                resolvedSeason,
                seasonGradedMeta.Select(x => x.GameDate).ToList(),
                cancellationToken);

        return Result.Success(new PredictionLedgerSummaryDto(
            Sport: sport,
            Season: resolvedSeason,
            TotalSnapshots: stillUngraded.Count + graded,
            GradedCount: graded,
            CorrectCount: correct,
            UpsetCount: upsets,
            AccuracyPct: acc,
            Items: items,
            ScheduledLaterCount: scheduledLaterCount,
            TotalCompletedSeasonGames: totalCompletedSeasonGames,
            TrackingSinceDate: trackingSinceDate,
            IsPartialCurrentSeason: isPartialCurrentSeason));
    }

    private static bool HasGameStarted(
        int gameStatus,
        string? gameTimeUtc,
        string gameDate,
        DateTimeOffset nowUtc,
        DateOnly todayUtc)
    {
        if (gameStatus >= 2)
            return true;

        if (!string.IsNullOrWhiteSpace(gameTimeUtc)
            && DateTimeOffset.TryParse(
                gameTimeUtc,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out var startUtc))
        {
            return startUtc <= nowUtc;
        }

        if (DateOnly.TryParseExact(gameDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedDate))
        {
            return parsedDate < todayUtc;
        }

        return false;
    }

    private async Task<int> ReconcilePredictionSnapshotsAsync(
        ChalkboardDbContext dbContext,
        SportKind sport,
        List<GamePredictionSnapshotEntity> snapshots,
        CancellationToken cancellationToken)
    {
        if (snapshots.Count == 0)
            return 0;

        var gameIds = snapshots
            .Select(s => s.GameId)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var gradedCount = 0;

        if (sport == SportKind.Nba)
        {
            var gamesById = await dbContext.Games
                .AsNoTracking()
                .Where(g => gameIds.Contains(g.GameId) && g.AwayScore.HasValue && g.HomeScore.HasValue)
                .ToDictionaryAsync(g => g.GameId, StringComparer.OrdinalIgnoreCase, cancellationToken);

            var schedStatusById = await dbContext.ScheduledGames
                .AsNoTracking()
                .Where(g => gameIds.Contains(g.GameId))
                .GroupBy(g => g.GameId)
                .Select(g => new { GameId = g.Key, GameStatus = g.Max(x => x.GameStatus) })
                .ToDictionaryAsync(x => x.GameId, x => x.GameStatus, StringComparer.OrdinalIgnoreCase, cancellationToken);

            var unmatchedSnapshots = snapshots.Where(s => !gamesById.ContainsKey(s.GameId)).ToList();
            List<GameEntity> fallbackGames = [];
            if (unmatchedSnapshots.Count > 0)
            {
                var candidateDates = unmatchedSnapshots
                    .SelectMany(s => ExpandDateWindow(s.GameDate))
                    .Distinct(StringComparer.Ordinal)
                    .ToList();

                if (candidateDates.Count > 0)
                {
                    fallbackGames = await dbContext.Games
                        .AsNoTracking()
                        .Where(g => candidateDates.Contains(g.GameDate)
                            && g.AwayScore.HasValue
                            && g.HomeScore.HasValue)
                        .ToListAsync(cancellationToken);
                }
            }

            foreach (var snap in snapshots)
            {
                if (!gamesById.TryGetValue(snap.GameId, out var game))
                {
                    var window = ExpandDateWindow(snap.GameDate);
                    game = fallbackGames.FirstOrDefault(g =>
                        window.Contains(g.GameDate, StringComparer.Ordinal)
                        && string.Equals(g.AwayTeamAbbreviation, snap.AwayTeamAbbreviation, StringComparison.OrdinalIgnoreCase)
                        && string.Equals(g.HomeTeamAbbreviation, snap.HomeTeamAbbreviation, StringComparison.OrdinalIgnoreCase));
                    if (game is null)
                        continue;
                }
                else if (schedStatusById.TryGetValue(snap.GameId, out var status) && status != 3)
                {
                    continue;
                }

                var awayScore = game.AwayScore!.Value;
                var homeScore = game.HomeScore!.Value;
                if (ApplyGradeToSnapshot(snap, awayScore, homeScore))
                    gradedCount++;
            }
        }
        else
        {
            var nhlGamesById = await dbContext.NhlGames
                .AsNoTracking()
                .Where(g => gameIds.Contains(g.GameId) && g.AwayScore.HasValue && g.HomeScore.HasValue)
                .ToDictionaryAsync(g => g.GameId, StringComparer.OrdinalIgnoreCase, cancellationToken);

            foreach (var snap in snapshots)
            {
                if (!nhlGamesById.TryGetValue(snap.GameId, out var game))
                    continue;

                var isFinal = game.GameStatus == 3
                    || string.Equals(game.StatusText, "Final", StringComparison.OrdinalIgnoreCase);
                if (!isFinal)
                    continue;

                var awayScore = game.AwayScore!.Value;
                var homeScore = game.HomeScore!.Value;
                if (ApplyGradeToSnapshot(snap, awayScore, homeScore))
                    gradedCount++;
            }
        }

        if (gradedCount > 0)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return gradedCount;
    }

    private async Task PruneRetroactiveSnapshotsAsync(
        ChalkboardDbContext dbContext,
        SportKind sport,
        CancellationToken cancellationToken)
    {
        var sportCode = sport.ToCode();
        var snapshots = await dbContext.GamePredictionSnapshots
            .Where(s => s.Sport == sportCode)
            .ToListAsync(cancellationToken);

        if (snapshots.Count == 0)
            return;

        var gameIds = snapshots
            .Select(s => s.GameId)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var startTimesById = new Dictionary<string, DateTimeOffset>(StringComparer.OrdinalIgnoreCase);
        if (sport == SportKind.Nba)
        {
            var scheds = await dbContext.ScheduledGames
                .AsNoTracking()
                .Where(g => gameIds.Contains(g.GameId) && g.GameTimeUtc != null && g.GameTimeUtc != "")
                .Select(g => new { g.GameId, g.GameTimeUtc })
                .ToListAsync(cancellationToken);

            foreach (var s in scheds)
            {
                if (DateTimeOffset.TryParse(
                        s.GameTimeUtc,
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                        out var parsed))
                {
                    startTimesById[s.GameId] = parsed;
                }
            }
        }
        else
        {
            var nhlGames = await dbContext.NhlGames
                .AsNoTracking()
                .Where(g => gameIds.Contains(g.GameId) && g.GameTimeUtc != null && g.GameTimeUtc != "")
                .Select(g => new { g.GameId, g.GameTimeUtc })
                .ToListAsync(cancellationToken);

            foreach (var g in nhlGames)
            {
                if (DateTimeOffset.TryParse(
                        g.GameTimeUtc,
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                        out var parsed))
                {
                    startTimesById[g.GameId] = parsed;
                }
            }
        }

        var retroactive = new List<GamePredictionSnapshotEntity>();
        foreach (var snap in snapshots)
        {
            var capturedUtc = new DateTimeOffset(DateTime.SpecifyKind(snap.CapturedUtc, DateTimeKind.Utc));
            if (startTimesById.TryGetValue(snap.GameId, out var tipoffUtc))
            {
                if (capturedUtc > tipoffUtc.AddMinutes(15))
                    retroactive.Add(snap);
            }
            else if (DateOnly.TryParseExact(snap.GameDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var gameDate))
            {
                var capturedDate = DateOnly.FromDateTime(capturedUtc.UtcDateTime);
                if (capturedDate > gameDate.AddDays(1))
                    retroactive.Add(snap);
            }
        }

        if (retroactive.Count > 0)
        {
            dbContext.GamePredictionSnapshots.RemoveRange(retroactive);
            await dbContext.SaveChangesAsync(cancellationToken);
        }
    }

    private static List<string> ExpandDateWindow(string gameDate)
    {
        if (DateOnly.TryParseExact(gameDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
        {
            return
            [
                parsed.AddDays(-1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                parsed.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                parsed.AddDays(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            ];
        }

        return string.IsNullOrWhiteSpace(gameDate) ? [] : [gameDate];
    }

    private static bool ApplyGradeToSnapshot(GamePredictionSnapshotEntity snap, int awayScore, int homeScore)
    {
        if (snap.IsGraded && snap.ActualAwayScore == awayScore && snap.ActualHomeScore == homeScore)
            return false;

        var homeWon = homeScore > awayScore;
        var predictedHome = snap.HomeWinProbabilityPct >= 50.0;
        var correct = homeWon == predictedHome;
        var favProb = Math.Max(snap.HomeWinProbabilityPct, snap.AwayWinProbabilityPct);
        var wasUpset = !correct && favProb >= 58.0;

        snap.IsGraded = true;
        snap.ActualAwayScore = awayScore;
        snap.ActualHomeScore = homeScore;
        snap.PredictionCorrect = correct;
        snap.WasUpset = wasUpset;
        snap.GradedUtc = DateTime.UtcNow;
        return true;
    }

    // ─────────────────────────────── NBA ───────────────────────────────

    private async Task<Result<TonightSlateDto>> GetNbaTonightSlateAsync(
        ChalkboardDbContext dbContext,
        string? dateOverride,
        CancellationToken cancellationToken)
    {
        var season = await ResolveLatestNbaSeasonAsync(dbContext, cancellationToken);
        var favAbbr = preferences.DefaultTeamAbbreviation?.ToUpperInvariant();

        var scheduledDates = await dbContext.ScheduledGames
            .AsNoTracking()
            .Where(g => string.IsNullOrEmpty(season) || g.Season == season)
            .Select(g => g.GameDate)
            .Distinct()
            .OrderBy(d => d)
            .ToListAsync(cancellationToken);

        var gameDates = await dbContext.Games
            .AsNoTracking()
            .Where(g => string.IsNullOrEmpty(season) || g.Season == season)
            .Select(g => g.GameDate)
            .Distinct()
            .OrderBy(d => d)
            .ToListAsync(cancellationToken);

        var availableDates = scheduledDates.Concat(gameDates)
            .Where(d => !string.IsNullOrWhiteSpace(d))
            .Distinct(StringComparer.Ordinal)
            .OrderByDescending(d => d, StringComparer.Ordinal)
            .ToList();

        var localToday = GetLocalTodayDateString();
        var selectedDate = ResolveTargetDate(dateOverride, localToday, availableDates, scheduledDates);
        if (string.IsNullOrEmpty(selectedDate))
        {
            return Result.Success(new TonightSlateDto(
                SportKind.Nba, season, DateTime.UtcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                favAbbr, preferences.TonightSlateLayout, availableDates, []));
        }

        var (rawInputs, dnaByTeam) = await BuildNbaLeagueDnaAsync(dbContext, season, selectedDate, cancellationToken);

        var scheduledOnDate = await dbContext.ScheduledGames
            .AsNoTracking()
            .Where(g => g.GameDate == selectedDate && (string.IsNullOrEmpty(season) || g.Season == season))
            .OrderBy(g => g.GameTimeUtc ?? g.GameDate)
            .ThenBy(g => g.GameId)
            .ToListAsync(cancellationToken);

        var concludedOnDate = await dbContext.Games
            .AsNoTracking()
            .Where(g => g.GameDate == selectedDate && (string.IsNullOrEmpty(season) || g.Season == season))
            .ToDictionaryAsync(g => g.GameId, StringComparer.OrdinalIgnoreCase, cancellationToken);

        var items = new List<TonightSlateGameItemDto>();
        var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var s in scheduledOnDate)
        {
            seenIds.Add(s.GameId);
            concludedOnDate.TryGetValue(s.GameId, out var finalGame);
            var isCompleted = s.GameStatus == 3;
            var isLive = s.GameStatus == 2 && !isCompleted;

            var item = await BuildNbaSlateItemAsync(
                dbContext,
                s.GameId, season, s.GameDate, s.GameTimeUtc, s.StatusText, isCompleted, isLive,
                s.AwayTeamAbbreviation, s.HomeTeamAbbreviation,
                finalGame?.AwayScore, finalGame?.HomeScore,
                s.ArenaName, s.Broadcaster, favAbbr, rawInputs, dnaByTeam, cancellationToken);
            if (item is not null) items.Add(item);
        }

        foreach (var g in concludedOnDate.Values.Where(g => !seenIds.Contains(g.GameId)))
        {
            if (string.IsNullOrWhiteSpace(g.AwayTeamAbbreviation) || string.IsNullOrWhiteSpace(g.HomeTeamAbbreviation))
                continue;
            var item = await BuildNbaSlateItemAsync(
                dbContext,
                g.GameId, season, g.GameDate, null, "Final", isCompleted: true, isLive: false,
                g.AwayTeamAbbreviation, g.HomeTeamAbbreviation,
                g.AwayScore, g.HomeScore, null, null, favAbbr, rawInputs, dnaByTeam, cancellationToken);
            if (item is not null) items.Add(item);
        }

        // Always strictly ordered by start time
        var ordered = items
            .OrderBy(i => i.GameTimeUtc ?? "9999-12-31T23:59:59Z", StringComparer.Ordinal)
            .ThenBy(i => i.GameId, StringComparer.Ordinal)
            .ToList();

        return Result.Success(new TonightSlateDto(
            SportKind.Nba, season, selectedDate, favAbbr, preferences.TonightSlateLayout, availableDates, ordered));
    }

    private async Task<Result<UnifiedGameDetailDto>> GetNbaUnifiedGameAsync(
        ChalkboardDbContext dbContext,
        string gameId,
        CancellationToken cancellationToken)
    {
        var sched = await dbContext.ScheduledGames.AsNoTracking().FirstOrDefaultAsync(g => g.GameId == gameId, cancellationToken);
        var game = await dbContext.Games.AsNoTracking().FirstOrDefaultAsync(g => g.GameId == gameId, cancellationToken);

        if (sched is null && game is null)
            return Result.Failure<UnifiedGameDetailDto>(Error.NotFound("Game.NotFound", $"NBA game '{gameId}' not found."));

        var season = sched?.Season ?? game?.Season ?? await ResolveLatestNbaSeasonAsync(dbContext, cancellationToken);
        var gameDate = sched?.GameDate ?? game?.GameDate ?? DateTime.UtcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var awayAbbr = (sched?.AwayTeamAbbreviation ?? game?.AwayTeamAbbreviation ?? string.Empty).ToUpperInvariant();
        var homeAbbr = (sched?.HomeTeamAbbreviation ?? game?.HomeTeamAbbreviation ?? string.Empty).ToUpperInvariant();

        var (rawInputs, dnaByTeam) = await BuildNbaLeagueDnaAsync(dbContext, season, gameDate, cancellationToken);
        if (!rawInputs.TryGetValue(awayAbbr, out var awayRaw) || !rawInputs.TryGetValue(homeAbbr, out var homeRaw)
            || !dnaByTeam.TryGetValue(awayAbbr, out var awayDna) || !dnaByTeam.TryGetValue(homeAbbr, out var homeDna))
        {
            return Result.Failure<UnifiedGameDetailDto>(Error.NotFound("Game.TeamsNotFound", $"Team DNA not available for {awayAbbr} @ {homeAbbr}."));
        }

        var clash = TeamDnaEngine.BuildNbaMatchupClash(awayRaw, homeRaw, awayDna, homeDna);
        var isCompleted = sched is not null
            ? sched.GameStatus == 3
            : (game?.HomeScore.HasValue == true && game?.AwayScore.HasValue == true);
        var isLive = sched?.GameStatus == 2 && !isCompleted;

        PostGameAutopsyDto? autopsy = null;
        if (isCompleted && game?.AwayScore is not null && game.HomeScore is not null)
        {
            autopsy = await BuildAndGradeNbaAutopsyAsync(dbContext, gameId, gameDate, awayAbbr, homeAbbr, game.AwayScore.Value, game.HomeScore.Value, awayRaw, homeRaw, clash, cancellationToken);
        }

        var confRanks = ComputeNbaConferenceRanks(rawInputs.Values);
        confRanks.TryGetValue(awayAbbr, out var awayRank);
        confRanks.TryGetValue(homeAbbr, out var homeRank);
        var modelAccuracy = await GetSeasonModelAccuracyAsync(dbContext, SportKind.Nba, season, cancellationToken);

        return Result.Success(new UnifiedGameDetailDto(
            GameId: gameId,
            Sport: SportKind.Nba,
            Season: season,
            GameDate: gameDate,
            GameTimeUtc: sched?.GameTimeUtc,
            StatusText: isCompleted ? "Final" : (sched?.StatusText ?? "Scheduled"),
            IsCompleted: isCompleted,
            IsLive: isLive,
            AwayTeam: awayAbbr,
            AwayFullName: awayRaw.TeamFullName,
            AwayRecord: $"{awayRaw.Wins}-{awayRaw.Losses}",
            AwayScore: game?.AwayScore,
            AwayIsBackToBack: awayRaw.IsBackToBack,
            AwayRestDays: awayRaw.RestDays,
            AwayInjuries: awayRaw.Injuries,
            HomeTeam: homeAbbr,
            HomeFullName: homeRaw.TeamFullName,
            HomeRecord: $"{homeRaw.Wins}-{homeRaw.Losses}",
            HomeScore: game?.HomeScore,
            HomeIsBackToBack: homeRaw.IsBackToBack,
            HomeRestDays: homeRaw.RestDays,
            HomeInjuries: homeRaw.Injuries,
            ArenaName: sched?.ArenaName,
            Broadcaster: sched?.Broadcaster,
            Clash: clash,
            Autopsy: autopsy,
            AwayConferenceRank: awayRank,
            HomeConferenceRank: homeRank,
            HighlightVideoUrl: game?.HighlightVideoUrl,
            HighlightVideoTitle: game?.HighlightVideoTitle,
            ModelAccuracy: modelAccuracy));
    }

    private async Task<TonightSlateGameItemDto?> BuildNbaSlateItemAsync(
        ChalkboardDbContext dbContext,
        string gameId, string season, string gameDate, string? gameTimeUtc, string statusText,
        bool isCompleted, bool isLive, string awayAbbr, string homeAbbr,
        int? awayScore, int? homeScore, string? arenaName, string? broadcaster, string? favAbbr,
        Dictionary<string, NbaTeamDnaRawInput> rawInputs,
        Dictionary<string, TeamDnaProfileDto> dnaByTeam,
        CancellationToken cancellationToken)
    {
        awayAbbr = awayAbbr.ToUpperInvariant();
        homeAbbr = homeAbbr.ToUpperInvariant();
        if (!rawInputs.TryGetValue(awayAbbr, out var awayRaw) || !rawInputs.TryGetValue(homeAbbr, out var homeRaw)
            || !dnaByTeam.TryGetValue(awayAbbr, out var awayDna) || !dnaByTeam.TryGetValue(homeAbbr, out var homeDna))
            return null;

        var clash = TeamDnaEngine.BuildNbaMatchupClash(awayRaw, homeRaw, awayDna, homeDna);

        PostGameAutopsyDto? autopsy = null;
        if (isCompleted && awayScore.HasValue && homeScore.HasValue)
        {
            autopsy = await BuildAndGradeNbaAutopsyAsync(dbContext, gameId, gameDate, awayAbbr, homeAbbr, awayScore.Value, homeScore.Value, awayRaw, homeRaw, clash, cancellationToken);
        }

        var confRanks = ComputeNbaConferenceRanks(rawInputs.Values);
        confRanks.TryGetValue(awayAbbr, out var awayRank);
        confRanks.TryGetValue(homeAbbr, out var homeRank);

        return new TonightSlateGameItemDto(
            GameId: gameId,
            Sport: SportKind.Nba,
            Season: season,
            GameDate: gameDate,
            GameTimeUtc: gameTimeUtc,
            StatusText: isCompleted ? "Final" : statusText,
            IsCompleted: isCompleted,
            IsLive: isLive,
            AwayTeam: awayAbbr,
            AwayFullName: awayRaw.TeamFullName,
            AwayRecord: $"{awayRaw.Wins}-{awayRaw.Losses}",
            AwayScore: awayScore,
            AwayIsBackToBack: awayRaw.IsBackToBack,
            AwayInjuryCount: awayRaw.Injuries.Count,
            HomeTeam: homeAbbr,
            HomeFullName: homeRaw.TeamFullName,
            HomeRecord: $"{homeRaw.Wins}-{homeRaw.Losses}",
            HomeScore: homeScore,
            HomeIsBackToBack: homeRaw.IsBackToBack,
            HomeInjuryCount: homeRaw.Injuries.Count,
            ArenaName: arenaName,
            Broadcaster: broadcaster,
            InvolvesFavoriteTeam: !string.IsNullOrWhiteSpace(favAbbr)
                                  && (string.Equals(awayAbbr, favAbbr, StringComparison.OrdinalIgnoreCase)
                                      || string.Equals(homeAbbr, favAbbr, StringComparison.OrdinalIgnoreCase)),
            Clash: clash,
            Autopsy: autopsy,
            AwayConferenceRank: awayRank,
            HomeConferenceRank: homeRank);
    }

    private async Task<(Dictionary<string, NbaTeamDnaRawInput> Raw, Dictionary<string, TeamDnaProfileDto> Dna)> BuildNbaLeagueDnaAsync(
        ChalkboardDbContext dbContext,
        string season,
        string targetDate,
        CancellationToken cancellationToken)
    {
        var teams = await dbContext.Teams.AsNoTracking().ToListAsync(cancellationToken);
        var dnaRows = await dbContext.NbaTeamDnaStats
            .AsNoTracking()
            .Where(x => string.IsNullOrEmpty(season) || x.Season == season)
            .ToListAsync(cancellationToken);
        var dnaRowByAbbr = dnaRows.GroupBy(x => x.TeamAbbreviation.ToUpperInvariant()).ToDictionary(g => g.Key, g => g.First());

        var logs = await dbContext.PlayerGameLogs
            .AsNoTracking()
            .Where(l => string.IsNullOrEmpty(season) || l.Season == season)
            .ToListAsync(cancellationToken);

        var injuries = await dbContext.PlayerInjuries
            .AsNoTracking()
            .Where(i => string.IsNullOrEmpty(season) || i.Season == season || string.IsNullOrEmpty(i.Season))
            .ToListAsync(cancellationToken);

        var playerStats = await dbContext.PlayerSeasonStats
            .AsNoTracking()
            .Where(p => string.IsNullOrEmpty(season) || p.Season == season)
            .ToListAsync(cancellationToken);

        var statsByName = playerStats
            .GroupBy(p => p.PlayerName.Trim().ToLowerInvariant())
            .ToDictionary(g => g.Key, g => g.First());

        // Aggregate per-game team totals from logs for L10, rest/B2B, std dev, and fallback stats
        var teamGames = logs
            .GroupBy(l => (Team: l.TeamAbbreviation.ToUpperInvariant(), l.GameId, l.GameDate))
            .Select(g => new
            {
                g.Key.Team,
                g.Key.GameId,
                g.Key.GameDate,
                Won = g.Any(x => string.Equals(x.WinLoss, "W", StringComparison.OrdinalIgnoreCase)),
                Pts = g.Sum(x => x.Pts),
                Fgm = g.Sum(x => x.Fgm),
                Fga = g.Sum(x => x.Fga),
                Fg3m = g.Sum(x => x.Fg3m),
                Fg3a = g.Sum(x => x.Fg3a),
                Fta = g.Sum(x => x.Fta),
                Oreb = g.Sum(x => x.Oreb),
                Dreb = g.Sum(x => x.Dreb),
                Ast = g.Sum(x => x.Ast),
                Tov = g.Sum(x => x.Tov),
                PlusMinus = g.Sum(x => x.PlusMinus) / 5.0
            })
            .ToList();

        var gamesByTeam = teamGames
            .GroupBy(x => x.Team)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.GameDate).ToList());

        var gamesById = teamGames
            .GroupBy(x => x.GameId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

        var targetDt = DateOnly.TryParse(targetDate, out var parsedDt) ? parsedDt : DateOnly.FromDateTime(DateTime.UtcNow);
        var rawList = new List<NbaTeamDnaRawInput>();

        foreach (var t in teams)
        {
            var abbr = t.Abbreviation.ToUpperInvariant();
            dnaRowByAbbr.TryGetValue(abbr, out var stat);
            gamesByTeam.TryGetValue(abbr, out var tGames);
            tGames ??= [];

            var gp = stat?.GamesPlayed > 0 ? stat.GamesPlayed : tGames.Count;
            var wins = stat?.GamesPlayed > 0 ? stat.Wins : tGames.Count(g => g.Won);
            var losses = stat?.GamesPlayed > 0 ? stat.Losses : Math.Max(0, gp - wins);

            var l10 = tGames.Take(10).ToList();
            var l10Wins = l10.Count(g => g.Won);
            var l10Losses = l10.Count - l10Wins;
            var l10Diff = l10.Count > 0 ? l10.Average(g => g.PlusMinus) : (stat?.NetRating ?? 0.0);

            // Margin standard deviation for volatility
            var margins = tGames.Select(g => g.PlusMinus).ToList();
            var stdDev = margins.Count >= 4 ? StdDev(margins) : 12.0;

            // Rest days & B2B relative to targetDate
            int? restDays = null;
            bool isB2b = false;
            var prevGame = tGames.FirstOrDefault(g => string.Compare(g.GameDate, targetDate, StringComparison.Ordinal) < 0);
            if (prevGame is not null && DateOnly.TryParse(prevGame.GameDate, out var prevDt))
            {
                restDays = targetDt.DayNumber - prevDt.DayNumber;
                isB2b = restDays == 1;
            }

            // Active injuries with role stats
            var teamInj = injuries
                .Where(i => string.Equals(i.TeamAbbreviation, abbr, StringComparison.OrdinalIgnoreCase))
                .Select(i =>
                {
                    statsByName.TryGetValue(i.PlayerName.Trim().ToLowerInvariant(), out var ps);
                    var missProb = GamePrepPredictionEngine.GetMissProbability(i.Status);
                    var impact = GamePrepPredictionEngine.EstimatePlayerInjuryImpact(i.Status, ps?.MinutesPerGame, ps?.Pts, ps?.Pie);
                    return new TeamDnaInputInjury(
                        i.PlayerName, i.Status, missProb, impact,
                        ps?.Pts, ps?.Fg3a, ps?.Blk, ps?.Ast, ps?.Reb);
                })
                .ToList();

            // Compute real fallback metrics from team + opponent game logs when team_dna.json isn't scraped yet
            var totalFga = tGames.Sum(g => g.Fga);
            var totalFta = tGames.Sum(g => g.Fta);
            var totalTov = tGames.Sum(g => g.Tov);
            var totalOreb = tGames.Sum(g => g.Oreb);
            var totalDreb = tGames.Sum(g => g.Dreb);
            var totalPoss = tGames.Count > 0
                ? tGames.Sum(g => g.Fga + 0.44 * g.Fta - g.Oreb + g.Tov)
                : 0.0;

            var fallbackPace = tGames.Count > 0 ? totalPoss / tGames.Count : 99.0;
            var fallbackEfg = totalFga > 0 ? (tGames.Sum(g => g.Fgm) + 0.5 * tGames.Sum(g => g.Fg3m)) / totalFga * 100.0 : 54.0;
            var fallback3aRate = totalFga > 0 ? (double)tGames.Sum(g => g.Fg3a) / totalFga * 100.0 : 38.0;
            var totalFg3a = tGames.Sum(g => g.Fg3a);
            var fallback3Pct = totalFg3a > 0 ? (double)tGames.Sum(g => g.Fg3m) / totalFg3a * 100.0 : 36.0;
            var fallbackFtRate = totalFga > 0 ? (double)totalFta / totalFga * 100.0 : 25.0;
            var fallbackAstPct = tGames.Sum(g => g.Fgm) > 0 ? (double)tGames.Sum(g => g.Ast) / tGames.Sum(g => g.Fgm) * 100.0 : 62.0;
            var fallbackTovPct = totalPoss > 0 ? totalTov / totalPoss * 100.0 : 13.5;
            var fallbackNet = tGames.Count > 0 ? tGames.Average(g => g.PlusMinus) : 0.0;

            // Match opponent box-score totals by GameId for real defensive fallback stats
            var oppGames = tGames
                .Select(g => gamesById.TryGetValue(g.GameId, out var pair)
                    ? pair.FirstOrDefault(x => !string.Equals(x.Team, abbr, StringComparison.OrdinalIgnoreCase))
                    : null)
                .Where(x => x is not null)
                .ToList();

            var oppFga = oppGames.Sum(x => x!.Fga);
            var oppFg3a = oppGames.Sum(x => x!.Fg3a);
            var oppDreb = oppGames.Sum(x => x!.Dreb);
            var oppOreb = oppGames.Sum(x => x!.Oreb);
            var fallbackOrebPct = (totalOreb + oppDreb) > 0 ? (double)totalOreb / (totalOreb + oppDreb) * 100.0 : 28.0;
            var fallbackDrebPct = (totalDreb + oppOreb) > 0 ? (double)totalDreb / (totalDreb + oppOreb) * 100.0 : 72.0;
            var fallbackOppEfg = oppFga > 0 ? (oppGames.Sum(x => x!.Fgm) + 0.5 * oppGames.Sum(x => x!.Fg3m)) / oppFga * 100.0 : 54.0;
            var fallbackOpp3aRate = oppFga > 0 ? (double)oppFg3a / oppFga * 100.0 : 38.0;
            var fallbackOpp3Pct = oppFg3a > 0 ? (double)oppGames.Sum(x => x!.Fg3m) / oppFg3a * 100.0 : 36.0;
            var fallbackOppFtRate = oppFga > 0 ? (double)oppGames.Sum(x => x!.Fta) / oppFga * 100.0 : 25.0;
            var fallbackOppTovPg = oppGames.Count > 0 ? (double)oppGames.Sum(x => x!.Tov) / oppGames.Count : 14.0;

            rawList.Add(new NbaTeamDnaRawInput(
                TeamAbbreviation: abbr,
                TeamFullName: t.FullName,
                GamesPlayed: gp,
                Wins: wins,
                Losses: losses,
                OffRating: stat?.OffRating ?? (113.5 + fallbackNet * 0.5),
                DefRating: stat?.DefRating ?? (113.5 - fallbackNet * 0.5),
                NetRating: stat?.NetRating ?? fallbackNet,
                Pace: stat?.Pace ?? fallbackPace,
                EfgPct: stat?.EfgPct ?? fallbackEfg,
                Fg3aRatePct: stat?.Fg3aRatePct ?? fallback3aRate,
                Fg3Pct: stat?.Fg3Pct ?? fallback3Pct,
                FtRatePct: stat?.FtRatePct ?? fallbackFtRate,
                OrebPct: stat?.OrebPct ?? fallbackOrebPct,
                DrebPct: stat?.DrebPct ?? fallbackDrebPct,
                TovPct: stat?.TovPct ?? fallbackTovPct,
                AstPct: stat?.AstPct ?? fallbackAstPct,
                OppEfgPct: stat?.OppEfgPct ?? fallbackOppEfg,
                OppFg3aRatePct: stat?.OppFg3aRatePct ?? fallbackOpp3aRate,
                OppFg3Pct: stat?.OppFg3Pct ?? fallbackOpp3Pct,
                OppFtRatePct: stat?.OppFtRatePct ?? fallbackOppFtRate,
                OppTovPerGame: stat?.OppTovPerGame ?? fallbackOppTovPg,
                OffRimFreqPct: stat?.OffRimFreqPct,
                OffRimFgPct: stat?.OffRimFgPct,
                OppRimFreqPct: stat?.OppRimFreqPct,
                OppRimFgPct: stat?.OppRimFgPct,
                Last10PointDiff: l10Diff,
                Last10Wins: l10Wins,
                Last10Losses: l10Losses,
                MarginStdDev: stdDev,
                RestDays: restDays,
                IsBackToBack: isB2b,
                Injuries: teamInj));
        }

        var dnaByTeam = TeamDnaEngine.BuildNbaLeagueDna(season, targetDate, rawList);

        return (rawList.ToDictionary(r => r.TeamAbbreviation, StringComparer.OrdinalIgnoreCase), dnaByTeam);
    }

    private async Task<PostGameAutopsyDto> BuildAndGradeNbaAutopsyAsync(
        ChalkboardDbContext dbContext,
        string gameId, string gameDate, string awayAbbr, string homeAbbr,
        int awayScore, int homeScore, NbaTeamDnaRawInput awayRaw, NbaTeamDnaRawInput homeRaw,
        MatchupDnaClashDto fallbackClash,
        CancellationToken cancellationToken)
    {
        var snap = await dbContext.GamePredictionSnapshots
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Sport == "NBA" && s.GameId == gameId, cancellationToken);

        var prediction = snap is not null
            ? DeserializeOrDefault(snap.PredictionJson, fallbackClash.Prediction)
            : fallbackClash.Prediction;
        var keys = snap is not null
            ? DeserializeOrEmpty<GameKeyConditionDto>(snap.KeysJson)
            : fallbackClash.AwayKeys.Concat(fallbackClash.HomeKeys).ToList();

        // Pull actual game box-score metrics from PlayerGameLogs
        var gameLogs = await dbContext.PlayerGameLogs
            .AsNoTracking()
            .Where(l => l.GameId == gameId)
            .ToListAsync(cancellationToken);

        var awayLogs = gameLogs.Where(l => string.Equals(l.TeamAbbreviation, awayAbbr, StringComparison.OrdinalIgnoreCase)).ToList();
        var homeLogs = gameLogs.Where(l => string.Equals(l.TeamAbbreviation, homeAbbr, StringComparison.OrdinalIgnoreCase)).ToList();

        static double? SafeEfg(List<PlayerGameLogEntity> ls)
        {
            var fga = ls.Sum(x => x.Fga);
            return fga > 0 ? Math.Round((ls.Sum(x => x.Fgm) + 0.5 * ls.Sum(x => x.Fg3m)) / fga * 100.0, 1) : null;
        }
        static double? Safe3Pct(List<PlayerGameLogEntity> ls)
        {
            var a = ls.Sum(x => x.Fg3a);
            return a > 0 ? Math.Round((double)ls.Sum(x => x.Fg3m) / a * 100.0, 1) : null;
        }
        static double? Safe3aRate(List<PlayerGameLogEntity> ls)
        {
            var fga = ls.Sum(x => x.Fga);
            return fga > 0 ? Math.Round((double)ls.Sum(x => x.Fg3a) / fga * 100.0, 1) : null;
        }

        var actual = new PostGameActualMetrics(
            AwayScore: awayScore,
            HomeScore: homeScore,
            AwayFg3Pct: Safe3Pct(awayLogs),
            HomeFg3Pct: Safe3Pct(homeLogs),
            AwayFg3aRatePct: Safe3aRate(awayLogs),
            HomeFg3aRatePct: Safe3aRate(homeLogs),
            AwayEfgPct: SafeEfg(awayLogs),
            HomeEfgPct: SafeEfg(homeLogs),
            AwayOreb: awayLogs.Count > 0 ? awayLogs.Sum(x => x.Oreb) : null,
            HomeOreb: homeLogs.Count > 0 ? homeLogs.Sum(x => x.Oreb) : null,
            AwayTov: awayLogs.Count > 0 ? awayLogs.Sum(x => x.Tov) : null,
            HomeTov: homeLogs.Count > 0 ? homeLogs.Sum(x => x.Tov) : null);

        static string FormatExpectedTov(NbaTeamDnaRawInput team, NbaTeamDnaRawInput opp)
        {
            var ownTov = team.TovPct > 0 && team.Pace > 0 ? (team.TovPct / 100.0) * team.Pace : 0.0;
            var oppForced = opp.OppTovPerGame > 0 ? opp.OppTovPerGame : 0.0;
            if (ownTov > 0 && oppForced > 0)
                return $"{(ownTov + oppForced) / 2.0:0.0}";
            if (ownTov > 0)
                return $"{ownTov:0.0}";
            if (oppForced > 0)
                return $"{oppForced:0.0}";
            return "—";
        }

        var comparisons = new List<TeamDnaAxisComparisonDto>();
        if (actual.AwayFg3Pct.HasValue && actual.HomeFg3Pct.HasValue)
        {
            var awayExp3 = fallbackClash.AwayDna.Axes.FirstOrDefault(a => a.Key == "three_acc")?.FormattedActive ?? "—";
            var homeExp3 = fallbackClash.HomeDna.Axes.FirstOrDefault(a => a.Key == "three_acc")?.FormattedActive ?? "—";
            comparisons.Add(new("3PT%", awayExp3, $"{actual.AwayFg3Pct:0.0}%", homeExp3, $"{actual.HomeFg3Pct:0.0}%",
                actual.HomeFg3Pct >= actual.AwayFg3Pct ? $"{homeAbbr} edge" : $"{awayAbbr} edge"));
        }
        if (actual.AwayEfgPct.HasValue && actual.HomeEfgPct.HasValue)
        {
            var awayExpEfg = awayRaw.EfgPct > 0 ? $"{awayRaw.EfgPct:0.0}%" : "—";
            var homeExpEfg = homeRaw.EfgPct > 0 ? $"{homeRaw.EfgPct:0.0}%" : "—";
            comparisons.Add(new("eFG%", awayExpEfg, $"{actual.AwayEfgPct:0.0}%", homeExpEfg, $"{actual.HomeEfgPct:0.0}%",
                actual.HomeEfgPct >= actual.AwayEfgPct ? $"{homeAbbr} edge" : $"{awayAbbr} edge"));
        }
        if (actual.AwayTov.HasValue && actual.HomeTov.HasValue)
        {
            var awayExpTov = FormatExpectedTov(awayRaw, homeRaw);
            var homeExpTov = FormatExpectedTov(homeRaw, awayRaw);
            comparisons.Add(new("Turnovers", awayExpTov, $"{actual.AwayTov:0}", homeExpTov, $"{actual.HomeTov:0}",
                actual.HomeTov <= actual.AwayTov ? $"{homeAbbr} cleaner" : $"{awayAbbr} cleaner"));
        }
        if (actual.AwayFg3aRatePct.HasValue && actual.HomeFg3aRatePct.HasValue)
        {
            var awayExp3a = fallbackClash.AwayDna.Axes.FirstOrDefault(a => a.Key == "three_vol")?.FormattedActive ?? "—";
            var homeExp3a = fallbackClash.HomeDna.Axes.FirstOrDefault(a => a.Key == "three_vol")?.FormattedActive ?? "—";
            comparisons.Add(new("3PA Rate", awayExp3a, $"{actual.AwayFg3aRatePct:0.0}%", homeExp3a, $"{actual.HomeFg3aRatePct:0.0}%",
                actual.HomeFg3aRatePct >= actual.AwayFg3aRatePct ? $"{homeAbbr} volume" : $"{awayAbbr} volume"));
        }

        var autopsy = TeamDnaEngine.BuildAutopsy(
            gameId, SportKind.Nba, gameDate, awayAbbr, homeAbbr, prediction, keys, actual,
            hadPreGameSnapshot: snap is not null, snapshotCapturedUtc: snap?.CapturedUtc, comparisons);

        return autopsy;
    }

    // ─────────────────────────────── NHL ───────────────────────────────

    private async Task<Result<TonightSlateDto>> GetNhlTonightSlateAsync(
        ChalkboardDbContext dbContext,
        string? dateOverride,
        CancellationToken cancellationToken)
    {
        var season = await ResolveLatestNhlSeasonAsync(dbContext, cancellationToken);
        var favAbbr = preferences.DefaultNhlTeamAbbreviation?.ToUpperInvariant();

        var availableDates = await dbContext.NhlGames
            .AsNoTracking()
            .Where(g => string.IsNullOrEmpty(season) || g.Season == season)
            .Select(g => g.GameDate)
            .Distinct()
            .OrderByDescending(d => d)
            .ToListAsync(cancellationToken);

        var upcomingDates = await dbContext.NhlGames
            .AsNoTracking()
            .Where(g => g.GameStatus != 3 && (string.IsNullOrEmpty(season) || g.Season == season))
            .Select(g => g.GameDate)
            .Distinct()
            .OrderBy(d => d)
            .ToListAsync(cancellationToken);

        var localToday = GetLocalTodayDateString();
        var selectedDate = ResolveTargetDate(dateOverride, localToday, availableDates, upcomingDates);
        if (string.IsNullOrEmpty(selectedDate))
        {
            return Result.Success(new TonightSlateDto(
                SportKind.Nhl, season, DateTime.UtcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                favAbbr, preferences.TonightSlateLayout, availableDates, []));
        }

        var (rawInputs, dnaByTeam) = await BuildNhlLeagueDnaAsync(dbContext, season, selectedDate, cancellationToken);

        var gamesOnDate = await dbContext.NhlGames
            .AsNoTracking()
            .Where(g => g.GameDate == selectedDate && (string.IsNullOrEmpty(season) || g.Season == season))
            .OrderBy(g => g.GameTimeUtc ?? g.GameDate)
            .ThenBy(g => g.GameId)
            .ToListAsync(cancellationToken);

        var nhlTeamsByAbbr = await dbContext.NhlTeams
            .AsNoTracking()
            .ToDictionaryAsync(t => t.Abbreviation.ToUpperInvariant(), StringComparer.OrdinalIgnoreCase, cancellationToken);

        var items = new List<TonightSlateGameItemDto>();
        foreach (var g in gamesOnDate)
        {
            var awayAbbr = g.AwayTeamAbbreviation.ToUpperInvariant();
            var homeAbbr = g.HomeTeamAbbreviation.ToUpperInvariant();
            if (!rawInputs.TryGetValue(awayAbbr, out var awayRaw) || !rawInputs.TryGetValue(homeAbbr, out var homeRaw)
                || !dnaByTeam.TryGetValue(awayAbbr, out var awayDna) || !dnaByTeam.TryGetValue(homeAbbr, out var homeDna))
                continue;

            var isCompleted = g.GameStatus == 3 || (g.AwayScore.HasValue && g.HomeScore.HasValue && string.Equals(g.StatusText, "Final", StringComparison.OrdinalIgnoreCase));
            var isLive = g.GameStatus == 2 && !isCompleted;
            var clash = TeamDnaEngine.BuildNhlMatchupClash(awayRaw, homeRaw, awayDna, homeDna);

            PostGameAutopsyDto? autopsy = null;
            if (isCompleted && g.AwayScore.HasValue && g.HomeScore.HasValue)
            {
                autopsy = await BuildAndGradeNhlAutopsyAsync(dbContext, g, clash, cancellationToken);
            }

            nhlTeamsByAbbr.TryGetValue(awayAbbr, out var awayEnt);
            nhlTeamsByAbbr.TryGetValue(homeAbbr, out var homeEnt);

            items.Add(new TonightSlateGameItemDto(
                GameId: g.GameId,
                Sport: SportKind.Nhl,
                Season: season,
                GameDate: g.GameDate,
                GameTimeUtc: g.GameTimeUtc,
                StatusText: isCompleted ? "Final" : (isLive ? "Live" : g.StatusText),
                IsCompleted: isCompleted,
                IsLive: isLive,
                AwayTeam: awayAbbr,
                AwayFullName: awayRaw.TeamFullName,
                AwayRecord: $"{awayRaw.Wins}-{awayRaw.Losses}-{awayRaw.OtLosses}",
                AwayScore: g.AwayScore,
                AwayIsBackToBack: awayRaw.IsBackToBack,
                AwayInjuryCount: awayRaw.Injuries.Count,
                HomeTeam: homeAbbr,
                HomeFullName: homeRaw.TeamFullName,
                HomeRecord: $"{homeRaw.Wins}-{homeRaw.Losses}-{homeRaw.OtLosses}",
                HomeScore: g.HomeScore,
                HomeIsBackToBack: homeRaw.IsBackToBack,
                HomeInjuryCount: homeRaw.Injuries.Count,
                ArenaName: g.ArenaName,
                Broadcaster: g.Broadcaster,
                InvolvesFavoriteTeam: string.Equals(awayAbbr, favAbbr, StringComparison.OrdinalIgnoreCase)
                                      || string.Equals(homeAbbr, favAbbr, StringComparison.OrdinalIgnoreCase),
                Clash: clash,
                Autopsy: autopsy,
                AwayConferenceRank: awayEnt?.ConferenceRank ?? 0,
                HomeConferenceRank: homeEnt?.ConferenceRank ?? 0));
        }

        return Result.Success(new TonightSlateDto(
            SportKind.Nhl, season, selectedDate, favAbbr, preferences.TonightSlateLayout, availableDates, items));
    }

    private async Task<Result<UnifiedGameDetailDto>> GetNhlUnifiedGameAsync(
        ChalkboardDbContext dbContext,
        string gameId,
        CancellationToken cancellationToken)
    {
        var g = await dbContext.NhlGames.AsNoTracking().FirstOrDefaultAsync(x => x.GameId == gameId, cancellationToken);
        if (g is null)
            return Result.Failure<UnifiedGameDetailDto>(Error.NotFound("Game.NotFound", $"NHL game '{gameId}' not found."));

        var season = g.Season;
        var awayAbbr = g.AwayTeamAbbreviation.ToUpperInvariant();
        var homeAbbr = g.HomeTeamAbbreviation.ToUpperInvariant();
        var (rawInputs, dnaByTeam) = await BuildNhlLeagueDnaAsync(dbContext, season, g.GameDate, cancellationToken);

        if (!rawInputs.TryGetValue(awayAbbr, out var awayRaw) || !rawInputs.TryGetValue(homeAbbr, out var homeRaw)
            || !dnaByTeam.TryGetValue(awayAbbr, out var awayDna) || !dnaByTeam.TryGetValue(homeAbbr, out var homeDna))
            return Result.Failure<UnifiedGameDetailDto>(Error.NotFound("Game.TeamsNotFound", $"NHL Team DNA not available for {awayAbbr} @ {homeAbbr}."));

        var isCompleted = g.GameStatus == 3 || (g.AwayScore.HasValue && g.HomeScore.HasValue && string.Equals(g.StatusText, "Final", StringComparison.OrdinalIgnoreCase));
        var isLive = g.GameStatus == 2 && !isCompleted;
        var clash = TeamDnaEngine.BuildNhlMatchupClash(awayRaw, homeRaw, awayDna, homeDna);

        PostGameAutopsyDto? autopsy = null;
        if (isCompleted && g.AwayScore.HasValue && g.HomeScore.HasValue)
        {
            autopsy = await BuildAndGradeNhlAutopsyAsync(dbContext, g, clash, cancellationToken);
        }

        var nhlAway = await dbContext.NhlTeams.AsNoTracking().FirstOrDefaultAsync(t => t.Abbreviation == awayAbbr, cancellationToken);
        var nhlHome = await dbContext.NhlTeams.AsNoTracking().FirstOrDefaultAsync(t => t.Abbreviation == homeAbbr, cancellationToken);
        var modelAccuracy = await GetSeasonModelAccuracyAsync(dbContext, SportKind.Nhl, season, cancellationToken);

        return Result.Success(new UnifiedGameDetailDto(
            GameId: g.GameId,
            Sport: SportKind.Nhl,
            Season: season,
            GameDate: g.GameDate,
            GameTimeUtc: g.GameTimeUtc,
            StatusText: isCompleted ? "Final" : (isLive ? "Live" : g.StatusText),
            IsCompleted: isCompleted,
            IsLive: isLive,
            AwayTeam: awayAbbr,
            AwayFullName: awayRaw.TeamFullName,
            AwayRecord: $"{awayRaw.Wins}-{awayRaw.Losses}-{awayRaw.OtLosses}",
            AwayScore: g.AwayScore,
            AwayIsBackToBack: awayRaw.IsBackToBack,
            AwayRestDays: awayRaw.RestDays,
            AwayInjuries: awayRaw.Injuries,
            HomeTeam: homeAbbr,
            HomeFullName: homeRaw.TeamFullName,
            HomeRecord: $"{homeRaw.Wins}-{homeRaw.Losses}-{homeRaw.OtLosses}",
            HomeScore: g.HomeScore,
            HomeIsBackToBack: homeRaw.IsBackToBack,
            HomeRestDays: homeRaw.RestDays,
            HomeInjuries: homeRaw.Injuries,
            ArenaName: g.ArenaName,
            Broadcaster: g.Broadcaster,
            Clash: clash,
            Autopsy: autopsy,
            AwayConferenceRank: nhlAway?.ConferenceRank ?? 0,
            HomeConferenceRank: nhlHome?.ConferenceRank ?? 0,
            HighlightVideoUrl: g.HighlightVideoUrl,
            HighlightVideoTitle: g.HighlightVideoTitle,
            ModelAccuracy: modelAccuracy));
    }

    private async Task<SeasonModelAccuracyDto?> GetSeasonModelAccuracyAsync(
        ChalkboardDbContext dbContext,
        SportKind sport,
        string season,
        CancellationToken cancellationToken)
    {
        var sportKey = sport == SportKind.Nhl ? "NHL" : "NBA";
        var rows = await dbContext.GamePredictionSnapshots
            .AsNoTracking()
            .Where(x => x.Sport == sportKey && x.Season == season && x.IsGraded && x.GradedUtc != null)
            .Select(x => new { x.GameDate, x.PredictionCorrect, x.WasUpset })
            .ToListAsync(cancellationToken);

        if (rows.Count == 0)
            return null;

        var correct = rows.Count(r => r.PredictionCorrect == true);
        var upsets = rows.Count(r => r.WasUpset == true);
        var pct = Math.Round(100.0 * correct / rows.Count, 1);

        var (totalCompletedSeasonGames, trackingSinceDate, isPartialCurrentSeason) =
            await ComputeSeasonCoverageAsync(
                dbContext,
                sport,
                season,
                rows.Select(r => r.GameDate).ToList(),
                cancellationToken);

        return new SeasonModelAccuracyDto(
            season,
            rows.Count,
            correct,
            upsets,
            pct,
            TotalCompletedSeasonGames: totalCompletedSeasonGames,
            TrackingSinceDate: trackingSinceDate,
            IsPartialCurrentSeason: isPartialCurrentSeason);
    }

    private async Task<(int TotalCompletedGames, string? TrackingSinceDate, bool IsPartialCurrentSeason)> ComputeSeasonCoverageAsync(
        ChalkboardDbContext dbContext,
        SportKind sport,
        string? season,
        IReadOnlyList<string> gradedGameDates,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(season))
            return (0, null, false);

        var latestSeason = await ResolveLatestSeasonAsync(dbContext, sport, cancellationToken);
        var isCurrentSeason = string.Equals(season, latestSeason, StringComparison.OrdinalIgnoreCase);

        int totalCompleted;
        string? earliestCompletedDate;
        if (sport == SportKind.Nhl)
        {
            var completedDates = await dbContext.NhlGames
                .AsNoTracking()
                .Where(g => g.Season == season && g.GameStatus == 3)
                .Select(g => g.GameDate)
                .ToListAsync(cancellationToken);
            totalCompleted = completedDates.Count;
            earliestCompletedDate = completedDates
                .Where(d => !string.IsNullOrWhiteSpace(d))
                .OrderBy(d => d, StringComparer.Ordinal)
                .FirstOrDefault();
        }
        else
        {
            var completedDates = await dbContext.Games
                .AsNoTracking()
                .Where(g => g.Season == season && g.HomeScore != null && g.AwayScore != null)
                .Select(g => g.GameDate)
                .ToListAsync(cancellationToken);
            totalCompleted = completedDates.Count;
            earliestCompletedDate = completedDates
                .Where(d => !string.IsNullOrWhiteSpace(d))
                .OrderBy(d => d, StringComparer.Ordinal)
                .FirstOrDefault();
        }

        var trackingSinceDate = gradedGameDates
            .Where(d => !string.IsNullOrWhiteSpace(d))
            .OrderBy(d => d, StringComparer.Ordinal)
            .FirstOrDefault();

        var isPartialCurrentSeason = isCurrentSeason
            && !string.IsNullOrWhiteSpace(earliestCompletedDate)
            && !string.IsNullOrWhiteSpace(trackingSinceDate)
            && string.Compare(earliestCompletedDate, trackingSinceDate, StringComparison.Ordinal) < 0;

        return (totalCompleted, trackingSinceDate, isPartialCurrentSeason);
    }

    private async Task<(Dictionary<string, NhlTeamDnaRawInput> Raw, Dictionary<string, TeamDnaProfileDto> Dna)> BuildNhlLeagueDnaAsync(
        ChalkboardDbContext dbContext,
        string season,
        string targetDate,
        CancellationToken cancellationToken)
    {
        var teams = await dbContext.NhlTeams.AsNoTracking().ToListAsync(cancellationToken);
        var games = await dbContext.NhlGames
            .AsNoTracking()
            .Where(g => (string.IsNullOrEmpty(season) || g.Season == season) && g.GameStatus == 3)
            .OrderByDescending(g => g.GameDate)
            .ToListAsync(cancellationToken);

        var goalies = await dbContext.NhlGoalieSeasonStats
            .AsNoTracking()
            .Where(g => string.IsNullOrEmpty(season) || g.Season == season)
            .ToListAsync(cancellationToken);

        var skaters = await dbContext.NhlSkaterSeasonStats
            .AsNoTracking()
            .Where(s => string.IsNullOrEmpty(season) || s.Season == season)
            .ToListAsync(cancellationToken);

        var nhlInjuries = await dbContext.NhlPlayerInjuries.AsNoTracking().ToListAsync(cancellationToken);
        var nhlShots = await dbContext.NhlShots
            .AsNoTracking()
            .Where(s => string.IsNullOrEmpty(season) || s.Season == season)
            .Select(s => new { s.GameId, s.TeamAbbreviation, s.XCoord, s.YCoord })
            .ToListAsync(cancellationToken);
        var gamePairMap = games.ToDictionary(g => g.GameId, g => (g.HomeTeamAbbreviation, g.AwayTeamAbbreviation), StringComparer.OrdinalIgnoreCase);

        var offSlotByTeam = new Dictionary<string, (int Slot, int Total)>(StringComparer.OrdinalIgnoreCase);
        var defSlotByTeam = new Dictionary<string, (int Slot, int Total)>(StringComparer.OrdinalIgnoreCase);
        foreach (var sh in nhlShots)
        {
            var isSlot = Chalkboard.Core.Court.NhlRinkGeometry.ClassifyDangerZone(sh.XCoord, sh.YCoord) is "High-Danger Crease" or "Slot";
            var oCur = offSlotByTeam.GetValueOrDefault(sh.TeamAbbreviation);
            offSlotByTeam[sh.TeamAbbreviation] = (oCur.Slot + (isSlot ? 1 : 0), oCur.Total + 1);

            if (gamePairMap.TryGetValue(sh.GameId, out var pair))
            {
                var defTeam = string.Equals(sh.TeamAbbreviation, pair.HomeTeamAbbreviation, StringComparison.OrdinalIgnoreCase)
                    ? pair.AwayTeamAbbreviation
                    : pair.HomeTeamAbbreviation;
                var dCur = defSlotByTeam.GetValueOrDefault(defTeam);
                defSlotByTeam[defTeam] = (dCur.Slot + (isSlot ? 1 : 0), dCur.Total + 1);
            }
        }

        var targetDt = DateOnly.TryParse(targetDate, out var parsedDt) ? parsedDt : DateOnly.FromDateTime(DateTime.UtcNow);
        var rawList = new List<NhlTeamDnaRawInput>();

        foreach (var t in teams)
        {
            var abbr = t.Abbreviation.ToUpperInvariant();
            var tGames = games
                .Where(g => string.Equals(g.HomeTeamAbbreviation, abbr, StringComparison.OrdinalIgnoreCase)
                            || string.Equals(g.AwayTeamAbbreviation, abbr, StringComparison.OrdinalIgnoreCase))
                .ToList();

            var gp = Math.Max(t.GamesPlayed, tGames.Count);
            double gfPg = gp > 0 && t.GoalsFor > 0 ? (double)t.GoalsFor / gp : 3.0;
            double gaPg = gp > 0 && t.GoalsAgainst > 0 ? (double)t.GoalsAgainst / gp : 3.0;

            var margins = new List<double>();
            foreach (var g in tGames)
            {
                var isHome = string.Equals(g.HomeTeamAbbreviation, abbr, StringComparison.OrdinalIgnoreCase);
                var gf = isHome ? (g.HomeScore ?? 0) : (g.AwayScore ?? 0);
                var ga = isHome ? (g.AwayScore ?? 0) : (g.HomeScore ?? 0);
                margins.Add(gf - ga);
            }

            var teamSkaters = skaters.Where(s => string.Equals(s.TeamAbbreviation, abbr, StringComparison.OrdinalIgnoreCase)).ToList();
            var teamGoalies = goalies.Where(g => string.Equals(g.TeamAbbreviation, abbr, StringComparison.OrdinalIgnoreCase)).ToList();

            var totalShotsFor = teamSkaters.Sum(s => s.Shots);
            var totalShotsAgainst = teamGoalies.Sum(g => g.ShotsAgainst);
            var sfPg = t.ShotsForPerGame ?? (gp > 0 && totalShotsFor > 0 ? (double)totalShotsFor / gp : 29.5);
            var saPg = t.ShotsAgainstPerGame ?? (gp > 0 && totalShotsAgainst > 0 ? (double)totalShotsAgainst / gp : 29.5);

            var totalSaves = teamGoalies.Sum(g => g.Saves);
            var teamSv = totalShotsAgainst > 0
                ? (double)totalSaves / totalShotsAgainst
                : (teamGoalies.Any(g => g.SavePct.HasValue) ? teamGoalies.Where(g => g.SavePct.HasValue).Average(g => g.SavePct!.Value) : 0.905);

            var ppGoals = teamSkaters.Sum(s => s.PowerPlayGoals);
            var ppPg = gp > 0 ? (double)ppGoals / gp : 0.65;

            var hasRealSlot = offSlotByTeam.TryGetValue(abbr, out var offSlot) && offSlot.Total >= 20
                              && defSlotByTeam.TryGetValue(abbr, out var defSlot) && defSlot.Total >= 20;
            var offSlotPct = hasRealSlot
                ? Math.Round((double)offSlot.Slot / offSlot.Total * 100.0, 1)
                : Math.Clamp(28.0 + (gfPg - 3.0) * 4.5, 18.0, 42.0);
            var defSlotPct = hasRealSlot && defSlotByTeam.TryGetValue(abbr, out var defS)
                ? Math.Round((double)defS.Slot / defS.Total * 100.0, 1)
                : Math.Clamp(28.0 + (gaPg - 3.0) * 4.5, 18.0, 42.0);

            var teamInjInputs = nhlInjuries
                .Where(i => string.Equals(i.TeamAbbreviation, abbr, StringComparison.OrdinalIgnoreCase))
                .Select(i =>
                {
                    var missProb = i.Status.Contains("Out", StringComparison.OrdinalIgnoreCase) || i.Status.Contains("IR", StringComparison.OrdinalIgnoreCase) ? 1.0
                        : i.Status.Contains("Day-To-Day", StringComparison.OrdinalIgnoreCase) ? 0.45 : 0.65;
                    var isGoalie = string.Equals(i.Position, "G", StringComparison.OrdinalIgnoreCase);
                    var matchedSkater = teamSkaters.FirstOrDefault(s => string.Equals(s.PlayerName, i.PlayerName, StringComparison.OrdinalIgnoreCase));
                    var ppg = matchedSkater is { GamesPlayed: > 0 } ? (double)matchedSkater.Points / matchedSkater.GamesPlayed : 0.4;
                    var impact = isGoalie ? 1.2 : Math.Clamp(ppg * 1.4, 0.2, 1.5);
                    return new TeamDnaInputInjury(i.PlayerName, i.Status, missProb, impact, ppg, null, null, null, null, isGoalie);
                })
                .ToList();

            var shPct = sfPg > 0 ? Math.Round(gfPg / sfPg * 100.0, 1) : 10.0;

            var l10 = tGames.Take(10).ToList();
            var l10Wins = t.L10Wins > 0 || t.L10Losses > 0
                ? t.L10Wins
                : l10.Count(g =>
                    string.Equals(g.HomeTeamAbbreviation, abbr, StringComparison.OrdinalIgnoreCase)
                        ? (g.HomeScore ?? 0) > (g.AwayScore ?? 0)
                        : (g.AwayScore ?? 0) > (g.HomeScore ?? 0));
            var l10Losses = t.L10Wins > 0 || t.L10Losses > 0 ? t.L10Losses : (l10.Count - l10Wins);
            var l10Diff = l10.Count > 0 ? margins.Take(10).Average() : (gfPg - gaPg);

            int? restDays = null;
            bool isB2b = false;
            var prev = tGames.FirstOrDefault(g => string.Compare(g.GameDate, targetDate, StringComparison.Ordinal) < 0);
            if (prev is not null && DateOnly.TryParse(prev.GameDate, out var prevDt))
            {
                restDays = targetDt.DayNumber - prevDt.DayNumber;
                isB2b = restDays == 1;
            }

            rawList.Add(new NhlTeamDnaRawInput(
                TeamAbbreviation: abbr,
                TeamFullName: t.FullName,
                GamesPlayed: gp,
                Wins: t.Wins,
                Losses: t.Losses,
                OtLosses: t.OtLosses,
                GoalsForPerGame: gfPg,
                GoalsAgainstPerGame: gaPg,
                ShotsForPerGame: sfPg,
                ShotsAgainstPerGame: saPg,
                SlotShotSharePct: offSlotPct,
                OppSlotShotSharePct: defSlotPct,
                TeamSavePct: teamSv,
                PowerPlayGoalsPerGame: ppPg,
                Last10GoalDiff: l10Diff,
                Last10Wins: l10Wins,
                Last10Losses: l10Losses,
                MarginStdDev: margins.Count >= 4 ? StdDev(margins) : 2.1,
                RestDays: restDays,
                IsBackToBack: isB2b,
                Injuries: teamInjInputs,
                ShootingPct: shPct,
                PowerPlayPct: t.PowerPlayPct,
                PenaltyKillPct: t.PenaltyKillPct,
                FaceoffWinPct: t.FaceoffWinPct,
                HasRealSlotData: hasRealSlot));
        }

        var dnaByTeam = TeamDnaEngine.BuildNhlLeagueDna(season, targetDate, rawList);

        return (rawList.ToDictionary(r => r.TeamAbbreviation, StringComparer.OrdinalIgnoreCase), dnaByTeam);
    }

    private async Task<PostGameAutopsyDto> BuildAndGradeNhlAutopsyAsync(
        ChalkboardDbContext dbContext,
        NhlGameEntity g,
        MatchupDnaClashDto fallbackClash,
        CancellationToken cancellationToken)
    {
        var snap = await dbContext.GamePredictionSnapshots
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Sport == "NHL" && s.GameId == g.GameId, cancellationToken);

        var prediction = snap is not null
            ? DeserializeOrDefault(snap.PredictionJson, fallbackClash.Prediction)
            : fallbackClash.Prediction;
        var keys = snap is not null
            ? DeserializeOrEmpty<GameKeyConditionDto>(snap.KeysJson)
            : fallbackClash.AwayKeys.Concat(fallbackClash.HomeKeys).ToList();

        var gameShots = await dbContext.NhlShots
            .AsNoTracking()
            .Where(s => s.GameId == g.GameId && (s.EventType == "shot-on-goal" || s.EventType == "goal"))
            .ToListAsync(cancellationToken);

        int? awaySog = gameShots.Count > 0
            ? gameShots.Count(s => string.Equals(s.TeamAbbreviation, g.AwayTeamAbbreviation, StringComparison.OrdinalIgnoreCase))
            : null;
        int? homeSog = gameShots.Count > 0
            ? gameShots.Count(s => string.Equals(s.TeamAbbreviation, g.HomeTeamAbbreviation, StringComparison.OrdinalIgnoreCase))
            : null;

        var awaySv = homeSog is > 0 && g.HomeScore.HasValue
            ? Math.Round(1.0 - (double)g.HomeScore.Value / homeSog.Value, 3)
            : (double?)null;
        var homeSv = awaySog is > 0 && g.AwayScore.HasValue
            ? Math.Round(1.0 - (double)g.AwayScore.Value / awaySog.Value, 3)
            : (double?)null;

        var actual = new PostGameActualMetrics(
            AwayScore: g.AwayScore ?? 0,
            HomeScore: g.HomeScore ?? 0,
            AwayShots: awaySog,
            HomeShots: homeSog,
            AwaySavePct: awaySv,
            HomeSavePct: homeSv);

        var comparisons = new List<TeamDnaAxisComparisonDto>();
        if (g.AwayScore.HasValue && g.HomeScore.HasValue)
        {
            comparisons.Add(new("Goals",
                fallbackClash.AwayDna.Axes.FirstOrDefault(a => a.Key == "goal_gen")?.FormattedActive ?? "—",
                g.AwayScore.Value.ToString(),
                fallbackClash.HomeDna.Axes.FirstOrDefault(a => a.Key == "goal_gen")?.FormattedActive ?? "—",
                g.HomeScore.Value.ToString(),
                g.HomeScore >= g.AwayScore ? $"{g.HomeTeamAbbreviation} edge" : $"{g.AwayTeamAbbreviation} edge"));
        }
        if (awaySog.HasValue && homeSog.HasValue)
        {
            comparisons.Add(new("Shots on Goal",
                fallbackClash.AwayDna.Axes.FirstOrDefault(a => a.Key == "shot_vol")?.FormattedActive ?? "—",
                awaySog.Value.ToString(),
                fallbackClash.HomeDna.Axes.FirstOrDefault(a => a.Key == "shot_vol")?.FormattedActive ?? "—",
                homeSog.Value.ToString(),
                homeSog >= awaySog ? $"{g.HomeTeamAbbreviation} edge" : $"{g.AwayTeamAbbreviation} edge"));
        }
        if (awaySv.HasValue && homeSv.HasValue)
        {
            comparisons.Add(new("Team SV%",
                fallbackClash.AwayDna.Axes.FirstOrDefault(a => a.Key == "goaltending")?.FormattedActive ?? "—",
                $"{awaySv.Value:.000}",
                fallbackClash.HomeDna.Axes.FirstOrDefault(a => a.Key == "goaltending")?.FormattedActive ?? "—",
                $"{homeSv.Value:.000}",
                homeSv >= awaySv ? $"{g.HomeTeamAbbreviation} goalie edge" : $"{g.AwayTeamAbbreviation} goalie edge"));
        }

        var autopsy = TeamDnaEngine.BuildAutopsy(
            g.GameId, SportKind.Nhl, g.GameDate, g.AwayTeamAbbreviation, g.HomeTeamAbbreviation,
            prediction, keys, actual, hadPreGameSnapshot: snap is not null, snapshotCapturedUtc: snap?.CapturedUtc, comparisons);

        return autopsy;
    }

    // ───────────────────────── Snapshot Persistence ─────────────────────────

    private async Task PersistTeamDnaSnapshotsAsync(
        ChalkboardDbContext dbContext,
        SportKind sport,
        string season,
        string snapshotDate,
        IEnumerable<TeamDnaProfileDto> profiles,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(season) || string.IsNullOrWhiteSpace(snapshotDate))
            return;

        var sportCode = sport.ToCode();
        var existingAbbrs = await dbContext.TeamDnaSnapshots
            .AsNoTracking()
            .Where(s => s.Sport == sportCode && s.Season == season && s.SnapshotDate == snapshotDate)
            .Select(s => s.TeamAbbreviation)
            .ToListAsync(cancellationToken);

        var existingSet = new HashSet<string>(existingAbbrs, StringComparer.OrdinalIgnoreCase);
        var now = DateTime.UtcNow;
        var toAdd = new List<TeamDnaSnapshotEntity>();

        foreach (var p in profiles)
        {
            if (existingSet.Contains(p.TeamAbbreviation)) continue;
            toAdd.Add(new TeamDnaSnapshotEntity
            {
                Sport = sportCode,
                Season = season,
                TeamAbbreviation = p.TeamAbbreviation,
                TeamFullName = p.TeamFullName,
                SnapshotDate = snapshotDate,
                SummaryTagline = p.SummaryTagline,
                VolatilityScore = p.VolatilityScore,
                VolatilityLabel = p.VolatilityLabel,
                ArchetypesJson = JsonSerializer.Serialize(p.Archetypes, JsonOpts),
                AxesJson = JsonSerializer.Serialize(p.Axes, JsonOpts),
                CapturedUtc = now
            });
        }

        if (toAdd.Count > 0)
        {
            await dbContext.TeamDnaSnapshots.AddRangeAsync(toAdd, cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
        }
    }

    private async Task EnsurePredictionSnapshotSavedAsync(
        ChalkboardDbContext dbContext,
        SportKind sport,
        string season,
        string gameId,
        string gameDate,
        string awayTeam,
        string homeTeam,
        MatchupDnaClashDto clash,
        bool isLocked,
        CancellationToken cancellationToken)
    {
        var sportCode = sport.ToCode();
        var existing = await dbContext.GamePredictionSnapshots
            .FirstOrDefaultAsync(s => s.Sport == sportCode && s.GameId == gameId, cancellationToken);

        // Fallback across NBA->ESPN GameId migration: reuse existing snapshot for same matchup/date window.
        if (existing is null && sport == SportKind.Nba)
        {
            var window = ExpandDateWindow(gameDate);
            existing = await dbContext.GamePredictionSnapshots
                .FirstOrDefaultAsync(
                    s => s.Sport == sportCode
                        && window.Contains(s.GameDate)
                        && s.AwayTeamAbbreviation == awayTeam
                        && s.HomeTeamAbbreviation == homeTeam,
                    cancellationToken);

            if (existing is not null && !string.Equals(existing.GameId, gameId, StringComparison.OrdinalIgnoreCase))
            {
                existing.GameId = gameId;
                await dbContext.SaveChangesAsync(cancellationToken);
            }
        }

        // Once a game has started or completed, NEVER create or overwrite a pre-game snapshot!
        if (isLocked)
            return;

        var pred = clash.Prediction;
        var allKeys = clash.AwayKeys.Concat(clash.HomeKeys).ToList();

        if (existing is null)
        {
            dbContext.GamePredictionSnapshots.Add(new GamePredictionSnapshotEntity
            {
                Sport = sportCode,
                Season = season,
                GameId = gameId,
                GameDate = gameDate,
                AwayTeamAbbreviation = awayTeam,
                HomeTeamAbbreviation = homeTeam,
                CapturedUtc = DateTime.UtcNow,
                HomeWinProbabilityPct = pred.HomeWinProbabilityPct,
                AwayWinProbabilityPct = pred.AwayWinProbabilityPct,
                ProjectedHomeMargin = pred.ProjectedHomeMargin,
                MarginUnit = pred.MarginUnit,
                ConfidenceLabel = pred.ConfidenceLabel,
                FavoredTeamAbbreviation = pred.FavoredTeamAbbreviation,
                VolatilityScore = pred.VolatilityScore,
                VolatilityLabel = pred.VolatilityLabel,
                DnaClashHomeDelta = pred.DnaClashHomeDelta,
                PredictionJson = JsonSerializer.Serialize(pred, JsonOpts),
                KeysJson = JsonSerializer.Serialize(allKeys, JsonOpts),
                AwayDnaJson = JsonSerializer.Serialize(clash.AwayDna, JsonOpts),
                HomeDnaJson = JsonSerializer.Serialize(clash.HomeDna, JsonOpts)
            });
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        else if (!isLocked && (DateTime.UtcNow - existing.CapturedUtc).TotalMinutes >= 30)
        {
            // Refresh pre-game snapshot periodically before tipoff/puck-drop to capture late injury news
            existing.CapturedUtc = DateTime.UtcNow;
            existing.HomeWinProbabilityPct = pred.HomeWinProbabilityPct;
            existing.AwayWinProbabilityPct = pred.AwayWinProbabilityPct;
            existing.ProjectedHomeMargin = pred.ProjectedHomeMargin;
            existing.ConfidenceLabel = pred.ConfidenceLabel;
            existing.FavoredTeamAbbreviation = pred.FavoredTeamAbbreviation;
            existing.VolatilityScore = pred.VolatilityScore;
            existing.VolatilityLabel = pred.VolatilityLabel;
            existing.DnaClashHomeDelta = pred.DnaClashHomeDelta;
            existing.PredictionJson = JsonSerializer.Serialize(pred, JsonOpts);
            existing.KeysJson = JsonSerializer.Serialize(allKeys, JsonOpts);
            existing.AwayDnaJson = JsonSerializer.Serialize(clash.AwayDna, JsonOpts);
            existing.HomeDnaJson = JsonSerializer.Serialize(clash.HomeDna, JsonOpts);
            await dbContext.SaveChangesAsync(cancellationToken);
        }
    }

    private async Task EnsureSeasonDnaSnapshotsAsync(
        ChalkboardDbContext dbContext,
        SportKind sport,
        string season,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(season))
            return;

        await SeasonSnapshotLock.WaitAsync(cancellationToken);
        try
        {
            if (sport == SportKind.Nhl)
                await EnsureNhlSeasonDnaSnapshotsAsync(dbContext, season, cancellationToken);
            else
                await EnsureNbaSeasonDnaSnapshotsAsync(dbContext, season, cancellationToken);
        }
        finally
        {
            SeasonSnapshotLock.Release();
        }
    }

    private async Task EnsureNbaSeasonDnaSnapshotsAsync(ChalkboardDbContext dbContext, string season, CancellationToken cancellationToken)
    {
        var expectedTeamCount = await dbContext.Teams.AsNoTracking().CountAsync(cancellationToken);
        if (expectedTeamCount == 0)
            return;

        var gameDatesByTeamRaw = await dbContext.PlayerGameLogs
            .AsNoTracking()
            .Where(l => l.Season == season)
            .GroupBy(l => new { l.TeamAbbreviation, l.GameId, l.GameDate })
            .Select(g => new { g.Key.TeamAbbreviation, g.Key.GameDate })
            .ToListAsync(cancellationToken);

        if (gameDatesByTeamRaw.Count == 0)
            return;

        var orderedGameDates = gameDatesByTeamRaw
            .Select(x => x.GameDate)
            .Where(d => !string.IsNullOrWhiteSpace(d))
            .Distinct(StringComparer.Ordinal)
            .OrderBy(d => d, StringComparer.Ordinal)
            .ToList();

        var teamGameDatesByTeam = gameDatesByTeamRaw
            .GroupBy(x => x.TeamAbbreviation.ToUpperInvariant())
            .ToDictionary(g => g.Key, g => g.Select(x => x.GameDate).ToList());

        var checkpoints = BuildSeasonCheckpoints(orderedGameDates, teamGameDatesByTeam);
        if (checkpoints.Count == 0)
            return;

        var checkpointSet = new HashSet<string>(checkpoints, StringComparer.Ordinal);
        var existingByDate = await dbContext.TeamDnaSnapshots
            .AsNoTracking()
            .Where(s => s.Sport == "NBA" && s.Season == season)
            .GroupBy(s => s.SnapshotDate)
            .Select(g => new { Date = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Date, x => x.Count, StringComparer.Ordinal, cancellationToken);

        var staleDates = existingByDate.Keys.Where(d => !checkpointSet.Contains(d)).ToList();
        var missingDates = checkpoints
            .Where(d => !existingByDate.TryGetValue(d, out var cnt) || cnt < expectedTeamCount)
            .ToList();

        if (staleDates.Count == 0 && missingDates.Count == 0)
            return;

        if (staleDates.Count > 0)
        {
            await dbContext.TeamDnaSnapshots
                .Where(s => s.Sport == "NBA" && s.Season == season && staleDates.Contains(s.SnapshotDate))
                .ExecuteDeleteAsync(cancellationToken);
        }

        if (missingDates.Count == 0)
            return;

        var teams = await dbContext.Teams.AsNoTracking().ToListAsync(cancellationToken);

        var teamGames = await dbContext.PlayerGameLogs
            .AsNoTracking()
            .Where(l => l.Season == season)
            .GroupBy(l => new { l.TeamAbbreviation, l.GameId, l.GameDate })
            .Select(g => new
            {
                Team = g.Key.TeamAbbreviation,
                g.Key.GameId,
                g.Key.GameDate,
                Won = g.Max(x => (x.WinLoss == "W" || x.WinLoss == "w") ? 1 : 0) == 1,
                Pts = g.Sum(x => x.Pts),
                Fgm = g.Sum(x => x.Fgm),
                Fga = g.Sum(x => x.Fga),
                Fg3m = g.Sum(x => x.Fg3m),
                Fg3a = g.Sum(x => x.Fg3a),
                Fta = g.Sum(x => x.Fta),
                Oreb = g.Sum(x => x.Oreb),
                Dreb = g.Sum(x => x.Dreb),
                Ast = g.Sum(x => x.Ast),
                Tov = g.Sum(x => x.Tov),
                PlusMinus = g.Sum(x => x.PlusMinus) / 5.0
            })
            .ToListAsync(cancellationToken);

        var shotAggs = await dbContext.Shots
            .AsNoTracking()
            .Where(s => s.Season == season)
            .GroupBy(s => new { s.TeamId, s.GameId })
            .Select(g => new
            {
                g.Key.TeamId,
                g.Key.GameId,
                TotalShots = g.Count(),
                RimAttempts = g.Sum(s => s.ShotZoneBasic == "Restricted Area" ? 1 : 0),
                RimMakes = g.Sum(s => (s.ShotZoneBasic == "Restricted Area" && s.Made) ? 1 : 0)
            })
            .ToListAsync(cancellationToken);

        var gamesByTeam = teamGames
            .GroupBy(x => x.Team.ToUpperInvariant())
            .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.GameDate).ToList());

        var gamesById = teamGames
            .GroupBy(x => x.GameId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

        var shotsByGameId = shotAggs
            .GroupBy(x => x.GameId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

        foreach (var checkpointDate in missingDates)
        {
            var rawList = new List<NbaTeamDnaRawInput>(teams.Count);

            foreach (var t in teams)
            {
                var abbr = t.Abbreviation.ToUpperInvariant();
                var tGames = gamesByTeam.TryGetValue(abbr, out var allTeamGames)
                    ? allTeamGames.Where(g => string.Compare(g.GameDate, checkpointDate, StringComparison.Ordinal) <= 0).ToList()
                    : [];

                var gp = tGames.Count;
                var wins = tGames.Count(g => g.Won);
                var losses = Math.Max(0, gp - wins);

                var l10 = tGames.Take(10).ToList();
                var l10Wins = l10.Count(g => g.Won);
                var l10Losses = l10.Count - l10Wins;
                var l10Diff = l10.Count > 0 ? l10.Average(g => g.PlusMinus) : 0.0;

                var margins = tGames.Select(g => g.PlusMinus).ToList();
                var stdDev = margins.Count >= 4 ? StdDev(margins) : 12.0;

                var totalFga = tGames.Sum(g => g.Fga);
                var totalFgm = tGames.Sum(g => g.Fgm);
                var totalFg3a = tGames.Sum(g => g.Fg3a);
                var totalFg3m = tGames.Sum(g => g.Fg3m);
                var totalFta = tGames.Sum(g => g.Fta);
                var totalOreb = tGames.Sum(g => g.Oreb);
                var totalDreb = tGames.Sum(g => g.Dreb);
                var totalAst = tGames.Sum(g => g.Ast);
                var totalTov = tGames.Sum(g => g.Tov);
                var totalPts = tGames.Sum(g => g.Pts);
                var totalPoss = gp > 0 ? tGames.Sum(g => g.Fga + 0.44 * g.Fta - g.Oreb + g.Tov) : 0.0;

                var pace = gp > 0 ? totalPoss / gp : 99.0;
                var efg = totalFga > 0 ? (totalFgm + 0.5 * totalFg3m) / totalFga * 100.0 : 54.0;
                var fg3aRate = totalFga > 0 ? (double)totalFg3a / totalFga * 100.0 : 38.0;
                var fg3Pct = totalFg3a > 0 ? (double)totalFg3m / totalFg3a * 100.0 : 36.0;
                var ftRate = totalFga > 0 ? (double)totalFta / totalFga * 100.0 : 25.0;
                var astPct = totalFgm > 0 ? (double)totalAst / totalFgm * 100.0 : 62.0;
                var tovPct = totalPoss > 0 ? totalTov / totalPoss * 100.0 : 13.5;

                var oppGames = tGames
                    .Select(g => gamesById.TryGetValue(g.GameId, out var pair)
                        ? pair.FirstOrDefault(x => !string.Equals(x.Team, abbr, StringComparison.OrdinalIgnoreCase))
                        : null)
                    .Where(x => x is not null)
                    .ToList();

                var oppFga = oppGames.Sum(x => x!.Fga);
                var oppFg3a = oppGames.Sum(x => x!.Fg3a);
                var oppDreb = oppGames.Sum(x => x!.Dreb);
                var oppOreb = oppGames.Sum(x => x!.Oreb);
                var oppPts = oppGames.Sum(x => x!.Pts);
                var oppPoss = oppGames.Count > 0 ? oppGames.Sum(x => x!.Fga + 0.44 * x.Fta - x.Oreb + x.Tov) : 0.0;

                var orebPct = (totalOreb + oppDreb) > 0 ? (double)totalOreb / (totalOreb + oppDreb) * 100.0 : 28.0;
                var drebPct = (totalDreb + oppOreb) > 0 ? (double)totalDreb / (totalDreb + oppOreb) * 100.0 : 72.0;
                var oppEfg = oppFga > 0 ? (oppGames.Sum(x => x!.Fgm) + 0.5 * oppGames.Sum(x => x!.Fg3m)) / oppFga * 100.0 : 54.0;
                var opp3aRate = oppFga > 0 ? (double)oppFg3a / oppFga * 100.0 : 38.0;
                var opp3Pct = oppFg3a > 0 ? (double)oppGames.Sum(x => x!.Fg3m) / oppFg3a * 100.0 : 36.0;
                var oppFtRate = oppFga > 0 ? (double)oppGames.Sum(x => x!.Fta) / oppFga * 100.0 : 25.0;
                var oppTovPg = oppGames.Count > 0 ? (double)oppGames.Sum(x => x!.Tov) / oppGames.Count : 14.0;

                var offRating = totalPoss > 0 ? totalPts / totalPoss * 100.0 : 113.5;
                var defRating = oppPoss > 0 ? oppPts / oppPoss * 100.0 : 113.5;
                var netRating = offRating - defRating;

                int offTotalShots = 0, offRimAtt = 0, offRimMade = 0;
                int oppTotalShots = 0, oppRimAtt = 0, oppRimMade = 0;
                foreach (var g in tGames)
                {
                    if (!shotsByGameId.TryGetValue(g.GameId, out var gShots)) continue;
                    foreach (var s in gShots)
                    {
                        if (s.TeamId == t.TeamId)
                        {
                            offTotalShots += s.TotalShots;
                            offRimAtt += s.RimAttempts;
                            offRimMade += s.RimMakes;
                        }
                        else
                        {
                            oppTotalShots += s.TotalShots;
                            oppRimAtt += s.RimAttempts;
                            oppRimMade += s.RimMakes;
                        }
                    }
                }

                double? offRimFreq = offTotalShots > 0 ? (double)offRimAtt / offTotalShots * 100.0 : null;
                double? offRimFg = offRimAtt > 0 ? (double)offRimMade / offRimAtt * 100.0 : null;
                double? oppRimFreq = oppTotalShots > 0 ? (double)oppRimAtt / oppTotalShots * 100.0 : null;
                double? oppRimFg = oppRimAtt > 0 ? (double)oppRimMade / oppRimAtt * 100.0 : null;

                rawList.Add(new NbaTeamDnaRawInput(
                    TeamAbbreviation: abbr,
                    TeamFullName: t.FullName,
                    GamesPlayed: gp,
                    Wins: wins,
                    Losses: losses,
                    OffRating: offRating,
                    DefRating: defRating,
                    NetRating: netRating,
                    Pace: pace,
                    EfgPct: efg,
                    Fg3aRatePct: fg3aRate,
                    Fg3Pct: fg3Pct,
                    FtRatePct: ftRate,
                    OrebPct: orebPct,
                    DrebPct: drebPct,
                    TovPct: tovPct,
                    AstPct: astPct,
                    OppEfgPct: oppEfg,
                    OppFg3aRatePct: opp3aRate,
                    OppFg3Pct: opp3Pct,
                    OppFtRatePct: oppFtRate,
                    OppTovPerGame: oppTovPg,
                    OffRimFreqPct: offRimFreq,
                    OffRimFgPct: offRimFg,
                    OppRimFreqPct: oppRimFreq,
                    OppRimFgPct: oppRimFg,
                    Last10PointDiff: l10Diff,
                    Last10Wins: l10Wins,
                    Last10Losses: l10Losses,
                    MarginStdDev: stdDev,
                    RestDays: null,
                    IsBackToBack: false,
                    Injuries: []));
            }

            var dnaByTeam = TeamDnaEngine.BuildNbaLeagueDna(season, checkpointDate, rawList);
            await PersistTeamDnaSnapshotsAsync(dbContext, SportKind.Nba, season, checkpointDate, dnaByTeam.Values, cancellationToken);
        }
    }

    private async Task EnsureNhlSeasonDnaSnapshotsAsync(ChalkboardDbContext dbContext, string season, CancellationToken cancellationToken)
    {
        var teams = await dbContext.NhlTeams.AsNoTracking().ToListAsync(cancellationToken);
        if (teams.Count == 0)
            return;

        var games = await dbContext.NhlGames
            .AsNoTracking()
            .Where(g => g.Season == season && g.GameStatus == 3)
            .OrderByDescending(g => g.GameDate)
            .ToListAsync(cancellationToken);

        if (games.Count == 0)
            return;

        var orderedGameDates = games
            .Select(g => g.GameDate)
            .Where(d => !string.IsNullOrWhiteSpace(d))
            .Distinct(StringComparer.Ordinal)
            .OrderBy(d => d, StringComparer.Ordinal)
            .ToList();

        var teamGameDatesByTeam = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var g in games)
        {
            var home = g.HomeTeamAbbreviation.ToUpperInvariant();
            var away = g.AwayTeamAbbreviation.ToUpperInvariant();
            if (!teamGameDatesByTeam.TryGetValue(home, out var homeList))
            {
                homeList = [];
                teamGameDatesByTeam[home] = homeList;
            }
            homeList.Add(g.GameDate);

            if (!teamGameDatesByTeam.TryGetValue(away, out var awayList))
            {
                awayList = [];
                teamGameDatesByTeam[away] = awayList;
            }
            awayList.Add(g.GameDate);
        }

        var checkpoints = BuildSeasonCheckpoints(orderedGameDates, teamGameDatesByTeam);
        if (checkpoints.Count == 0)
            return;

        var checkpointSet = new HashSet<string>(checkpoints, StringComparer.Ordinal);
        var existingByDate = await dbContext.TeamDnaSnapshots
            .AsNoTracking()
            .Where(s => s.Sport == "NHL" && s.Season == season)
            .GroupBy(s => s.SnapshotDate)
            .Select(g => new { Date = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Date, x => x.Count, StringComparer.Ordinal, cancellationToken);

        var staleDates = existingByDate.Keys.Where(d => !checkpointSet.Contains(d)).ToList();
        var missingDates = checkpoints
            .Where(d => !existingByDate.TryGetValue(d, out var cnt) || cnt < teams.Count)
            .ToList();

        if (staleDates.Count == 0 && missingDates.Count == 0)
            return;

        if (staleDates.Count > 0)
        {
            await dbContext.TeamDnaSnapshots
                .Where(s => s.Sport == "NHL" && s.Season == season && staleDates.Contains(s.SnapshotDate))
                .ExecuteDeleteAsync(cancellationToken);
        }

        if (missingDates.Count == 0)
            return;

        var goalies = await dbContext.NhlGoalieSeasonStats
            .AsNoTracking()
            .Where(g => g.Season == season)
            .ToListAsync(cancellationToken);

        var skaters = await dbContext.NhlSkaterSeasonStats
            .AsNoTracking()
            .Where(s => s.Season == season)
            .ToListAsync(cancellationToken);

        var teamLogs = await dbContext.NhlTeamGameLogs
            .AsNoTracking()
            .Where(l => l.Season == season)
            .OrderByDescending(l => l.GameDate)
            .ToListAsync(cancellationToken);

        foreach (var checkpointDate in missingDates)
        {
            var rawList = new List<NhlTeamDnaRawInput>(teams.Count);

            foreach (var t in teams)
            {
                var abbr = t.Abbreviation.ToUpperInvariant();
                var cumLogs = teamLogs
                    .Where(l => string.Equals(l.TeamAbbreviation, abbr, StringComparison.OrdinalIgnoreCase)
                                && string.Compare(l.GameDate, checkpointDate, StringComparison.Ordinal) <= 0)
                    .ToList();

                if (cumLogs.Count >= 3)
                {
                    var logGp = cumLogs.Count;
                    var logWins = cumLogs.Count(l => l.Won);
                    var logOtl = cumLogs.Count(l => !l.Won && l.OtLoss);
                    var logLosses = logGp - logWins - logOtl;
                    var logGfPg = (double)cumLogs.Sum(l => l.GoalsFor) / logGp;
                    var logGaPg = (double)cumLogs.Sum(l => l.GoalsAgainst) / logGp;
                    var logTotalSf = cumLogs.Sum(l => l.ShotsFor);
                    var logTotalSa = cumLogs.Sum(l => l.ShotsAgainst);
                    var logSfPg = logTotalSf > 0 ? (double)logTotalSf / logGp : (t.ShotsForPerGame ?? 29.5);
                    var logSaPg = logTotalSa > 0 ? (double)logTotalSa / logGp : (t.ShotsAgainstPerGame ?? 29.5);
                    var logSv = logTotalSa > 0 ? Math.Clamp(1.0 - (double)cumLogs.Sum(l => l.GoalsAgainst) / logTotalSa, 0.850, 0.945) : 0.905;
                    var logPpOpp = cumLogs.Sum(l => l.PpOpportunities);
                    var logPpGoals = cumLogs.Sum(l => l.PpGoals);
                    var logPpPct = logPpOpp > 0 ? Math.Round((double)logPpGoals / logPpOpp * 100.0, 1) : t.PowerPlayPct;
                    var logPkTimes = cumLogs.Sum(l => l.PkTimesShorthanded);
                    var logPkGa = cumLogs.Sum(l => l.PkGoalsAgainst);
                    var logPkPct = logPkTimes > 0 ? Math.Round((1.0 - (double)logPkGa / logPkTimes) * 100.0, 1) : t.PenaltyKillPct;
                    var logFoPct = cumLogs.Any(l => l.FaceoffWinPct.HasValue)
                        ? Math.Round(cumLogs.Where(l => l.FaceoffWinPct.HasValue).Average(l => l.FaceoffWinPct!.Value), 1)
                        : t.FaceoffWinPct;
                    var logShPct = logSfPg > 0 ? Math.Round(logGfPg / logSfPg * 100.0, 1) : 10.0;
                    var logMargins = cumLogs.Select(l => (double)(l.GoalsFor - l.GoalsAgainst)).ToList();
                    var logL10 = cumLogs.Take(10).ToList();

                    rawList.Add(new NhlTeamDnaRawInput(
                        TeamAbbreviation: abbr,
                        TeamFullName: t.FullName,
                        GamesPlayed: logGp,
                        Wins: logWins,
                        Losses: logLosses,
                        OtLosses: logOtl,
                        GoalsForPerGame: logGfPg,
                        GoalsAgainstPerGame: logGaPg,
                        ShotsForPerGame: logSfPg,
                        ShotsAgainstPerGame: logSaPg,
                        SlotShotSharePct: Math.Clamp(28.0 + (logGfPg - 3.0) * 4.5, 18.0, 42.0),
                        OppSlotShotSharePct: Math.Clamp(28.0 + (logGaPg - 3.0) * 4.5, 18.0, 42.0),
                        TeamSavePct: logSv,
                        PowerPlayGoalsPerGame: (double)logPpGoals / logGp,
                        Last10GoalDiff: logL10.Count > 0 ? logL10.Average(l => l.GoalsFor - l.GoalsAgainst) : logGfPg - logGaPg,
                        Last10Wins: logL10.Count(l => l.Won),
                        Last10Losses: logL10.Count(l => !l.Won),
                        MarginStdDev: logMargins.Count >= 4 ? StdDev(logMargins) : 2.1,
                        RestDays: null,
                        IsBackToBack: false,
                        Injuries: [],
                        ShootingPct: logShPct,
                        PowerPlayPct: logPpPct,
                        PenaltyKillPct: logPkPct,
                        FaceoffWinPct: logFoPct));
                    continue;
                }
                var fullSeasonCount = games.Count(g =>
                    string.Equals(g.HomeTeamAbbreviation, abbr, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(g.AwayTeamAbbreviation, abbr, StringComparison.OrdinalIgnoreCase));

                var tGames = games
                    .Where(g => string.Compare(g.GameDate, checkpointDate, StringComparison.Ordinal) <= 0
                                && (string.Equals(g.HomeTeamAbbreviation, abbr, StringComparison.OrdinalIgnoreCase)
                                    || string.Equals(g.AwayTeamAbbreviation, abbr, StringComparison.OrdinalIgnoreCase)))
                    .ToList();

                var gp = tGames.Count;
                int wins = 0, losses = 0, otLosses = 0, gfTotal = 0, gaTotal = 0;
                var margins = new List<double>(gp);

                foreach (var g in tGames)
                {
                    var isHome = string.Equals(g.HomeTeamAbbreviation, abbr, StringComparison.OrdinalIgnoreCase);
                    var gf = isHome ? (g.HomeScore ?? 0) : (g.AwayScore ?? 0);
                    var ga = isHome ? (g.AwayScore ?? 0) : (g.HomeScore ?? 0);
                    gfTotal += gf;
                    gaTotal += ga;
                    margins.Add(gf - ga);

                    if (gf > ga)
                    {
                        wins++;
                    }
                    else if (gf < ga)
                    {
                        var isOt = string.Equals(g.LastPeriodType, "OT", StringComparison.OrdinalIgnoreCase)
                                   || string.Equals(g.LastPeriodType, "SO", StringComparison.OrdinalIgnoreCase);
                        if (isOt) otLosses++;
                        else losses++;
                    }
                }

                var gfPg = gp > 0 ? (double)gfTotal / gp : 3.0;
                var gaPg = gp > 0 ? (double)gaTotal / gp : 3.0;

                var fullSeasonGp = Math.Max(t.GamesPlayed, fullSeasonCount);
                var teamSkaters = skaters.Where(s => string.Equals(s.TeamAbbreviation, abbr, StringComparison.OrdinalIgnoreCase)).ToList();
                var teamGoalies = goalies.Where(g => string.Equals(g.TeamAbbreviation, abbr, StringComparison.OrdinalIgnoreCase)).ToList();

                var totalShotsFor = teamSkaters.Sum(s => s.Shots);
                var totalShotsAgainst = teamGoalies.Sum(g => g.ShotsAgainst);
                var sfPg = fullSeasonGp > 0 && totalShotsFor > 0 ? (double)totalShotsFor / fullSeasonGp : 29.5;
                var saPg = fullSeasonGp > 0 && totalShotsAgainst > 0 ? (double)totalShotsAgainst / fullSeasonGp : 29.5;

                var totalSaves = teamGoalies.Sum(g => g.Saves);
                var teamSv = totalShotsAgainst > 0
                    ? (double)totalSaves / totalShotsAgainst
                    : (teamGoalies.Any(g => g.SavePct.HasValue) ? teamGoalies.Where(g => g.SavePct.HasValue).Average(g => g.SavePct!.Value) : 0.905);

                var ppGoals = teamSkaters.Sum(s => s.PowerPlayGoals);
                var ppPg = fullSeasonGp > 0 ? (double)ppGoals / fullSeasonGp : 0.65;

                var l10 = tGames.Take(10).ToList();
                var l10Wins = l10.Count(g =>
                    string.Equals(g.HomeTeamAbbreviation, abbr, StringComparison.OrdinalIgnoreCase)
                        ? (g.HomeScore ?? 0) > (g.AwayScore ?? 0)
                        : (g.AwayScore ?? 0) > (g.HomeScore ?? 0));
                var l10Losses = l10.Count - l10Wins;
                var l10Diff = l10.Count > 0 ? margins.Take(10).Average() : (gfPg - gaPg);

                rawList.Add(new NhlTeamDnaRawInput(
                    TeamAbbreviation: abbr,
                    TeamFullName: t.FullName,
                    GamesPlayed: gp,
                    Wins: wins,
                    Losses: losses,
                    OtLosses: otLosses,
                    GoalsForPerGame: gfPg,
                    GoalsAgainstPerGame: gaPg,
                    ShotsForPerGame: sfPg,
                    ShotsAgainstPerGame: saPg,
                    SlotShotSharePct: Math.Clamp(28.0 + (gfPg - 3.0) * 4.5, 18.0, 42.0),
                    OppSlotShotSharePct: Math.Clamp(28.0 + (gaPg - 3.0) * 4.5, 18.0, 42.0),
                    TeamSavePct: teamSv,
                    PowerPlayGoalsPerGame: ppPg,
                    Last10GoalDiff: l10Diff,
                    Last10Wins: l10Wins,
                    Last10Losses: l10Losses,
                    MarginStdDev: margins.Count >= 4 ? StdDev(margins) : 2.1,
                    RestDays: null,
                    IsBackToBack: false,
                    Injuries: []));
            }

            var dnaByTeam = TeamDnaEngine.BuildNhlLeagueDna(season, checkpointDate, rawList);
            await PersistTeamDnaSnapshotsAsync(dbContext, SportKind.Nhl, season, checkpointDate, dnaByTeam.Values, cancellationToken);
        }
    }

    private static List<string> BuildSeasonCheckpoints(
        IReadOnlyList<string> orderedGameDates,
        Dictionary<string, List<string>> teamGameDatesByTeam)
    {
        if (orderedGameDates.Count == 0)
            return [];

        var latestDate = orderedGameDates[^1];
        var minTeams = Math.Max(1, (int)Math.Ceiling(teamGameDatesByTeam.Count * 0.8));

        string? firstCheckpoint = null;
        foreach (var d in orderedGameDates)
        {
            var readyCount = teamGameDatesByTeam.Values.Count(dates =>
                dates.Count(gd => string.Compare(gd, d, StringComparison.Ordinal) <= 0) >= 5);
            if (readyCount >= minTeams)
            {
                firstCheckpoint = d;
                break;
            }
        }

        firstCheckpoint ??= latestDate;

        var checkpoints = new List<string>();
        if (DateOnly.TryParse(firstCheckpoint, CultureInfo.InvariantCulture, DateTimeStyles.None, out var startDt)
            && DateOnly.TryParse(latestDate, CultureInfo.InvariantCulture, DateTimeStyles.None, out var endDt))
        {
            for (var cursor = startDt; cursor <= endDt; cursor = cursor.AddDays(7))
            {
                var targetStr = cursor.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                var snapped = orderedGameDates.LastOrDefault(d => string.Compare(d, targetStr, StringComparison.Ordinal) <= 0);
                if (!string.IsNullOrEmpty(snapped) && !checkpoints.Contains(snapped, StringComparer.Ordinal))
                    checkpoints.Add(snapped);
            }
        }

        if (!checkpoints.Contains(latestDate, StringComparer.Ordinal))
            checkpoints.Add(latestDate);

        return checkpoints;
    }

    private async Task<string> ResolveLatestSeasonAsync(ChalkboardDbContext dbContext, SportKind sport, CancellationToken cancellationToken) =>
        sport == SportKind.Nhl
            ? await ResolveLatestNhlSeasonAsync(dbContext, cancellationToken)
            : await ResolveLatestNbaSeasonAsync(dbContext, cancellationToken);

    private async Task<string> ResolveLatestNbaSeasonAsync(ChalkboardDbContext dbContext, CancellationToken cancellationToken)
    {
        var s = await dbContext.ScheduledGames.AsNoTracking().OrderByDescending(g => g.Season).Select(g => g.Season).FirstOrDefaultAsync(cancellationToken);
        if (!string.IsNullOrWhiteSpace(s)) return s;
        s = await dbContext.Games.AsNoTracking().OrderByDescending(g => g.Season).Select(g => g.Season).FirstOrDefaultAsync(cancellationToken);
        if (!string.IsNullOrWhiteSpace(s)) return s;
        return await dbContext.PlayerGameLogs.AsNoTracking().OrderByDescending(g => g.Season).Select(g => g.Season).FirstOrDefaultAsync(cancellationToken) ?? string.Empty;
    }

    private async Task<string> ResolveLatestNhlSeasonAsync(ChalkboardDbContext dbContext, CancellationToken cancellationToken) =>
        await dbContext.NhlGames.AsNoTracking().OrderByDescending(g => g.Season).Select(g => g.Season).FirstOrDefaultAsync(cancellationToken) ?? string.Empty;

    private string GetLocalTodayDateString()
    {
        var tz = GameTimeFormatter.ResolveTimeZone(preferences.TimeZoneId);
        return TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, tz)
            .ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    private static string ResolveTargetDate(
        string? dateOverride,
        string localToday,
        IReadOnlyList<string> availableDates,
        IReadOnlyList<string> upcomingDates)
    {
        if (!string.IsNullOrWhiteSpace(dateOverride))
            return dateOverride.Trim();

        if (availableDates.Contains(localToday, StringComparer.Ordinal))
            return localToday;

        var nextUpcoming = upcomingDates
            .Where(d => string.Compare(d, localToday, StringComparison.Ordinal) >= 0)
            .OrderBy(d => d, StringComparer.Ordinal)
            .FirstOrDefault();

        return nextUpcoming ?? availableDates.FirstOrDefault() ?? localToday;
    }

    private static Dictionary<string, int> ComputeNbaConferenceRanks(IEnumerable<NbaTeamDnaRawInput> teams)
    {
        var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var confGroup in teams.GroupBy(t => NbaConferenceCatalog.GetAlignment(t.TeamAbbreviation).Conference))
        {
            var ordered = confGroup
                .OrderByDescending(t => t.GamesPlayed > 0 ? (double)t.Wins / t.GamesPlayed : 0.0)
                .ThenByDescending(t => t.NetRating)
                .ThenByDescending(t => t.Wins)
                .ToList();
            for (int i = 0; i < ordered.Count; i++)
            {
                map[ordered[i].TeamAbbreviation] = i + 1;
            }
        }
        return map;
    }

    private static double StdDev(IReadOnlyList<double> values)
    {
        var mean = values.Average();
        var variance = values.Sum(v => (v - mean) * (v - mean)) / values.Count;
        return Math.Sqrt(variance);
    }

    private static List<T> DeserializeOrEmpty<T>(string json)
    {
        try { return JsonSerializer.Deserialize<List<T>>(json, JsonOpts) ?? []; }
        catch { return []; }
    }

    private static T DeserializeOrDefault<T>(string json, T fallback)
    {
        try { return JsonSerializer.Deserialize<T>(json, JsonOpts) ?? fallback; }
        catch { return fallback; }
    }
}
