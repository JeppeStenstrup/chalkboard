using Chalkboard.Core.Common;
using Chalkboard.Core.Nhl;
using Chalkboard.Data.Entities;
using Chalkboard.Data.Nhl;
using Mediator;

namespace Chalkboard.Application.Features.Nhl.ShotCharts;

public sealed record NhlShotChartsInitVm(
    IReadOnlyList<NhlTeamEntity> Teams,
    IReadOnlyList<NhlSkaterSeasonDto> Skaters,
    NhlShotChartResultDto? ShotsResult);

public sealed record GetNhlShotChartsInitQuery(string? SelectedTeam) : IQuery<Result<NhlShotChartsInitVm>>;

public sealed class GetNhlShotChartsInitQueryHandler(
    NhlAnalyticsService nhlAnalyticsService,
    NhlStatsService nhlStatsService) : IQueryHandler<GetNhlShotChartsInitQuery, Result<NhlShotChartsInitVm>>
{
    public async ValueTask<Result<NhlShotChartsInitVm>> Handle(
        GetNhlShotChartsInitQuery query,
        CancellationToken cancellationToken)
    {
        var teamsTask = nhlAnalyticsService.GetTeamsAsync(cancellationToken);
        var skatersTask = nhlStatsService.GetSeasonPlayerStatsAsync(query.SelectedTeam, ct: cancellationToken);
        var shotsTask = nhlAnalyticsService.GetShotsAsync(teamAbbr: query.SelectedTeam, ct: cancellationToken);

        await Task.WhenAll(teamsTask, skatersTask, shotsTask);

        var teams = (await teamsTask).TryGetValue(out var loadedTeams)
            ? loadedTeams.OrderBy(t => t.FullName).ToList()
            : [];
        var skaters = (await skatersTask).TryGetValue(out var loadedPlayers)
            ? loadedPlayers.Skaters
            : [];
        var shots = (await shotsTask).TryGetValue(out var loadedShots)
            ? loadedShots
            : null;

        return Result.Success(new NhlShotChartsInitVm(teams, skaters, shots));
    }
}

public sealed record GetNhlShotChartSkatersQuery(string? TeamAbbreviation)
    : IQuery<Result<IReadOnlyList<NhlSkaterSeasonDto>>>;

public sealed class GetNhlShotChartSkatersQueryHandler(NhlStatsService nhlStatsService)
    : IQueryHandler<GetNhlShotChartSkatersQuery, Result<IReadOnlyList<NhlSkaterSeasonDto>>>
{
    public async ValueTask<Result<IReadOnlyList<NhlSkaterSeasonDto>>> Handle(
        GetNhlShotChartSkatersQuery query,
        CancellationToken cancellationToken)
    {
        var res = await nhlStatsService.GetSeasonPlayerStatsAsync(query.TeamAbbreviation, ct: cancellationToken);
        return res.Map(d => d.Skaters);
    }
}

public sealed record GetNhlShotsQuery(
    string? TeamAbbreviation = null,
    int? PlayerId = null,
    string? ShotType = null,
    bool? GoalsOnly = null,
    string? Strength = null,
    string? DangerZone = null) : IQuery<Result<NhlShotChartResultDto>>;

public sealed class GetNhlShotsQueryHandler(NhlAnalyticsService nhlAnalyticsService)
    : IQueryHandler<GetNhlShotsQuery, Result<NhlShotChartResultDto>>
{
    public async ValueTask<Result<NhlShotChartResultDto>> Handle(
        GetNhlShotsQuery query,
        CancellationToken cancellationToken) =>
        await nhlAnalyticsService.GetShotsAsync(
            query.TeamAbbreviation,
            query.PlayerId,
            query.ShotType,
            query.GoalsOnly,
            query.Strength,
            query.DangerZone,
            cancellationToken);
}
