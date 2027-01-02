using Chalkboard.Core.Common;
using Chalkboard.Core.Dna;
using Chalkboard.Data.Dna;
using Mediator;

namespace Chalkboard.Application.Features.Intelligence;

public sealed record GetNotableMomentsQuery(
    SportKind Sport,
    int Limit = 8) : IQuery<Result<IReadOnlyList<NotableMomentDto>>>;

public sealed class GetNotableMomentsQueryHandler(NotableMomentsService momentsService)
    : IQueryHandler<GetNotableMomentsQuery, Result<IReadOnlyList<NotableMomentDto>>>
{
    public async ValueTask<Result<IReadOnlyList<NotableMomentDto>>> Handle(
        GetNotableMomentsQuery query,
        CancellationToken cancellationToken) =>
        await momentsService.GetRecentMomentsAsync(query.Sport, query.Limit, cancellationToken);
}

public sealed record GetModelCalibrationQuery(SportKind Sport) : IQuery<Result<ModelCalibrationReportDto>>;

public sealed class GetModelCalibrationQueryHandler(ModelCalibrationService calibrationService)
    : IQueryHandler<GetModelCalibrationQuery, Result<ModelCalibrationReportDto>>
{
    public async ValueTask<Result<ModelCalibrationReportDto>> Handle(
        GetModelCalibrationQuery query,
        CancellationToken cancellationToken) =>
        await calibrationService.GetLatestReportAsync(query.Sport, cancellationToken);
}
