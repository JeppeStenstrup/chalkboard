using Chalkboard.Core.Common;
using Chalkboard.Core.Nba;
using Chalkboard.Data;
using Chalkboard.Data.Nba;
using Mediator;

namespace Chalkboard.Application.Features.Nba.PlayerStats;

public sealed record PlayerStatsInitVm(
    PlayerStatsFilterOptions Options,
    string? ResolvedSelectedTeam,
    TeamStatsQueryResult TeamResult,
    LeagueSpatialSummaryDto? LeagueSpatial,
    PlayerStatsQueryResult PlayerResult,
    TeamHubDto? TeamHub);

public sealed record GetPlayerStatsInitQuery(
    string? TeamSlug,
    string? SelectedTeam,
    bool AppliedDefaultTeam,
    string TopMode,
    string SelectedConference,
    string SelectedDivision,
    string TeamSearchTerm,
    string TeamSortBy,
    bool TeamSortDescending,
    string SearchTerm,
    int MinGp,
    double MinMinutes,
    IReadOnlyList<NumericStatRule> Rules,
    string SortBy,
    bool SortDescending) : IQuery<Result<PlayerStatsInitVm>>;

public sealed class GetPlayerStatsInitQueryHandler(
    PlayerStatsService playerStatsService,
    TeamStatsService teamStatsService,
    TeamHubService teamHubService,
    PbpAnalyticsService pbpAnalyticsService,
    ChalkboardPreferences preferences) : IQueryHandler<GetPlayerStatsInitQuery, Result<PlayerStatsInitVm>>
{
    public async ValueTask<Result<PlayerStatsInitVm>> Handle(
        GetPlayerStatsInitQuery query,
        CancellationToken cancellationToken)
    {
        var optResult = await playerStatsService.GetFilterOptionsAsync(cancellationToken);
        if (!optResult.TryGetValue(out var options))
            return Result.Failure<PlayerStatsInitVm>(
                optResult.TryGetError(out var err) ? err : Error.Failure("PlayerStats.Options", "Failed to load player stats options."));

        var resolvedTeam = query.SelectedTeam;
        if (!query.AppliedDefaultTeam && options.Teams.Count > 0 && string.IsNullOrWhiteSpace(query.TeamSlug))
        {
            var hasDefault = options.Teams.Any(t =>
                string.Equals(t.Abbreviation, preferences.DefaultTeamAbbreviation, StringComparison.OrdinalIgnoreCase));
            if (hasDefault)
                resolvedTeam = preferences.DefaultTeamAbbreviation;
        }

        var teamTask = teamStatsService.QueryTeamStatsAsync(new TeamStatsQuery(
            Conference: query.SelectedConference,
            Division: query.SelectedDivision,
            SearchTerm: query.TeamSearchTerm,
            SortBy: query.TeamSortBy,
            SortDescending: query.TeamSortDescending), cancellationToken);

        var spatialTask = !string.IsNullOrWhiteSpace(options.Season)
            ? pbpAnalyticsService.GetLeagueSpatialSummaryAsync(options.Season, cancellationToken)
            : Task.FromResult(Result.Failure<LeagueSpatialSummaryDto>(Error.NotFound("Nba.NoSeason", "No season.")));

        var playersTask = playerStatsService.QuerySeasonStatsAsync(new PlayerStatsQuery(
            TeamAbbreviation: resolvedTeam,
            SearchTerm: query.SearchTerm,
            MinGamesPlayed: query.MinGp > 0 ? query.MinGp : null,
            MinMinutesPerGame: query.MinMinutes > 0 ? query.MinMinutes : null,
            NumericRules: query.Rules,
            SortBy: query.SortBy,
            SortDescending: query.SortDescending), cancellationToken);

        var hubTask = query.TopMode == "players" && !string.IsNullOrWhiteSpace(resolvedTeam)
            ? teamHubService.GetTeamHubAsync(resolvedTeam, cancellationToken)
            : Task.FromResult(Result.Failure<TeamHubDto>(Error.NotFound("Nba.NoTeam", "No team.")));

        await Task.WhenAll(teamTask, spatialTask, playersTask, hubTask);

        var teamRes = await teamTask;
        if (!teamRes.TryGetValue(out var teamData))
            return Result.Failure<PlayerStatsInitVm>(
                teamRes.TryGetError(out var tErr) ? tErr : Error.Failure("TeamStats.Query", "Failed to query team stats."));

        var playersRes = await playersTask;
        if (!playersRes.TryGetValue(out var playerData))
            return Result.Failure<PlayerStatsInitVm>(
                playersRes.TryGetError(out var pErr) ? pErr : Error.Failure("PlayerStats.Query", "Failed to query player stats."));

        var spatial = (await spatialTask).TryGetValue(out var sp) ? sp : null;
        var hub = (await hubTask).TryGetValue(out var h) ? h : null;

        return Result.Success(new PlayerStatsInitVm(options, resolvedTeam, teamData, spatial, playerData, hub));
    }
}

