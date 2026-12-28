using Chalkboard.Core.Common;
using Chalkboard.Data.Nhl;
using Mediator;

namespace Chalkboard.Application.Features.Nhl.FilmStudy;

public sealed record NhlFilmStudyInitVm(
    IReadOnlyList<NhlFilmGameSummary> Games,
    IReadOnlyList<NhlMomentTagDto> TaggedMoments,
    string? SelectedGameId,
    NhlFilmTimelineResult? Timeline);

public sealed record GetNhlFilmStudyInitQuery(
    int? UserId,
    string? InitialGameId) : IQuery<Result<NhlFilmStudyInitVm>>;

public sealed class GetNhlFilmStudyInitQueryHandler(NhlFilmStudyService filmStudyService)
    : IQueryHandler<GetNhlFilmStudyInitQuery, Result<NhlFilmStudyInitVm>>
{
    public async ValueTask<Result<NhlFilmStudyInitVm>> Handle(
        GetNhlFilmStudyInitQuery query,
        CancellationToken cancellationToken)
    {
        var gamesRes = await filmStudyService.GetGamesWithPbpAsync(query.UserId, cancellationToken);
        if (gamesRes.TryGetError(out var gamesErr))
            return Result.Failure<NhlFilmStudyInitVm>(gamesErr);

        var games = gamesRes.TryGetValue(out var loadedGames) ? loadedGames : [];
        var taggedRes = await filmStudyService.GetTaggedMomentsAsync(query.UserId, ct: cancellationToken);
        var tagged = taggedRes.TryGetValue(out var loadedTagged) ? loadedTagged : [];

        var selectedGameId = !string.IsNullOrWhiteSpace(query.InitialGameId)
            && games.Any(g => string.Equals(g.GameId, query.InitialGameId, StringComparison.OrdinalIgnoreCase))
            ? query.InitialGameId
            : games.FirstOrDefault()?.GameId;

        NhlFilmTimelineResult? timeline = null;
        if (!string.IsNullOrWhiteSpace(selectedGameId))
        {
            var tlRes = await filmStudyService.GetGameTimelineAsync(selectedGameId, query.UserId, cancellationToken);
            if (tlRes.TryGetValue(out var loadedTl))
                timeline = loadedTl;
        }

        return Result.Success(new NhlFilmStudyInitVm(games, tagged, selectedGameId, timeline));
    }
}

public sealed record GetNhlFilmTimelineQuery(string GameId, int? UserId) : IQuery<Result<NhlFilmTimelineResult>>;

public sealed class GetNhlFilmTimelineQueryHandler(NhlFilmStudyService filmStudyService)
    : IQueryHandler<GetNhlFilmTimelineQuery, Result<NhlFilmTimelineResult>>
{
    public async ValueTask<Result<NhlFilmTimelineResult>> Handle(
        GetNhlFilmTimelineQuery query,
        CancellationToken cancellationToken) =>
        await filmStudyService.GetGameTimelineAsync(query.GameId, query.UserId, cancellationToken);
}

public sealed record GetNhlTaggedMomentsQuery(
    int? UserId,
    string? Search = null) : IQuery<Result<IReadOnlyList<NhlMomentTagDto>>>;

public sealed class GetNhlTaggedMomentsQueryHandler(NhlFilmStudyService filmStudyService)
    : IQueryHandler<GetNhlTaggedMomentsQuery, Result<IReadOnlyList<NhlMomentTagDto>>>
{
    public async ValueTask<Result<IReadOnlyList<NhlMomentTagDto>>> Handle(
        GetNhlTaggedMomentsQuery query,
        CancellationToken cancellationToken) =>
        await filmStudyService.GetTaggedMomentsAsync(query.UserId, query.Search, cancellationToken);
}

public sealed record SaveNhlMomentTagCommand(
    int? UserId,
    string GameId,
    int EventId,
    string TagLabel,
    string Notes) : ICommand<Result<NhlMomentTagDto>>;

public sealed class SaveNhlMomentTagCommandHandler(NhlFilmStudyService filmStudyService)
    : ICommandHandler<SaveNhlMomentTagCommand, Result<NhlMomentTagDto>>
{
    public async ValueTask<Result<NhlMomentTagDto>> Handle(
        SaveNhlMomentTagCommand command,
        CancellationToken cancellationToken) =>
        await filmStudyService.SaveTagAsync(
            command.UserId,
            command.GameId,
            command.EventId,
            command.TagLabel,
            command.Notes,
            cancellationToken);
}

public sealed record DeleteNhlMomentTagCommand(int? UserId, long TagId) : ICommand<Result>;

public sealed class DeleteNhlMomentTagCommandHandler(NhlFilmStudyService filmStudyService)
    : ICommandHandler<DeleteNhlMomentTagCommand, Result>
{
    public async ValueTask<Result> Handle(
        DeleteNhlMomentTagCommand command,
        CancellationToken cancellationToken) =>
        await filmStudyService.DeleteTagAsync(command.UserId, command.TagId, cancellationToken);
}
