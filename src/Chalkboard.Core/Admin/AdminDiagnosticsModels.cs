using Chalkboard.Core.Common;

namespace Chalkboard.Core.Admin;

public static class IntegrityCheckStatus
{
    public const string Pass = "Pass";
    public const string Warn = "Warn";
    public const string Fail = "Fail";
}

public static class AdminAlertSeverity
{
    public const string None = "None";
    public const string Warning = "Warning";
    public const string Danger = "Danger";
}

public sealed record AdminAlertSummaryDto(
    int IntegrityIssueCount,
    string IntegritySeverity,
    int SourcingIssueCount,
    string SourcingSeverity,
    int JobsIssueCount,
    string JobsSeverity,
    int StuckRunsCount,
    int TotalActionableCount,
    string OverallSeverity,
    DateTime? DiagnosticsComputedUtc)
{
    public static AdminAlertSummaryDto Empty { get; } = new(
        IntegrityIssueCount: 0,
        IntegritySeverity: AdminAlertSeverity.None,
        SourcingIssueCount: 0,
        SourcingSeverity: AdminAlertSeverity.None,
        JobsIssueCount: 0,
        JobsSeverity: AdminAlertSeverity.None,
        StuckRunsCount: 0,
        TotalActionableCount: 0,
        OverallSeverity: AdminAlertSeverity.None,
        DiagnosticsComputedUtc: null);

    public static AdminAlertSummaryDto Compute(
        int integrityFailCount,
        int integrityWarnCount,
        int missingDataDirCount,
        int missingSourceCount,
        int activePipelineErrorCount,
        int stuckRunsCount,
        DateTime? diagnosticsComputedUtc)
    {
        var integrityCount = integrityFailCount + integrityWarnCount;
        var integritySeverity = integrityFailCount > 0
            ? AdminAlertSeverity.Danger
            : integrityWarnCount > 0
                ? AdminAlertSeverity.Warning
                : AdminAlertSeverity.None;

        var sourcingCount = missingDataDirCount + missingSourceCount;
        var sourcingSeverity = missingDataDirCount > 0
            ? AdminAlertSeverity.Danger
            : missingSourceCount > 0
                ? AdminAlertSeverity.Warning
                : AdminAlertSeverity.None;

        var jobsCount = activePipelineErrorCount + stuckRunsCount;
        var jobsSeverity = jobsCount > 0
            ? AdminAlertSeverity.Danger
            : AdminAlertSeverity.None;

        // Deduplicate stuck runs: Integrity counts them as 1 check, Jobs counts each stuck run.
        var total = integrityCount + sourcingCount + jobsCount - (stuckRunsCount > 0 ? 1 : 0);
        if (total < 0) total = 0;

        var overall = integritySeverity == AdminAlertSeverity.Danger
            || sourcingSeverity == AdminAlertSeverity.Danger
            || jobsSeverity == AdminAlertSeverity.Danger
            ? AdminAlertSeverity.Danger
            : integritySeverity == AdminAlertSeverity.Warning
                || sourcingSeverity == AdminAlertSeverity.Warning
                || jobsSeverity == AdminAlertSeverity.Warning
                ? AdminAlertSeverity.Warning
                : AdminAlertSeverity.None;

        return new AdminAlertSummaryDto(
            IntegrityIssueCount: integrityCount,
            IntegritySeverity: integritySeverity,
            SourcingIssueCount: sourcingCount,
            SourcingSeverity: sourcingSeverity,
            JobsIssueCount: jobsCount,
            JobsSeverity: jobsSeverity,
            StuckRunsCount: stuckRunsCount,
            TotalActionableCount: total,
            OverallSeverity: overall,
            DiagnosticsComputedUtc: diagnosticsComputedUtc);
    }

    public static AdminAlertSummaryDto Compute(
        AdminDataIntegrityDto integrity,
        AdminIngestionOverviewDto ingestion,
        ScraperScheduleStatusDto nbaStatus,
        ScraperScheduleStatusDto nhlStatus,
        bool enableNhl)
    {
        var missingDirs = (!ingestion.Config.NbaDataDirExists ? 1 : 0)
            + (enableNhl && !ingestion.Config.NhlDataDirExists ? 1 : 0);
        var missingSources = ingestion.Sources.Count(s => (s.Sport == SportKind.Nba || enableNhl) && !s.HasData);
        var activePipelineErrors = (!string.IsNullOrWhiteSpace(nbaStatus.LastErrorMessage) ? 1 : 0)
            + (enableNhl && !string.IsNullOrWhiteSpace(nhlStatus.LastErrorMessage) ? 1 : 0);

        return Compute(
            integrityFailCount: integrity.FailCount,
            integrityWarnCount: integrity.WarnCount,
            missingDataDirCount: missingDirs,
            missingSourceCount: missingSources,
            activePipelineErrorCount: activePipelineErrors,
            stuckRunsCount: integrity.StuckRunsCount,
            diagnosticsComputedUtc: integrity.SnapshotComputedUtc ?? integrity.GeneratedUtc);
    }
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
    DateTime GeneratedUtc,
    int StuckRunsCount = 0,
    DateTime? SnapshotComputedUtc = null);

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
