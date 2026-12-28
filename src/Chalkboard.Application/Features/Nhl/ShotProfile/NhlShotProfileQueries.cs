using Chalkboard.Core.Common;
using Chalkboard.Core.Nhl;
using Chalkboard.Data.Nhl;
using Mediator;

namespace Chalkboard.Application.Features.Nhl.ShotProfile;

public sealed record GetNhlShotProfileEntitiesQuery : IQuery<Result<IReadOnlyList<NhlShotProfileEntityOption>>>;

public sealed class GetNhlShotProfileEntitiesQueryHandler(NhlStatsService nhlStatsService)
    : IQueryHandler<GetNhlShotProfileEntitiesQuery, Result<IReadOnlyList<NhlShotProfileEntityOption>>>
{
    public async ValueTask<Result<IReadOnlyList<NhlShotProfileEntityOption>>> Handle(
        GetNhlShotProfileEntitiesQuery query,
        CancellationToken cancellationToken) =>
        await nhlStatsService.GetShotProfileEntitiesAsync(cancellationToken);
}

public sealed record GetNhlShotProfileBreakdownQuery(NhlShotProfileEntityOption Entity)
    : IQuery<Result<NhlShotProfileBreakdownDto>>;

public sealed class GetNhlShotProfileBreakdownQueryHandler(NhlStatsService nhlStatsService)
    : IQueryHandler<GetNhlShotProfileBreakdownQuery, Result<NhlShotProfileBreakdownDto>>
{
    public async ValueTask<Result<NhlShotProfileBreakdownDto>> Handle(
        GetNhlShotProfileBreakdownQuery query,
        CancellationToken cancellationToken) =>
        await nhlStatsService.GetShotProfileBreakdownAsync(query.Entity, cancellationToken);
}
