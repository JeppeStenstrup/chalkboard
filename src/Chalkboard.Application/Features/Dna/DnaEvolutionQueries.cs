using Chalkboard.Core.Common;
using Chalkboard.Core.Dna;
using Chalkboard.Data;
using Chalkboard.Data.Dna;
using Mediator;

namespace Chalkboard.Application.Features.Dna;

public sealed record DnaEvolutionPageVm(
    IReadOnlyList<TeamDnaShiftSummaryDto> Shifts,
    PredictionLedgerSummaryDto? Ledger,
    ModelCalibrationReportDto? Calibration,
    string SelectedTeam,
    IReadOnlyList<TeamDnaEvolutionPointDto> Evolution);

public sealed record GetDnaEvolutionPageQuery(SportKind Sport) : IQuery<Result<DnaEvolutionPageVm>>;

public sealed class GetDnaEvolutionPageQueryHandler(
    TeamDnaService dnaService,
    ModelCalibrationService calibrationService,
    ChalkboardPreferences preferences) : IQueryHandler<GetDnaEvolutionPageQuery, Result<DnaEvolutionPageVm>>
{
    public async ValueTask<Result<DnaEvolutionPageVm>> Handle(
        GetDnaEvolutionPageQuery query,
        CancellationToken cancellationToken)
    {
        var shiftsTask = dnaService.GetBiggestDnaShiftsAsync(query.Sport, cancellationToken: cancellationToken);
        var ledgerTask = dnaService.GetPredictionLedgerAsync(query.Sport, cancellationToken: cancellationToken);
        var calTask = calibrationService.GetLatestReportAsync(query.Sport, cancellationToken);
        await Task.WhenAll(shiftsTask, ledgerTask, calTask);

        var shifts = (await shiftsTask).TryGetValue(out var s) ? s : [];
        var ledger = (await ledgerTask).TryGetValue(out var l) ? l : null;
        var calibration = (await calTask).TryGetValue(out var c) ? c : null;

        var selectedTeam = (query.Sport == SportKind.Nhl
            ? preferences.DefaultNhlTeamAbbreviation
            : preferences.DefaultTeamAbbreviation) ?? string.Empty;

        if (shifts.Count > 0 && !shifts.Any(x => string.Equals(x.TeamAbbreviation, selectedTeam, StringComparison.OrdinalIgnoreCase)))
        {
            selectedTeam = shifts[0].TeamAbbreviation;
        }

        IReadOnlyList<TeamDnaEvolutionPointDto> evolution = [];
        if (!string.IsNullOrWhiteSpace(selectedTeam))
        {
            var evoRes = await dnaService.GetTeamDnaEvolutionAsync(query.Sport, selectedTeam, cancellationToken: cancellationToken);
            if (evoRes.TryGetValue(out var pts))
                evolution = pts;
        }

        return Result.Success(new DnaEvolutionPageVm(shifts, ledger, calibration, selectedTeam, evolution));
    }
}

public sealed record GetTeamDnaEvolutionQuery(
    SportKind Sport,
    string TeamAbbreviation) : IQuery<Result<IReadOnlyList<TeamDnaEvolutionPointDto>>>;

public sealed class GetTeamDnaEvolutionQueryHandler(TeamDnaService dnaService)
    : IQueryHandler<GetTeamDnaEvolutionQuery, Result<IReadOnlyList<TeamDnaEvolutionPointDto>>>
{
    public async ValueTask<Result<IReadOnlyList<TeamDnaEvolutionPointDto>>> Handle(
        GetTeamDnaEvolutionQuery query,
        CancellationToken cancellationToken) =>
        await dnaService.GetTeamDnaEvolutionAsync(query.Sport, query.TeamAbbreviation, cancellationToken: cancellationToken);
}
