using System.Globalization;
using Chalkboard.Core.Common;
using Chalkboard.Core.Nba;
using Microsoft.EntityFrameworkCore;

namespace Chalkboard.Data.Nba;

public sealed record DailyHubDto(
    string Season,
    string FocusTeamAbbreviation,
    string FocusTeamFullName,
    string FocusTeamRecord,
    int FocusConferenceRank,
    string FocusConference,
    string FocusStreak,
    UpcomingPrepGameDto? TonightGame,
    GameOverviewResult? LastNightGame,
    IReadOnlyList<DailySlateConcludedItemDto> RecentLeagueGames,
    IReadOnlyList<DailySlateUpcomingItemDto> UpcomingLeagueGames);

public sealed class DailyHubService(
    IDbContextFactory<ChalkboardDbContext> dbFactory,
    ChalkboardPreferences preferences,
    GamePrepService gamePrepService,
    GameOverviewService gameOverviewService,
    PbpAnalyticsService pbpAnalyticsService)
{
    public async Task<Result<DailyHubDto>> GetDailyHubAsync(
        string? teamOverride = null,
        CancellationToken cancellationToken = default)
    {
        var focusAbbr = (!string.IsNullOrWhiteSpace(teamOverride)
            ? teamOverride
            : preferences.DefaultTeamAbbreviation ?? string.Empty).Trim().ToUpperInvariant();

        var prepResult = await gamePrepService.GetOverviewAsync(focusAbbr, cancellationToken);
        if (!prepResult.TryGetValue(out var prep))
        {
            return Result.Failure<DailyHubDto>(
                prepResult.TryGetError(out var prepError)
                    ? prepError
                    : Error.Failure("DailyHub.PrepFailed", "Failed to load Game Prep overview."));
        }
        var pulse = prep.FavoritePulse;
        var season = prep.Season;

        // Find focus team's most recent concluded game (preferring one with PBP)
        var gamesRes = await gameOverviewService.GetGamesAsync(cancellationToken);
        var allGames = gamesRes.TryGetValue(out var gl) ? gl : [];

        var focusGames = allGames
            .Where(g => string.Equals(g.HomeTeamAbbreviation, focusAbbr, StringComparison.OrdinalIgnoreCase)
                        || string.Equals(g.AwayTeamAbbreviation, focusAbbr, StringComparison.OrdinalIgnoreCase))
            .ToList();

        var latestFocusGame = focusGames.FirstOrDefault(g => g.EventCount > 0) ?? focusGames.FirstOrDefault();

        GameOverviewResult? lastNightGame = null;
        if (latestFocusGame is not null)
        {
            var ovRes = await gameOverviewService.GetGameOverviewAsync(latestFocusGame.GameId, preferences.UserId, cancellationToken);
            if (ovRes.TryGetValue(out var ov))
            {
                lastNightGame = ov;
            }
        }

        var recentLeague = allGames
            .Take(12)
            .Select(g => new DailySlateConcludedItemDto(
                GameId: g.GameId,
                GameDate: g.GameDate,
                AwayTeam: g.AwayTeamAbbreviation,
                HomeTeam: g.HomeTeamAbbreviation,
                AwayScore: g.AwayScore,
                HomeScore: g.HomeScore,
                HasPbp: g.EventCount > 0,
                ClutchEvents: g.ClutchEventCount,
                InvolvesFocusTeam: string.Equals(g.HomeTeamAbbreviation, focusAbbr, StringComparison.OrdinalIgnoreCase)
                                   || string.Equals(g.AwayTeamAbbreviation, focusAbbr, StringComparison.OrdinalIgnoreCase)))
            .ToList();

        var spatialRes = !string.IsNullOrWhiteSpace(season)
            ? await pbpAnalyticsService.GetLeagueSpatialSummaryAsync(season, cancellationToken)
            : Result.Failure<LeagueSpatialSummaryDto>(Error.NotFound("DailyHub.NoSeason", "No season"));
        var spatial = spatialRes.TryGetValue(out var sp) ? sp : null;

        var todayStr = DateTime.UtcNow.AddDays(-1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);
        var upcomingScheduled = await dbContext.ScheduledGames
            .AsNoTracking()
            .Where(g => g.GameStatus == 1 && string.Compare(g.GameDate, todayStr) >= 0)
            .OrderBy(g => g.GameTimeUtc ?? g.GameDate)
            .ThenBy(g => g.GameId)
            .Take(12)
            .ToListAsync(cancellationToken);

        var upcomingLeague = upcomingScheduled
            .Select(u =>
            {
                var involves = string.Equals(u.HomeTeamAbbreviation, focusAbbr, StringComparison.OrdinalIgnoreCase)
                               || string.Equals(u.AwayTeamAbbreviation, focusAbbr, StringComparison.OrdinalIgnoreCase);

                string? mismatchBadge = null;
                if (spatial is not null)
                {
                    var awayClash = PbpSpatialEngine.BuildClash(spatial, u.AwayTeamAbbreviation, u.HomeTeamAbbreviation);
                    var homeClash = PbpSpatialEngine.BuildClash(spatial, u.HomeTeamAbbreviation, u.AwayTeamAbbreviation);
                    var best = new[] { awayClash?.BiggestEdge, homeClash?.BiggestEdge }
                        .Where(e => e is not null)
                        .OrderByDescending(e => e!.WeightedImpactPtsPer100)
                        .FirstOrDefault();
                    if (best is not null)
                    {
                        var atk = best == awayClash?.BiggestEdge ? u.AwayTeamAbbreviation : u.HomeTeamAbbreviation;
                        mismatchBadge = $"{atk} +{best.EdgeVsLeaguePct:0.0}% {best.Label}";
                    }
                }

                return new DailySlateUpcomingItemDto(
                    GameId: u.GameId,
                    GameDate: u.GameDate,
                    GameTimeUtc: u.GameTimeUtc,
                    StatusText: u.StatusText,
                    AwayTeam: u.AwayTeamAbbreviation,
                    HomeTeam: u.HomeTeamAbbreviation,
                    Broadcaster: u.Broadcaster,
                    TopMismatchBadge: mismatchBadge,
                    InvolvesFocusTeam: involves);
            })
            .ToList();

        return Result.Success(new DailyHubDto(
            Season: season,
            FocusTeamAbbreviation: focusAbbr,
            FocusTeamFullName: pulse?.FullName ?? focusAbbr,
            FocusTeamRecord: pulse is not null ? $"{pulse.SeasonWindow.Wins}-{pulse.SeasonWindow.Losses}" : "—",
            FocusConferenceRank: pulse?.ConferenceRank ?? 0,
            FocusConference: pulse?.Conference ?? string.Empty,
            FocusStreak: pulse?.CurrentStreak ?? "—",
            TonightGame: prep.NextGame,
            LastNightGame: lastNightGame,
            RecentLeagueGames: recentLeague,
            UpcomingLeagueGames: upcomingLeague));
    }
}
