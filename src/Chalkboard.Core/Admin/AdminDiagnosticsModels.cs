using Chalkboard.Core.Common;

namespace Chalkboard.Core.Admin;

public static class IntegrityCheckStatus
{
    public const string Pass = "Pass";
    public const string Warn = "Warn";
    public const string Fail = "Fail";
}

public sealed record IntegrityCheckItemDto(
    string Key,
    string Category,
    string Label,
    string Status,
    string Summary,
    string Detail);

public sealed record DatabaseInventoryDto(
    int NbaTeams,
    int NbaPlayers,
    int NbaScheduledGames,
    int NbaGames,
    int NbaPlayerGameLogs,
    int NbaShots,
    int NbaPlayByPlayEvents,
    int NbaTeamDnaStats,
    int NbaInjuries,
    int NhlTeams,
    int NhlPlayers,
    int NhlGames,
    int NhlSkaterGameLogs,
    int NhlGoalieGameLogs,
    int NhlShots,
    int NhlPlayByPlayEvents,
    int NhlGoalReplays,
    int NhlInjuries,
    int IngestedFiles,
    int TeamDnaSnapshots,
    int PredictionSnapshots,
    int GradedPredictionSnapshots,
    int UsageEvents,
    int UsageDailyRollups,
    int ScraperRuns);

public sealed record AdminDataIntegrityDto(
    IReadOnlyList<IntegrityCheckItemDto> Checks,
    int PassCount,
    int WarnCount,
    int FailCount,
    DatabaseInventoryDto Inventory,
    DateTime GeneratedUtc);

public sealed record IngestionConfigSummaryDto(
    string? ScraperDir,
    string NbaDataDir,
    string NhlDataDir,
    bool NbaDataDirExists,
    bool NhlDataDirExists,
    bool NbaProxyConfigured,
    bool EnableAutoScheduler,
    bool EnableNhl,
    bool IngestOnStartup,
    bool IngestApiKeyConfigured);

public sealed record DataSourceHealthRowDto(
    string Id,
    SportKind Sport,
    string DatasetLabel,
    string Provider,
    string? ProviderUrl,
    string RefreshCadence,
    IReadOnlyList<string> DatasetKeys,
    int TrackedFileCount,
    int TotalRecords,
    DateTime? LastIngestedUtc,
    bool HasData);

public sealed record IngestedFileRowDto(
    string Sport,
    string RelativePath,
    string Dataset,
    string Season,
    string ShortSha256,
    int RecordCount,
    DateTime IngestedUtc);

public sealed record AdminIngestionOverviewDto(
    IngestionConfigSummaryDto Config,
    IReadOnlyList<DataSourceHealthRowDto> Sources,
    IReadOnlyList<IngestedFileRowDto> IngestedFiles,
    DateTime GeneratedUtc);
