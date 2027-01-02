namespace Chalkboard.Core.Admin;

public static class ScheduledJobKeys
{
    public const string NbaDynamicWaves = "nba-dynamic-waves";
    public const string NhlDynamicWaves = "nhl-dynamic-waves";
    public const string UsageRollup = "usage-rollup";
    public const string SelfHealIntegrity = "self-heal-integrity";
    public const string DbHousekeeping = "db-housekeeping";
    public const string AnalyticsPrecompute = "analytics-precompute";
    public const string ShareCardPrewarm = "share-card-prewarm";
    public const string NotableMoments = "notable-moments";
    public const string ModelCalibration = "model-calibration";
    public const string LiveGamePulse = "live-game-pulse";
}

public sealed record ScheduledJobDefinition(
    string Key,
    string DisplayName,
    string Description,
    string Scope,
    string Lane,
    string CadenceLabel,
    string JobType,
    bool CanRunManually,
    bool DefaultEnabled,
    int SortOrder,
    int? IntervalMinutes = null);

public static class ScheduledJobCatalog
{
    public static readonly IReadOnlyList<ScheduledJobDefinition> All =
    [
        new(
            Key: ScheduledJobKeys.NbaDynamicWaves,
            DisplayName: "NBA Dynamic Scrape Waves",
            Description: "Tip-off driven pre-game injury pulls, post-game waves, and nightly full NBA syncs.",
            Scope: BackgroundJobScopes.Nba,
            Lane: BackgroundJobLanes.Fast,
            CadenceLabel: "Tip-off driven",
            JobType: BackgroundJobTypes.ScrapeAndIngest,
            CanRunManually: true,
            DefaultEnabled: true,
            SortOrder: 1,
            IntervalMinutes: null),
        new(
            Key: ScheduledJobKeys.NhlDynamicWaves,
            DisplayName: "NHL Dynamic Scrape Waves",
            Description: "Puck-drop driven pre-game injury pulls, post-game waves, and nightly full NHL syncs.",
            Scope: BackgroundJobScopes.Nhl,
            Lane: BackgroundJobLanes.Fast,
            CadenceLabel: "Puck-drop driven",
            JobType: BackgroundJobTypes.ScrapeAndIngest,
            CanRunManually: true,
            DefaultEnabled: true,
            SortOrder: 2,
            IntervalMinutes: null),
        new(
            Key: ScheduledJobKeys.SelfHealIntegrity,
            DisplayName: "Self-Healing Integrity Sweeper",
            Description: "Inspects admin diagnostics for missing game PBP/shots/logs or ungraded predictions and enqueues targeted repairs (daily retry-capped).",
            Scope: BackgroundJobScopes.System,
            Lane: BackgroundJobLanes.Fast,
            CadenceLabel: "Every 2h",
            JobType: BackgroundJobTypes.SelfHealIntegrity,
            CanRunManually: true,
            DefaultEnabled: true,
            SortOrder: 3,
            IntervalMinutes: 120),
        new(
            Key: ScheduledJobKeys.AnalyticsPrecompute,
            DisplayName: "Pre-Computed Analytics Rollup",
            Description: "Materializes full-season NBA spatial, quarter DNA, and assist-web summaries into PostgreSQL snapshots for instant cold page loads.",
            Scope: BackgroundJobScopes.System,
            Lane: BackgroundJobLanes.Heavy,
            CadenceLabel: "Post-ingest & every 6h",
            JobType: BackgroundJobTypes.AnalyticsPrecompute,
            CanRunManually: true,
            DefaultEnabled: true,
            SortOrder: 4,
            IntervalMinutes: 360),
        new(
            Key: ScheduledJobKeys.ShareCardPrewarm,
            DisplayName: "Share Card PNG Pre-Warming",
            Description: "Pre-renders key game and Fun Stats PNG share cards to memory + disk cache so OpenGraph link unfurls return instantly.",
            Scope: BackgroundJobScopes.System,
            Lane: BackgroundJobLanes.Fast,
            CadenceLabel: "Post-wave & every 4h",
            JobType: BackgroundJobTypes.ShareCardPrewarm,
            CanRunManually: true,
            DefaultEnabled: true,
            SortOrder: 5,
            IntervalMinutes: 240),
        new(
            Key: ScheduledJobKeys.UsageRollup,
            DisplayName: "Usage Analytics Rollup & Prune",
            Description: "Aggregates completed UTC days into daily usage rollups and prunes raw telemetry events older than 30 days.",
            Scope: BackgroundJobScopes.System,
            Lane: BackgroundJobLanes.Fast,
            CadenceLabel: "Every 6h",
            JobType: BackgroundJobTypes.UsageRollup,
            CanRunManually: true,
            DefaultEnabled: true,
            SortOrder: 6,
            IntervalMinutes: 360),
        new(
            Key: ScheduledJobKeys.DbHousekeeping,
            DisplayName: "DB Housekeeping, Proxy Health & Backups",
            Description: "Prunes old BackgroundJobs/ScraperRuns rows, checks proxy reachability, reports DB size, and writes compressed pg_dump backups.",
            Scope: BackgroundJobScopes.System,
            Lane: BackgroundJobLanes.Fast,
            CadenceLabel: "Every 24h",
            JobType: BackgroundJobTypes.DbHousekeeping,
            CanRunManually: true,
            DefaultEnabled: true,
            SortOrder: 7,
            IntervalMinutes: 1440),
        new(
            Key: ScheduledJobKeys.NotableMoments,
            DisplayName: "Post-Game Notable Moments Detector",
            Description: "Scans recent NBA & NHL games for 15-0+ scoring runs, DNA upsets, hat tricks, big milestones, and goalie shutouts.",
            Scope: BackgroundJobScopes.System,
            Lane: BackgroundJobLanes.Fast,
            CadenceLabel: "Post-wave & every 4h",
            JobType: BackgroundJobTypes.DetectNotableMoments,
            CanRunManually: true,
            DefaultEnabled: true,
            SortOrder: 8,
            IntervalMinutes: 240),
        new(
            Key: ScheduledJobKeys.ModelCalibration,
            DisplayName: "Prediction Model Calibration Lab",
            Description: "Computes rolling Brier score, log loss, probability calibration buckets, and home/away bias over graded predictions.",
            Scope: BackgroundJobScopes.System,
            Lane: BackgroundJobLanes.Heavy,
            CadenceLabel: "Every 12h",
            JobType: BackgroundJobTypes.ModelCalibration,
            CanRunManually: true,
            DefaultEnabled: true,
            SortOrder: 9,
            IntervalMinutes: 720),
        new(
            Key: ScheduledJobKeys.LiveGamePulse,
            DisplayName: "Active-Window Live Game Pulse",
            Description: "Single backend poller (75s during live games only) pushing real-time scores and Clutch Watch alerts to connected browsers via LISTEN/NOTIFY.",
            Scope: BackgroundJobScopes.System,
            Lane: BackgroundJobLanes.Fast,
            CadenceLabel: "Active windows (75s)",
            JobType: BackgroundJobTypes.LiveGamePulse,
            CanRunManually: true,
            DefaultEnabled: true,
            SortOrder: 10,
            IntervalMinutes: null)
    ];

    private static readonly Dictionary<string, ScheduledJobDefinition> ByKey =
        All.ToDictionary(x => x.Key, StringComparer.OrdinalIgnoreCase);

    public static bool IsValidKey(string? key) =>
        !string.IsNullOrWhiteSpace(key) && ByKey.ContainsKey(key);

    public static bool TryGet(string? key, out ScheduledJobDefinition? definition)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            definition = null;
            return false;
        }
        return ByKey.TryGetValue(key, out definition);
    }
}

public sealed record ScheduledJobAdminRowDto(
    string Key,
    string DisplayName,
    string Description,
    string Scope,
    string Lane,
    string CadenceLabel,
    string JobType,
    bool CanRunManually,
    bool IsEnabled,
    DateTime? UpdatedUtc,
    string? UpdatedBy,
    long? LastRunJobId,
    string? LastRunStatus,
    DateTime? LastRunUtc,
    double? LastRunDurationSeconds,
    string? LastRunSummary,
    string? LastRunError,
    DateTime? NextRunUtc = null,
    string? NextRunLabel = null);
