using Chalkboard.Core.Common;
using Chalkboard.Data;
using Chalkboard.Data.Entities;
using Chalkboard.Data.Nhl;
using Mediator;

namespace Chalkboard.Application.Features.Nhl.GamePrep;

public sealed record NhlGamePrepInitVm(
    IReadOnlyList<NhlTeamEntity> Teams,
    string FocusTeam,
    NhlGamePrepOverviewDto? Overview);

public sealed record GetNhlGamePrepInitQuery(string? PreferredTeamAbbr = null) : IQuery<Result<NhlGamePrepInitVm>>;

public sealed class GetNhlGamePrepInitQueryHandler(
    NhlAnalyticsService nhlAnalyticsService,
    NhlGamePrepService nhlGamePrepService,
    ChalkboardPreferences preferences) : IQueryHandler<GetNhlGamePrepInitQuery, Result<NhlGamePrepInitVm>>
{
    public async ValueTask<Result<NhlGamePrepInitVm>> Handle(
        GetNhlGamePrepInitQuery query,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<NhlTeamEntity> teams = [];
        var teamsRes = await nhlAnalyticsService.GetTeamsAsync(cancellationToken);
        if (teamsRes.TryGetValue(out var loadedTeams))
            teams = loadedTeams;

        var focusTeam = !string.IsNullOrWhiteSpace(query.PreferredTeamAbbr)
            ? query.PreferredTeamAbbr.Trim().ToUpperInvariant()
            : preferences.DefaultNhlTeamAbbreviation ?? string.Empty;

        if (teams.Count > 0 && !teams.Any(t => string.Equals(t.Abbreviation, focusTeam, StringComparison.OrdinalIgnoreCase)))
            focusTeam = teams[0].Abbreviation;

        if (teams.Count == 0)
            return Result.Success(new NhlGamePrepInitVm(teams, focusTeam, null));

        var overviewRes = await nhlGamePrepService.GetOverviewAsync(focusTeam, cancellationToken);
        return overviewRes.Map(ov => new NhlGamePrepInitVm(teams, focusTeam, ov));
    }
}

public sealed record GetNhlGamePrepOverviewQuery(string TeamAbbreviation) : IQuery<Result<NhlGamePrepOverviewDto>>;

public sealed class GetNhlGamePrepOverviewQueryHandler(NhlGamePrepService nhlGamePrepService)
    : IQueryHandler<GetNhlGamePrepOverviewQuery, Result<NhlGamePrepOverviewDto>>
{
    public async ValueTask<Result<NhlGamePrepOverviewDto>> Handle(
        GetNhlGamePrepOverviewQuery query,
        CancellationToken cancellationToken) =>
        await nhlGamePrepService.GetOverviewAsync(query.TeamAbbreviation, cancellationToken);
}
