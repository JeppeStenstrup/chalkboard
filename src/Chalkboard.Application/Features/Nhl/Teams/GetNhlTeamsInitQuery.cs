using Chalkboard.Core.Common;
using Chalkboard.Core.Nba;
using Chalkboard.Core.Nhl;
using Chalkboard.Data.Entities;
using Chalkboard.Data.Nhl;
using Mediator;

namespace Chalkboard.Application.Features.Nhl.Teams;

public sealed record NhlTeamsSummaryMetrics(
    int TeamsShown,
    string AvgGoalsForPerGame,
    string AvgPowerPlayPct,
    string AvgPenaltyKillPct)
{
    public static NhlTeamsSummaryMetrics FromRows(IReadOnlyList<NhlTeamRowDto> rows) => new(
        TeamsShown: rows.Count,
        AvgGoalsForPerGame: rows.Count > 0 ? rows.Average(r => r.GoalsForPerGame).ToString("0.00") : "—",
        AvgPowerPlayPct: rows.Any(r => r.Team.PowerPlayPct.HasValue)
            ? rows.Where(r => r.Team.PowerPlayPct.HasValue).Average(r => r.Team.PowerPlayPct!.Value).ToString("0.0") + "%"
            : "—",
        AvgPenaltyKillPct: rows.Any(r => r.Team.PenaltyKillPct.HasValue)
            ? rows.Where(r => r.Team.PenaltyKillPct.HasValue).Average(r => r.Team.PenaltyKillPct!.Value).ToString("0.0") + "%"
            : "—");
}

public sealed record NhlTeamsInitVm(
    IReadOnlyList<NhlTeamEntity> AllTeamOptions,
    IReadOnlyList<NhlTeamRowDto> TeamRows,
    NhlTeamsSummaryMetrics Summary,
    NhlLeagueSpatialSummaryDto? Spatial,
    NhlTeamHubDto? TeamHub,
    IReadOnlyList<NhlSkaterSeasonDto> Skaters,
    IReadOnlyList<NhlGoalieSeasonDto> Goalies);

public sealed record GetNhlTeamsInitQuery(
    string? SelectedTeam,
    string Conference = "All",
    string Division = "All",
    string TeamSearch = "",
    string TeamSortBy = "pts",
    bool TeamSortDesc = true,
    string PlayerSearch = "",
    int MinGp = 0,
    double MinToi = 0,
    IReadOnlyList<NumericStatRule>? Rules = null,
    string SkaterSortBy = "pts",
    bool SkaterSortDesc = true) : IQuery<Result<NhlTeamsInitVm>>;

public sealed class GetNhlTeamsInitQueryHandler(NhlStatsService nhlStatsService)
    : IQueryHandler<GetNhlTeamsInitQuery, Result<NhlTeamsInitVm>>
{
    public async ValueTask<Result<NhlTeamsInitVm>> Handle(
        GetNhlTeamsInitQuery query,
        CancellationToken cancellationToken)
    {
        var allTeamsTask = nhlStatsService.QueryTeamStatsAsync(ct: cancellationToken);
        var filteredTeamsTask = nhlStatsService.QueryTeamStatsAsync(
            query.Conference, query.Division, query.TeamSearch, query.TeamSortBy, query.TeamSortDesc, cancellationToken);
        var spatialTask = nhlStatsService.GetLeagueSpatialSummaryAsync("", cancellationToken);
        var playersTask = nhlStatsService.GetSeasonPlayerStatsAsync(
            query.SelectedTeam, query.PlayerSearch, query.MinGp, query.MinToi, query.Rules,
            query.SkaterSortBy, query.SkaterSortDesc, cancellationToken);
        var hubTask = !string.IsNullOrWhiteSpace(query.SelectedTeam)
            ? nhlStatsService.GetTeamHubAsync(query.SelectedTeam, cancellationToken)
            : Task.FromResult(Result.Failure<NhlTeamHubDto>(Error.NotFound("Nhl.NoTeam", "No team selected.")));

        await Task.WhenAll(allTeamsTask, filteredTeamsTask, spatialTask, playersTask, hubTask);

        var allTeamsRes = await allTeamsTask;
        if (allTeamsRes.TryGetError(out var allTeamsErr))
            return Result.Failure<NhlTeamsInitVm>(allTeamsErr);

        var filteredTeamsRes = await filteredTeamsTask;
        if (filteredTeamsRes.TryGetError(out var filteredErr))
            return Result.Failure<NhlTeamsInitVm>(filteredErr);

        var playersRes = await playersTask;
        if (playersRes.TryGetError(out var playersErr))
            return Result.Failure<NhlTeamsInitVm>(playersErr);

        var allTeamOptions = allTeamsRes.TryGetValue(out var allRows)
            ? allRows.Select(r => r.Team).ToList()
            : [];
        var teamRows = filteredTeamsRes.TryGetValue(out var tRows) ? tRows : [];
        var spatial = (await spatialTask).TryGetValue(out var sp) ? sp : null;
        var teamHub = !string.IsNullOrWhiteSpace(query.SelectedTeam) && (await hubTask).TryGetValue(out var hub)
            ? hub
            : null;
        var (skaters, goalies) = playersRes.TryGetValue(out var pData)
            ? pData
            : ((IReadOnlyList<NhlSkaterSeasonDto>)[], (IReadOnlyList<NhlGoalieSeasonDto>)[]);

        return Result.Success(new NhlTeamsInitVm(
            allTeamOptions,
            teamRows,
            NhlTeamsSummaryMetrics.FromRows(teamRows),
            spatial,
            teamHub,
            skaters,
            goalies));
    }
}
