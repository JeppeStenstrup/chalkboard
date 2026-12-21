namespace Chalkboard.Data.Ingestion;

public sealed record IngestionSummary(
    string Season,
    int FilesScanned,
    int FilesIngested,
    int FilesSkipped,
    int RecordsUpserted,
    TimeSpan Duration);
