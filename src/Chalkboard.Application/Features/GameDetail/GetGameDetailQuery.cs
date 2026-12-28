using Chalkboard.Core.Common;
using Chalkboard.Core.Dna;
using Chalkboard.Core.Nba;
using Chalkboard.Data.Dna;
using Chalkboard.Data.Nba;
using Chalkboard.Data.Nhl;
using Mediator;

namespace Chalkboard.Application.Features.GameDetail;

public sealed record GameDetailVm(
    UnifiedGameDetailDto? Detail,
    MatchupBlueprintDto? NbaBlueprint,
    GameOverviewResult? NbaOverview,
    UpcomingMatchupPreviewResult? NbaUpcomingPreview,
    NhlGameDetailDto? NhlDetail,
    NhlGameOverviewResult? NhlOverview,
    NhlUpcomingMatchupPreviewResult? NhlUpcomingPreview,
    string? WarningError);

public sealed record GetGameDetailQuery(
    string GameId,
    SportKind Sport,
    int? CurrentUserId) : IQuery<Result<GameDetailVm>>;

public sealed class GetGameDetailQueryHandler(
    TeamDnaService dnaService,
    MatchupBlueprintService blueprintService,
    GameOverviewService nbaOverviewService,
    NhlAnalyticsService nhlAnalytics,
    NhlGameOverviewService nhlOverviewService) : IQueryHandler<GetGameDetailQuery, Result<GameDetailVm>>
{
    public async ValueTask<Result<GameDetailVm>> Handle(
        GetGameDetailQuery query,
        CancellationToken cancellationToken)
    {
        UnifiedGameDetailDto? detail = null;
        string? warningError = null;

        var res = await dnaService.GetUnifiedGameAsync(query.Sport, query.GameId, cancellationToken);
        if (res.TryGetValue(out var d))
            detail = d;
        else if (res.TryGetError(out var err))
            warningError = err.Description;

        MatchupBlueprintDto? nbaBlueprint = null;
        GameOverviewResult? nbaOverview = null;
        UpcomingMatchupPreviewResult? nbaUpcomingPreview = null;
        NhlGameDetailDto? nhlDetail = null;
        NhlGameOverviewResult? nhlOverview = null;
        NhlUpcomingMatchupPreviewResult? nhlUpcomingPreview = null;

        if (query.Sport == SportKind.Nba)
        {
            if (detail is null || detail.IsCompleted)
            {
                var ovRes = await nbaOverviewService.GetGameOverviewAsync(query.GameId, query.CurrentUserId, cancellationToken);
                if (ovRes.TryGetValue(out var ov)) nbaOverview = ov;
            }

            if ((detail is not null && !detail.IsCompleted) || (detail is null && nbaOverview is null))
            {
                var upRes = await nbaOverviewService.GetUpcomingMatchupPreviewAsync(query.GameId, cancellationToken);
                if (upRes.TryGetValue(out var up))
                {
                    nbaUpcomingPreview = up;
                }
                else if (detail is not null)
                {
                    var bpRes = await blueprintService.GetBlueprintAsync(
                        detail.Season, detail.AwayTeam, detail.HomeTeam, favoriteIsHome: false, cancellationToken);
                    if (bpRes.TryGetValue(out var bp)) nbaBlueprint = bp;
                }
            }
        }
        else
        {
            var nhlTask = nhlAnalytics.GetGameDetailAsync(query.GameId, cancellationToken);
            var ovTask = (detail is null || detail.IsCompleted)
                ? nhlOverviewService.GetGameOverviewAsync(query.GameId, cancellationToken)
                : Task.FromResult(Result.Failure<NhlGameOverviewResult>(Error.NotFound("Nhl.NotCompleted", "Not completed.")));

            await Task.WhenAll(nhlTask, ovTask);

            if ((await nhlTask).TryGetValue(out var nhl)) nhlDetail = nhl;
            if ((await ovTask).TryGetValue(out var ov)) nhlOverview = ov;

            if ((detail is not null && !detail.IsCompleted) || (detail is null && nhlOverview is null))
            {
                var upRes = await nhlOverviewService.GetUpcomingMatchupPreviewAsync(query.GameId, cancellationToken);
                if (upRes.TryGetValue(out var up)) nhlUpcomingPreview = up;
            }
        }

        return Result.Success(new GameDetailVm(
            detail,
            nbaBlueprint,
            nbaOverview,
            nbaUpcomingPreview,
            nhlDetail,
            nhlOverview,
            nhlUpcomingPreview,
            warningError));
    }
}
