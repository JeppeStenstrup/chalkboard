using Chalkboard.Core.Common;
using Chalkboard.Core.Dna;
using Chalkboard.Core.Nba;
using Chalkboard.Data;
using Chalkboard.Data.Dna;
using Chalkboard.Data.Nba;
using Chalkboard.Data.Nhl;
using Mediator;

namespace Chalkboard.Application.Features.Home;

public sealed record GetHomeSlateQuery(
    SportKind Sport,
    string? DateQuery) : IQuery<Result<TonightSlateDto>>;

public sealed class GetHomeSlateQueryHandler(TeamDnaService dnaService)
    : IQueryHandler<GetHomeSlateQuery, Result<TonightSlateDto>>
{
    public async ValueTask<Result<TonightSlateDto>> Handle(
        GetHomeSlateQuery query,
        CancellationToken cancellationToken) =>
        await dnaService.GetTonightSlateAsync(query.Sport, query.DateQuery, cancellationToken);
}

public sealed record ArchiveGameRowDto(
    string GameId,
    string AwayTeam,
    string HomeTeam,
    int? AwayScore,
    int? HomeScore,
    string DateLabel,
    string? SubTimeLabel,
    string? Season,
    bool IsUpcoming,
    bool HasPbp,
    int EventCount,
    int ClutchEventCount,
    string? Broadcaster,
    string? ArenaLabel,
    bool IsFavorite)
{
    public bool AwayWon => !IsUpcoming && AwayScore.HasValue && HomeScore.HasValue && AwayScore > HomeScore;
    public bool HomeWon => !IsUpcoming && AwayScore.HasValue && HomeScore.HasValue && HomeScore > AwayScore;
}

public sealed record GamesArchiveVm(
    IReadOnlyList<ArchiveGameRowDto> ConcludedRows,
    IReadOnlyList<ArchiveGameRowDto> UpcomingRows,
    IReadOnlyList<string> Seasons);

public sealed record GetGamesArchiveQuery(SportKind Sport) : IQuery<Result<GamesArchiveVm>>;

public sealed class GetGamesArchiveQueryHandler(
    GameOverviewService nbaOverviewService,
    NhlAnalyticsService nhlAnalyticsService,
    ChalkboardPreferences preferences) : IQueryHandler<GetGamesArchiveQuery, Result<GamesArchiveVm>>
{
    public async ValueTask<Result<GamesArchiveVm>> Handle(
        GetGamesArchiveQuery query,
        CancellationToken cancellationToken)
    {
        var fav = query.Sport == SportKind.Nhl
            ? preferences.DefaultNhlTeamAbbreviation
            : preferences.DefaultTeamAbbreviation;

        if (query.Sport == SportKind.Nhl)
        {
            var res = await nhlAnalyticsService.GetGamesListWithCountsAsync(cancellationToken);
            return res.Map(data =>
            {
                var upcoming = data.Upcoming.Select(g => new ArchiveGameRowDto(
                    g.GameId,
                    g.AwayTeamAbbreviation,
                    g.HomeTeamAbbreviation,
                    null,
                    null,
                    GameTimeFormatter.FormatGameDate(g.GameTimeUtc, g.GameDate, preferences.TimeZoneId, preferences.DateFormat),
                    GameTimeFormatter.FormatTipoff(g.GameTimeUtc, g.StatusText, preferences.TimeZoneId, preferences.Use24HourClock),
                    null,
                    IsUpcoming: true,
                    HasPbp: false,
                    EventCount: 0,
                    ClutchEventCount: 0,
                    Broadcaster: null,
                    ArenaLabel: g.ArenaName,
                    IsFavorite: IsTeamMatch(g.AwayTeamAbbreviation, fav) || IsTeamMatch(g.HomeTeamAbbreviation, fav))).ToList();

                var concluded = data.Concluded.Select(g => new ArchiveGameRowDto(
                    g.GameId,
                    g.AwayTeamAbbreviation,
                    g.HomeTeamAbbreviation,
                    g.AwayScore,
                    g.HomeScore,
                    GameTimeFormatter.FormatGameDate(g.GameTimeUtc, g.GameDate, preferences.TimeZoneId, preferences.DateFormat),
                    null,
                    g.Season,
                    IsUpcoming: false,
                    HasPbp: data.PbpEventCounts.TryGetValue(g.GameId, out var evCnt) && evCnt > 0,
                    EventCount: evCnt,
                    ClutchEventCount: 0,
                    Broadcaster: g.Broadcaster,
                    ArenaLabel: g.ArenaName,
                    IsFavorite: IsTeamMatch(g.AwayTeamAbbreviation, fav) || IsTeamMatch(g.HomeTeamAbbreviation, fav))).ToList();

                return new GamesArchiveVm(concluded, upcoming, ["All"]);
            });
        }

        var gamesTask = nbaOverviewService.GetGamesAsync(cancellationToken);
        var upcomingTask = nbaOverviewService.GetUpcomingGamesAsync(cancellationToken);
        await Task.WhenAll(gamesTask, upcomingTask);

        var gamesRes = await gamesTask;
        if (gamesRes.TryGetError(out var err))
            return Result.Failure<GamesArchiveVm>(err);

        var games = gamesRes.TryGetValue(out var gList) ? gList : [];
        var nbaUpcoming = (await upcomingTask).TryGetValue(out var uList) ? uList : [];

        List<string> seasons = ["All", .. games.Select(g => g.Season).Distinct(StringComparer.OrdinalIgnoreCase).OrderByDescending(s => s)];

        var concludedRows = games.Select(g => new ArchiveGameRowDto(
            g.GameId,
            g.AwayTeamAbbreviation,
            g.HomeTeamAbbreviation,
            g.AwayScore,
            g.HomeScore,
            GameTimeFormatter.FormatDate(g.GameDate, preferences.DateFormat),
            null,
            g.Season,
            IsUpcoming: false,
            HasPbp: g.EventCount > 0,
            EventCount: g.EventCount,
            ClutchEventCount: g.ClutchEventCount,
            Broadcaster: null,
            ArenaLabel: null,
            IsFavorite: IsTeamMatch(g.AwayTeamAbbreviation, fav) || IsTeamMatch(g.HomeTeamAbbreviation, fav))).ToList();

        var upcomingRows = nbaUpcoming.Select(u => new ArchiveGameRowDto(
            u.GameId,
            u.AwayTeamAbbreviation,
            u.HomeTeamAbbreviation,
            null,
            null,
            GameTimeFormatter.FormatGameDate(u.GameTimeUtc, u.GameDate, preferences.TimeZoneId, preferences.DateFormat),
            GameTimeFormatter.FormatTipoff(u.GameTimeUtc, u.StatusText, preferences.TimeZoneId, preferences.Use24HourClock),
            u.Season,
            IsUpcoming: true,
            HasPbp: false,
            EventCount: 0,
            ClutchEventCount: 0,
            Broadcaster: u.Broadcaster,
            ArenaLabel: u.ArenaCity,
            IsFavorite: IsTeamMatch(u.AwayTeamAbbreviation, fav) || IsTeamMatch(u.HomeTeamAbbreviation, fav))).ToList();

        return Result.Success(new GamesArchiveVm(concludedRows, upcomingRows, seasons));
    }

    private static bool IsTeamMatch(string abbr, string? fav) =>
        !string.IsNullOrWhiteSpace(fav) && string.Equals(abbr, fav, StringComparison.OrdinalIgnoreCase);
}