public sealed record GetNbaTeamsTableQuery(
    string Conference,
    string Division,
    string SearchTerm,
    string SortBy,
    bool SortDescending) : IQuery<Result<TeamStatsQueryResult>>;

public sealed class GetNbaTeamsTableQueryHandler(TeamStatsService teamStatsService)
    : IQueryHandler<GetNbaTeamsTableQuery, Result<TeamStatsQueryResult>>
{
    public async ValueTask<Result<TeamStatsQueryResult>> Handle(
        GetNbaTeamsTableQuery query,
        CancellationToken cancellationToken) =>
        await teamStatsService.QueryTeamStatsAsync(new TeamStatsQuery(
            Conference: query.Conference,
            Division: query.Division,
            SearchTerm: query.SearchTerm,
            SortBy: query.SortBy,
            SortDescending: query.SortDescending), cancellationToken);
}

public sealed record NbaPlayersTableVm(
    PlayerStatsQueryResult Players,
    TeamHubDto? TeamHub);

public sealed record GetNbaPlayersTableQuery(
    string TopMode,
    string? SelectedTeam,
    string SearchTerm,
    int MinGp,
    double MinMinutes,
    IReadOnlyList<NumericStatRule> Rules,
    string SortBy,
    bool SortDescending) : IQuery<Result<NbaPlayersTableVm>>;

public sealed class GetNbaPlayersTableQueryHandler(
    PlayerStatsService playerStatsService,
    TeamHubService teamHubService) : IQueryHandler<GetNbaPlayersTableQuery, Result<NbaPlayersTableVm>>
{
    public async ValueTask<Result<NbaPlayersTableVm>> Handle(
        GetNbaPlayersTableQuery query,
        CancellationToken cancellationToken)
    {
        var playersTask = playerStatsService.QuerySeasonStatsAsync(new PlayerStatsQuery(
            TeamAbbreviation: query.SelectedTeam,
            SearchTerm: query.SearchTerm,
            MinGamesPlayed: query.MinGp > 0 ? query.MinGp : null,
            MinMinutesPerGame: query.MinMinutes > 0 ? query.MinMinutes : null,
            NumericRules: query.Rules,
            SortBy: query.SortBy,
            SortDescending: query.SortDescending), cancellationToken);

        TeamHubDto? hub = null;
        if (query.TopMode == "players" && !string.IsNullOrWhiteSpace(query.SelectedTeam))
        {
            var hubTask = teamHubService.GetTeamHubAsync(query.SelectedTeam, cancellationToken);
            await Task.WhenAll(playersTask, hubTask);
            if ((await hubTask).TryGetValue(out var h))
                hub = h;
        }

        var playersRes = await playersTask;
        return playersRes.Map(p => new NbaPlayersTableVm(p, hub));
    }
}
