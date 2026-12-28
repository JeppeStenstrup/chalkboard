using Chalkboard.Core.Common;
using Chalkboard.Data;
using Chalkboard.Data.Nba;
using Mediator;

namespace Chalkboard.Application.Features.Nba.PlayTypes;

public sealed record PlayTypesInitVm(
    IReadOnlyList<PlayTypeEntityOption> Entities,
    string? SelectedEntityKey,
    PlayTypeBreakdownResult? Breakdown);

public sealed record GetPlayTypesInitQuery : IQuery<Result<PlayTypesInitVm>>;

public sealed class GetPlayTypesInitQueryHandler(
    PlayTypePairingService playTypeService,
    ChalkboardPreferences preferences) : IQueryHandler<GetPlayTypesInitQuery, Result<PlayTypesInitVm>>
{
    public async ValueTask<Result<PlayTypesInitVm>> Handle(
        GetPlayTypesInitQuery query,
        CancellationToken cancellationToken)
    {
        var entitiesRes = await playTypeService.GetEntitiesAsync(cancellationToken);
        if (!entitiesRes.TryGetValue(out var entities))
            return Result.Failure<PlayTypesInitVm>(
                entitiesRes.TryGetError(out var err) ? err : Error.Failure("PlayTypes.Entities", "Failed to load play-type entities."));

        if (entities.Count == 0)
            return Result.Success(new PlayTypesInitVm(entities, null, null));

        var initial = preferences.HasFavoriteTeam
            ? (entities.FirstOrDefault(e =>
                    string.Equals(e.EntityType, "team", StringComparison.OrdinalIgnoreCase)
                    && string.Equals(e.TeamAbbreviation, preferences.DefaultTeamAbbreviation, StringComparison.OrdinalIgnoreCase))
                ?? entities.FirstOrDefault(e =>
                    string.Equals(e.TeamAbbreviation, preferences.DefaultTeamAbbreviation, StringComparison.OrdinalIgnoreCase))
                ?? entities[0])
            : entities[0];

        var breakdownRes = await playTypeService.GetBreakdownAsync(initial, cancellationToken);
        return breakdownRes.Map(b => new PlayTypesInitVm(entities, initial.Key, b));
    }
}

public sealed record GetPlayTypeBreakdownQuery(PlayTypeEntityOption Entity) : IQuery<Result<PlayTypeBreakdownResult>>;

public sealed class GetPlayTypeBreakdownQueryHandler(PlayTypePairingService playTypeService)
    : IQueryHandler<GetPlayTypeBreakdownQuery, Result<PlayTypeBreakdownResult>>
{
    public async ValueTask<Result<PlayTypeBreakdownResult>> Handle(
        GetPlayTypeBreakdownQuery query,
        CancellationToken cancellationToken) =>
        await playTypeService.GetBreakdownAsync(query.Entity, cancellationToken);
}
