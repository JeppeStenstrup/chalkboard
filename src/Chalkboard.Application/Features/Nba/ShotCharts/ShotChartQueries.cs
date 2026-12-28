using Chalkboard.Core.Common;
using Chalkboard.Data;
using Chalkboard.Data.Nba;
using Mediator;

namespace Chalkboard.Application.Features.Nba.ShotCharts;

public sealed record NbaShotChartPageVm(
    ShotFilterOptions Options,
    int? ResolvedTeamId,
    ShotChartResult Result);

public sealed record GetNbaShotChartInitQuery(
    int? SelectedTeamId,
    int? SelectedPlayerId,
    bool? MadeFilter,
    string? SelectedZone,
    bool AppliedDefaultTeam) : IQuery<Result<NbaShotChartPageVm>>;

public sealed class GetNbaShotChartInitQueryHandler(
    ShotChartService shotChartService,
    ChalkboardPreferences preferences) : IQueryHandler<GetNbaShotChartInitQuery, Result<NbaShotChartPageVm>>
{
    public async ValueTask<Result<NbaShotChartPageVm>> Handle(
        GetNbaShotChartInitQuery query,
        CancellationToken cancellationToken)
    {
        var optResult = await shotChartService.GetFilterOptionsAsync(query.SelectedTeamId, cancellationToken);
        if (!optResult.TryGetValue(out var options))
            return Result.Failure<NbaShotChartPageVm>(
                optResult.TryGetError(out var err) ? err : Error.Failure("ShotCharts.Options", "Failed to load shot chart filters."));

        var teamId = query.SelectedTeamId;
        if (!query.AppliedDefaultTeam && teamId is null && options.Teams.Count > 0)
        {
            var preferredTeam = preferences.HasFavoriteTeam
                ? options.Teams.FirstOrDefault(t =>
                    string.Equals(t.Abbreviation, preferences.DefaultTeamAbbreviation, StringComparison.OrdinalIgnoreCase))
                : null;

            if (preferredTeam is not null)
            {
                teamId = preferredTeam.TeamId;
                var teamOptRes = await shotChartService.GetFilterOptionsAsync(teamId, cancellationToken);
                if (teamOptRes.TryGetValue(out var teamOptions))
                    options = teamOptions;
            }
            else if (options.Teams.Count == 1)
            {
                teamId = options.Teams[0].TeamId;
            }
        }

        var shotsRes = await shotChartService.QueryShotsAsync(new ShotChartFilter(
            TeamId: teamId,
            PlayerId: query.SelectedPlayerId,
            Made: query.MadeFilter,
            ShotZoneBasic: query.SelectedZone,
            MaxMarkers: 600), cancellationToken);

        return shotsRes.Map(res => new NbaShotChartPageVm(options, teamId, res));
    }
}

public sealed record QueryNbaShotsQuery(
    int? TeamId,
    int? PlayerId,
    bool? Made,
    string? ShotZoneBasic,
    int MaxMarkers = 600) : IQuery<Result<ShotChartResult>>;

public sealed class QueryNbaShotsQueryHandler(ShotChartService shotChartService)
    : IQueryHandler<QueryNbaShotsQuery, Result<ShotChartResult>>
{
    public async ValueTask<Result<ShotChartResult>> Handle(
        QueryNbaShotsQuery query,
        CancellationToken cancellationToken) =>
        await shotChartService.QueryShotsAsync(new ShotChartFilter(
            TeamId: query.TeamId,
            PlayerId: query.PlayerId,
            Made: query.Made,
            ShotZoneBasic: query.ShotZoneBasic,
            MaxMarkers: query.MaxMarkers), cancellationToken);
}
