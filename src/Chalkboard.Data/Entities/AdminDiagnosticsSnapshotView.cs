namespace Chalkboard.Data.Entities;

/// <summary>
/// Keyless EF Core projection over the PostgreSQL materialized view <c>admin_diagnostics_mv</c>.
/// Refreshed non-blockingly on sync/job-run via <c>REFRESH MATERIALIZED VIEW CONCURRENTLY</c>.
/// </summary>
public sealed class AdminDiagnosticsSnapshotView
{
    public int SingletonKey { get; set; }

    // NBA table counts
    public int NbaTeams { get; set; }
    public int NbaPlayers { get; set; }
    public int NbaScheduledGames { get; set; }
    public int NbaGames { get; set; }
    public int NbaPlayerGameLogs { get; set; }
    public int NbaShots { get; set; }
    public int NbaPlayByPlayEvents { get; set; }
    public int NbaTeamDnaStats { get; set; }
    public int NbaInjuries { get; set; }

    // NHL table counts
    public int NhlTeams { get; set; }
    public int NhlPlayers { get; set; }
    public int NhlGames { get; set; }
    public int NhlSkaterGameLogs { get; set; }
    public int NhlGoalieGameLogs { get; set; }
    public int NhlShots { get; set; }
    public int NhlPlayByPlayEvents { get; set; }
    public int NhlGoalReplays { get; set; }
    public int NhlInjuries { get; set; }

    // Shared & analytics table counts
    public int IngestedFiles { get; set; }
    public int TeamDnaSnapshots { get; set; }
    public int PredictionSnapshots { get; set; }
    public int GradedPredictionSnapshots { get; set; }
    public int UsageEvents { get; set; }
    public int UsageDailyRollups { get; set; }
    public int ScraperRuns { get; set; }

    // Coverage & integrity metrics
    public int DistinctNbaDnaTeams { get; set; }
    public int CompletedNbaGames { get; set; }
    public int NbaMissingPbp { get; set; }
    public int NbaMissingLogs { get; set; }
    public int NbaMissingShots { get; set; }
    public int CompletedNhlGames { get; set; }
    public int NhlMissingPbp { get; set; }
    public int NhlMissingLogs { get; set; }
    public int NhlMissingShots { get; set; }
    public int NhlGamesWithReplays { get; set; }
    public int PastDueUngradedPredictions { get; set; }
    public int NbaGradedPredictions { get; set; }
    public int NhlGradedPredictions { get; set; }

    // Freshness timestamps
    public DateTime? LatestNbaIngestUtc { get; set; }
    public DateTime? LatestNhlIngestUtc { get; set; }
    public DateTime? LatestOverallIngestUtc { get; set; }
    public DateTime? LatestNbaInjuryUtc { get; set; }
    public DateTime? LatestNhlInjuryUtc { get; set; }
    public DateTime? LatestDnaSnapshotUtc { get; set; }

    // View computation timestamp
    public DateTime ComputedUtc { get; set; }
}
