namespace Chalkboard.Data.Ingestion;

public sealed class IngestionOptions
{
    public const string SectionName = "Chalkboard";

    public string? ScraperDir { get; set; }
    public string ScraperDataDir { get; set; } = "../../data/nba";
    public string NhlScraperDataDir { get; set; } = "../../data/nhl";
    public string? NbaProxyUrl { get; set; }
    public string? IngestApiKey { get; set; }
    public bool IngestOnStartup { get; set; }
    public bool EnableAutoScheduler { get; set; } = true;
    public bool EnableNhl { get; set; } = true;
    public string WorkerRole { get; set; } = "All";
    public string? WebInternalUrl { get; set; }
    public string? BackupDir { get; set; }
    public string? ShareCardCacheDir { get; set; }
}
