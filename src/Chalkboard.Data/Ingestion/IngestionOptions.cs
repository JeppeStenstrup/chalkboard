namespace Chalkboard.Data.Ingestion;

public sealed class IngestionOptions
{
    public const string SectionName = "Chalkboard";

    public string ScraperDataDir { get; set; } = "../../data/nba";
    public string NhlScraperDataDir { get; set; } = "../../data/nhl";
    public bool IngestOnStartup { get; set; }
}
