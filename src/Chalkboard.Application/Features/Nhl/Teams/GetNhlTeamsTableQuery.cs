using Chalkboard.Core.Common;
using Chalkboard.Data.Nhl;
using Mediator;

namespace Chalkboard.Application.Features.Nhl.Teams;

public sealed record NhlTeamsTableVm(
    IReadOnlyList<NhlTeamRowDto> TeamRows,
    NhlTeamsSummaryMetrics Summary);

public sealed record GetNhlTeamsTableQuery(
    string Conference = "All",
    string Division = "All",
    string Search = "",
    string SortBy = "pts",
    bool SortDesc = true) : IQuery<Result<NhlTeamsTableVm>>;

public sealed class GetNhlTeamsTableQueryHandler(NhlStatsService nhlStatsService)
    : IQueryHandler<GetNhlTeamsTableQuery, Result<NhlTeamsTableVm>>
{
    public async ValueTask<Result<NhlTeamsTableVm>> Handle(
        GetNhlTeamsTableQuery query,
        CancellationToken cancellationToken)
    {
        var result = await nhlStatsService.QueryTeamStatsAsync(
            query.Conference, query.Division, query.Search, query.SortBy, query.SortDesc, cancellationToken);

        return result.Map(rows => new NhlTeamsTableVm(rows, NhlTeamsSummaryMetrics.FromRows(rows)));
    }
}
