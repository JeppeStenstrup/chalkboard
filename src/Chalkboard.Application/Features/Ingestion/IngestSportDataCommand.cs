using Chalkboard.Core.Common;
using Chalkboard.Data.Ingestion;
using Mediator;

namespace Chalkboard.Application.Features.Ingestion;

public sealed record IngestSportDataCommand(
    SportKind Sport,
    string? DataDirectoryOverride = null,
    bool Force = false) : ICommand<Result<IngestionSummary>>;

public sealed class IngestSportDataCommandHandler(
    NbaDataIngestionService nbaIngestion,
    NhlDataIngestionService nhlIngestion) : ICommandHandler<IngestSportDataCommand, Result<IngestionSummary>>
{
    public async ValueTask<Result<IngestionSummary>> Handle(
        IngestSportDataCommand command,
        CancellationToken cancellationToken)
    {
        return command.Sport == SportKind.Nhl
            ? await nhlIngestion.IngestAsync(command.DataDirectoryOverride, command.Force, cancellationToken)
            : await nbaIngestion.IngestAsync(command.DataDirectoryOverride, command.Force, cancellationToken);
    }
}
