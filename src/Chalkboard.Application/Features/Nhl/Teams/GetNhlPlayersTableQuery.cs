using Chalkboard.Core.Common;
using Chalkboard.Core.Nba;
using Chalkboard.Core.Nhl;
using Chalkboard.Data.Nhl;
using Mediator;

namespace Chalkboard.Application.Features.Nhl.Teams;

public sealed record NhlPlayersTableVm(
    NhlTeamHubDto? TeamHub,
    IReadOnlyList<NhlSkaterSeasonDto> Skaters,
    IReadOnlyList<NhlGoalieSeasonDto> Goalies);

public sealed record GetNhlPlayersTableQuery(
    string? SelectedTeam,
    string Search = "",
    int MinGp = 0,
    double MinToi = 0,
    IReadOnlyList<NumericStatRule>? Rules = null,
    string SortBy = "pts",
    bool SortDesc = true) : IQuery<Result<NhlPlayersTableVm>>;

public sealed class GetNhlPlayersTableQueryHandler(NhlStatsService nhlStatsService)
    : IQueryHandler<GetNhlPlayersTableQuery, Result<NhlPlayersTableVm>>
{
    public async ValueTask<Result<NhlPlayersTableVm>> Handle(
        GetNhlPlayersTableQuery query,
        CancellationToken cancellationToken)
    {
        var playersTask = nhlStatsService.GetSeasonPlayerStatsAsync(
            query.SelectedTeam, query.Search, query.MinGp, query.MinToi, query.Rules,
            query.SortBy, query.SortDesc, cancellationToken);

        NhlTeamHubDto? teamHub = null;
        if (!string.IsNullOrWhiteSpace(query.SelectedTeam))
        {
            var hubTask = nhlStatsService.GetTeamHubAsync(query.SelectedTeam, cancellationToken);
            await Task.WhenAll(playersTask, hubTask);
            if ((await hubTask).TryGetValue(out var hub))
                teamHub = hub;
        }

        var playersRes = await playersTask;
        return playersRes.Map(d => new NhlPlayersTableVm(teamHub, d.Skaters, d.Goalies));
    }
}
