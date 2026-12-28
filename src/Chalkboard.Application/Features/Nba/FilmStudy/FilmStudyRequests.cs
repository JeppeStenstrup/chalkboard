using Chalkboard.Core.Common;
using Chalkboard.Core.Playbook;
using Chalkboard.Data;
using Chalkboard.Data.Nba;
using Chalkboard.Data.Playbook;
using Mediator;

namespace Chalkboard.Application.Features.Nba.FilmStudy;

public sealed record FilmStudyInitVm(
    IReadOnlyList<PlayTagOption> PlayOptions,
    Dictionary<string, PlaybookPlay> PlaysBySlug,
    IReadOnlyList<FilmGameSummary> Games,
    string? SelectedGameId,
    GameTimelineResult? Timeline,
    IReadOnlyList<PossessionTagDto> TaggedLog);

public sealed record GetFilmStudyInitQuery(
    int? UserId,
    string? GameIdSlug,
    string LogSearch,
    int? LogPlayFilterId) : IQuery<Result<FilmStudyInitVm>>;

public sealed class GetFilmStudyInitQueryHandler(
    FilmStudyService filmStudyService,
    PlaybookService playbookService,
    ChalkboardPreferences preferences) : IQueryHandler<GetFilmStudyInitQuery, Result<FilmStudyInitVm>>
{
    public async ValueTask<Result<FilmStudyInitVm>> Handle(
        GetFilmStudyInitQuery query,
        CancellationToken cancellationToken)
    {
        var playOptTask = filmStudyService.GetPlayOptionsAsync(cancellationToken);
        var allPlaysTask = playbookService.GetAllPlaysAsync(cancellationToken);
        var gamesTask = filmStudyService.GetGamesAsync(query.UserId, cancellationToken);
        var logTask = filmStudyService.SearchTaggedPossessionsAsync(query.UserId, query.LogSearch, query.LogPlayFilterId, cancellationToken);

        await Task.WhenAll(playOptTask, allPlaysTask, gamesTask, logTask);

        var gamesRes = await gamesTask;
        if (!gamesRes.TryGetValue(out var games))
            return Result.Failure<FilmStudyInitVm>(
                gamesRes.TryGetError(out var err) ? err : Error.Failure("FilmStudy.Games", "Failed to load games."));

        var playOptions = (await playOptTask).TryGetValue(out var po) ? po : [];
        var playsBySlug = (await allPlaysTask).TryGetValue(out var ap)
            ? ap.ToDictionary(p => p.Slug, StringComparer.OrdinalIgnoreCase)
            : new Dictionary<string, PlaybookPlay>(StringComparer.OrdinalIgnoreCase);
        var taggedLog = (await logTask).TryGetValue(out var tl) ? tl : [];

        string? selectedGameId = null;
        GameTimelineResult? timeline = null;
        if (games.Count > 0)
        {
            var preferredGame = (!string.IsNullOrWhiteSpace(query.GameIdSlug)
                    ? games.FirstOrDefault(g => string.Equals(g.GameId, query.GameIdSlug, StringComparison.OrdinalIgnoreCase))
                    : null)
                ?? games.FirstOrDefault(g =>
                    string.Equals(g.HomeTeamAbbreviation, preferences.DefaultTeamAbbreviation, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(g.AwayTeamAbbreviation, preferences.DefaultTeamAbbreviation, StringComparison.OrdinalIgnoreCase))
                ?? games[0];
            selectedGameId = preferredGame.GameId;

            var tlRes = await filmStudyService.GetGameTimelineAsync(selectedGameId, query.UserId, cancellationToken);
            if (tlRes.TryGetError(out var tlErr))
                return Result.Failure<FilmStudyInitVm>(tlErr);
            if (tlRes.TryGetValue(out var loadedTl))
                timeline = loadedTl;
        }

        return Result.Success(new FilmStudyInitVm(playOptions, playsBySlug, games, selectedGameId, timeline, taggedLog));
    }
}

public sealed record GetFilmStudyTimelineQuery(string GameId, int? UserId) : IQuery<Result<GameTimelineResult>>;

public sealed class GetFilmStudyTimelineQueryHandler(FilmStudyService filmStudyService)
    : IQueryHandler<GetFilmStudyTimelineQuery, Result<GameTimelineResult>>
{
    public async ValueTask<Result<GameTimelineResult>> Handle(
        GetFilmStudyTimelineQuery query,
        CancellationToken cancellationToken) =>
        await filmStudyService.GetGameTimelineAsync(query.GameId, query.UserId, cancellationToken);
}

public sealed record SearchFilmTagsQuery(
    int? UserId,
    string? Search,
    int? PlayDefinitionId) : IQuery<Result<IReadOnlyList<PossessionTagDto>>>;

public sealed class SearchFilmTagsQueryHandler(FilmStudyService filmStudyService)
    : IQueryHandler<SearchFilmTagsQuery, Result<IReadOnlyList<PossessionTagDto>>>
{
    public async ValueTask<Result<IReadOnlyList<PossessionTagDto>>> Handle(
        SearchFilmTagsQuery query,
        CancellationToken cancellationToken) =>
        await filmStudyService.SearchTaggedPossessionsAsync(query.UserId, query.Search, query.PlayDefinitionId, cancellationToken);
}

public sealed record AddPossessionTagCommand(
    int? UserId,
    string GameId,
    int ActionNumber,
    int? PlayDefinitionId,
    string TagLabel,
    string Notes) : ICommand<Result<PossessionTagDto>>;

public sealed class AddPossessionTagCommandHandler(FilmStudyService filmStudyService)
    : ICommandHandler<AddPossessionTagCommand, Result<PossessionTagDto>>
{
    public async ValueTask<Result<PossessionTagDto>> Handle(
        AddPossessionTagCommand command,
        CancellationToken cancellationToken) =>
        await filmStudyService.AddPossessionTagAsync(
            command.UserId,
            command.GameId,
            command.ActionNumber,
            command.PlayDefinitionId,
            command.TagLabel,
            command.Notes,
            cancellationToken);
}

public sealed record DeletePossessionTagCommand(int? UserId, long TagId) : ICommand<Result>;

public sealed class DeletePossessionTagCommandHandler(FilmStudyService filmStudyService)
    : ICommandHandler<DeletePossessionTagCommand, Result>
{
    public async ValueTask<Result> Handle(
        DeletePossessionTagCommand command,
        CancellationToken cancellationToken) =>
        await filmStudyService.DeletePossessionTagAsync(command.UserId, command.TagId, cancellationToken);
}
