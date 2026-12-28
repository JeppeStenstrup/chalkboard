using Chalkboard.Core.Common;
using Chalkboard.Core.Nba;
using Chalkboard.Data;
using Chalkboard.Data.Nba;
using Mediator;

namespace Chalkboard.Application.Features.Nba.FunStats;

public sealed record NbaFunStatsDataVm(
    IReadOnlyList<PlayerSeasonStatDto> Players,
    IReadOnlyList<PlayerGameLogDto> Logs,
    FunStatsReport Report,
    string MarkdownDigest);

public sealed record GetNbaFunStatsQuery(bool FocusOnly) : IQuery<Result<NbaFunStatsDataVm>>;

public sealed class GetNbaFunStatsQueryHandler(
    PlayerStatsService playerStatsService,
    ChalkboardPreferences preferences) : IQueryHandler<GetNbaFunStatsQuery, Result<NbaFunStatsDataVm>>
{
    public async ValueTask<Result<NbaFunStatsDataVm>> Handle(
        GetNbaFunStatsQuery query,
        CancellationToken cancellationToken)
    {
        var playersTask = playerStatsService.GetAllSeasonStatsAsync(cancellationToken);
        var logsTask = playerStatsService.GetAllGameLogsAsync(cancellationToken);
        await Task.WhenAll(playersTask, logsTask);

        var playersRes = await playersTask;
        if (!playersRes.TryGetValue(out var players))
            return Result.Failure<NbaFunStatsDataVm>(
                playersRes.TryGetError(out var pErr) ? pErr : Error.Failure("FunStats.Players", "Failed to load player stats."));

        var logsRes = await logsTask;
        if (!logsRes.TryGetValue(out var logs))
            return Result.Failure<NbaFunStatsDataVm>(
                logsRes.TryGetError(out var lErr) ? lErr : Error.Failure("FunStats.Logs", "Failed to load player game logs."));

        var report = FunStatsEngine.BuildReport(
            players,
            logs,
            focusTeam: preferences.DefaultTeamAbbreviation,
            focusTeamOnly: query.FocusOnly);
        var digest = FunStatsEngine.FormatMarkdownDigest(report);

        return Result.Success(new NbaFunStatsDataVm(players, logs, report, digest));
    }
}
