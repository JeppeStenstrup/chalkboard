using Chalkboard.Core.Common;
using Chalkboard.Core.Nhl;
using Chalkboard.Data.Nhl;
using Mediator;

namespace Chalkboard.Application.Features.Nhl.FunStats;

public sealed record NhlFunStatsDataVm(
    string Season,
    IReadOnlyList<NhlSkaterSeasonDto> Skaters,
    IReadOnlyList<NhlGoalieSeasonDto> Goalies,
    IReadOnlyList<NhlSkaterGameLogDto> SkaterLogs,
    IReadOnlyList<NhlGoalieGameLogDto> GoalieLogs,
    NhlFunStatsReport Report,
    string MarkdownDigest);

public sealed record GetNhlFunStatsQuery(
    string? FocusTeamAbbreviation,
    bool FocusOnly) : IQuery<Result<NhlFunStatsDataVm>>;

public sealed class GetNhlFunStatsQueryHandler(NhlStatsService nhlStatsService)
    : IQueryHandler<GetNhlFunStatsQuery, Result<NhlFunStatsDataVm>>
{
    public async ValueTask<Result<NhlFunStatsDataVm>> Handle(
        GetNhlFunStatsQuery query,
        CancellationToken cancellationToken)
    {
        var dataRes = await nhlStatsService.GetFunStatsDataAsync(cancellationToken);
        return dataRes.Map(d =>
        {
            var report = NhlFunStatsEngine.BuildReport(
                d.Season,
                d.Skaters,
                d.Goalies,
                d.SkaterLogs,
                d.GoalieLogs,
                query.FocusTeamAbbreviation,
                query.FocusOnly);
            var markdown = NhlFunStatsEngine.FormatMarkdownDigest(report);
            return new NhlFunStatsDataVm(
                d.Season,
                d.Skaters,
                d.Goalies,
                d.SkaterLogs,
                d.GoalieLogs,
                report,
                markdown);
        });
    }
}
