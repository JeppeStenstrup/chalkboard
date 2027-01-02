namespace Chalkboard.Data.Ingestion;

public sealed record IngestionSummary(
    string Season,
    int FilesScanned,
    int FilesIngested,
    int FilesSkipped,
    int RecordsUpserted,
    TimeSpan Duration);

public sealed record IngestionProgress(
    int FilesProcessed,
    int FilesTotal,
    int RecordsUpserted,
    string Dataset,
    string RelativePath);
