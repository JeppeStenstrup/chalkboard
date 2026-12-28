using Chalkboard.Core.Common;
using Chalkboard.Core.Nba;
using Chalkboard.Data;
using Chalkboard.Data.Nba;
using Mediator;

namespace Chalkboard.Application.Features.Nba.GamePrep;

public sealed record NbaGamePrepInitVm(
    IReadOnlyList<TeamSeasonStatDto> TeamOptions,
    string SelectedTeamAbbr,
    GamePrepOverviewDto? Overview);

public sealed record GetNbaGamePrepInitQuery : IQuery<Result<NbaGamePrepInitVm>>;

public sealed class GetNbaGamePrepInitQueryHandler(
    TeamStatsService teamStatsService,
    GamePrepService gamePrepService,
    ChalkboardPreferences preferences) : IQueryHandler<GetNbaGamePrepInitQuery, Result<NbaGamePrepInitVm>>
{
    public async ValueTask<Result<NbaGamePrepInitVm>> Handle(
        GetNbaGamePrepInitQuery query,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<TeamSeasonStatDto> teamOptions = [];
        var teamsRes = await teamStatsService.QueryTeamStatsAsync(new TeamStatsQuery(), cancellationToken);
        if (teamsRes.TryGetValue(out var ts))
            teamOptions = ts.Teams.OrderBy(t => t.Abbreviation, StringComparer.OrdinalIgnoreCase).ToList();

        var selected = preferences.DefaultTeamAbbreviation
            ?? teamOptions.FirstOrDefault()?.Abbreviation
            ?? string.Empty;

        var overviewRes = await gamePrepService.GetOverviewAsync(selected, cancellationToken);
        return overviewRes.Map(ov => new NbaGamePrepInitVm(teamOptions, selected, ov));
    }
}

public sealed record GetNbaGamePrepOverviewQuery(string TeamAbbreviation) : IQuery<Result<GamePrepOverviewDto>>;

public sealed class GetNbaGamePrepOverviewQueryHandler(GamePrepService gamePrepService)
    : IQueryHandler<GetNbaGamePrepOverviewQuery, Result<GamePrepOverviewDto>>
{
    public async ValueTask<Result<GamePrepOverviewDto>> Handle(
        GetNbaGamePrepOverviewQuery query,
        CancellationToken cancellationToken) =>
        await gamePrepService.GetOverviewAsync(query.TeamAbbreviation, cancellationToken);
}
