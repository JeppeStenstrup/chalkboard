using Chalkboard.Core.Admin;
using Chalkboard.Core.Common;
using Chalkboard.Core.Sources;
using Chalkboard.Data.Entities;
using Chalkboard.Data.Ingestion;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Chalkboard.Data.Admin;

public sealed class AdminDiagnosticsService(
    IDbContextFactory<ChalkboardDbContext> dbFactory,
    IngestionOptions options,
    ILogger<AdminDiagnosticsService> logger)
{
    private static readonly SemaphoreSlim RefreshLock = new(1, 1);

    public async Task RefreshMaterializedViewAsync(CancellationToken cancellationToken = default)
    {
        await RefreshLock.WaitAsync(cancellationToken);
        try
        {
            await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
            try
            {
                await db.Database.ExecuteSqlRawAsync(
                    "REFRESH MATERIALIZED VIEW CONCURRENTLY admin_diagnostics_mv;",
                    cancellationToken);
            }
            catch (PostgresException pgEx) when (pgEx.SqlState == "55000")
            {
                // Materialized view not yet populated; perform initial non-concurrent refresh.
                await db.Database.ExecuteSqlRawAsync(
                    "REFRESH MATERIALIZED VIEW admin_diagnostics_mv;",
                    cancellationToken);
            }
        }
        finally
        {
            RefreshLock.Release();
        }
    }

    public async Task TryRefreshMaterializedViewSafeAsync(
        string reason,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await RefreshMaterializedViewAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Failed to refresh admin_diagnostics_mv after {Reason} (non-fatal).", reason);
        }
    }

    public async Task<Result<AdminDataIntegrityDto>> GetDataIntegrityAsync(
        CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var snap = await ReadSnapshotRowAsync(cancellationToken);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var stuckCutoff = now.AddMinutes(-30);
        var stuckRuns = await db.ScraperRuns
            .AsNoTracking()
            .CountAsync(r => r.Status == "Running" && r.StartedUtc < stuckCutoff, cancellationToken);

        var inventory = new DatabaseInventoryDto(
            NbaTeams: snap.NbaTeams,
            NbaPlayers: snap.NbaPlayers,
            NbaScheduledGames: snap.NbaScheduledGames,
            NbaGames: snap.NbaGames,
            NbaPlayerGameLogs: snap.NbaPlayerGameLogs,
            NbaShots: snap.NbaShots,
            NbaPlayByPlayEvents: snap.NbaPlayByPlayEvents,
            NbaTeamDnaStats: snap.NbaTeamDnaStats,
            NbaInjuries: snap.NbaInjuries,
            NhlTeams: snap.NhlTeams,
            NhlPlayers: snap.NhlPlayers,
            NhlGames: snap.NhlGames,
            NhlSkaterGameLogs: snap.NhlSkaterGameLogs,
            NhlGoalieGameLogs: snap.NhlGoalieGameLogs,
            NhlShots: snap.NhlShots,
            NhlPlayByPlayEvents: snap.NhlPlayByPlayEvents,
            NhlGoalReplays: snap.NhlGoalReplays,
            NhlInjuries: snap.NhlInjuries,
            IngestedFiles: snap.IngestedFiles,
            TeamDnaSnapshots: snap.TeamDnaSnapshots,
            PredictionSnapshots: snap.PredictionSnapshots,
            GradedPredictionSnapshots: snap.GradedPredictionSnapshots,
            UsageEvents: snap.UsageEvents,
            UsageDailyRollups: snap.UsageDailyRollups,
            ScraperRuns: snap.ScraperRuns);

        var checks = BuildIntegrityChecks(snap, stuckRuns, now);
        var passCount = checks.Count(c => c.Status == IntegrityCheckStatus.Pass);
        var warnCount = checks.Count(c => c.Status == IntegrityCheckStatus.Warn);
        var failCount = checks.Count(c => c.Status == IntegrityCheckStatus.Fail);

        return Result.Success(new AdminDataIntegrityDto(
            Checks: checks,
            PassCount: passCount,
            WarnCount: warnCount,
            FailCount: failCount,
            Inventory: inventory,
            GeneratedUtc: now,
            StuckRunsCount: stuckRuns,
            SnapshotComputedUtc: snap.ComputedUtc));
    }

    public async Task<Result<AdminIngestionOverviewDto>> GetIngestionOverviewAsync(
        CancellationToken cancellationToken = default)
    {
        var config = BuildConfigSummary();

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

        var files = await db.IngestedFiles
            .AsNoTracking()
            .OrderByDescending(f => f.IngestedUtc)
            .ToListAsync(cancellationToken);

        var sources = new List<DataSourceHealthRowDto>(DataSourceCatalog.Sources.Count);
        foreach (var src in DataSourceCatalog.Sources)
        {
            var isNhl = src.Sport == SportKind.Nhl;
            var keySet = src.DatasetKeys.ToHashSet(StringComparer.OrdinalIgnoreCase);
            var matched = files
                .Where(f => IsNhlFile(f.RelativePath, f.Dataset) == isNhl && keySet.Contains(f.Dataset))
                .ToList();

            var lastIngested = matched.Count > 0 ? matched.Max(f => (DateTime?)f.IngestedUtc) : null;
            var totalRecords = matched.Sum(f => f.RecordCount);

            sources.Add(new DataSourceHealthRowDto(
                Id: src.Id,
                Sport: src.Sport,
                DatasetLabel: src.DatasetLabel,
                Provider: src.Provider,
                ProviderUrl: src.ProviderUrl,
                RefreshCadence: src.RefreshCadence,
                DatasetKeys: src.DatasetKeys,
                TrackedFileCount: matched.Count,
                TotalRecords: totalRecords,
                LastIngestedUtc: lastIngested,
                HasData: matched.Count > 0));
        }

        var fileRows = files.Select(f => new IngestedFileRowDto(
            Sport: IsNhlFile(f.RelativePath, f.Dataset) ? "NHL" : "NBA",
            RelativePath: f.RelativePath,
            Dataset: f.Dataset,
            Season: f.Season,
            ShortSha256: f.Sha256.Length > 10 ? f.Sha256[..10] : f.Sha256,
            RecordCount: f.RecordCount,
            IngestedUtc: f.IngestedUtc)).ToList();

        return Result.Success(new AdminIngestionOverviewDto(
            Config: config,
            Sources: sources,
            IngestedFiles: fileRows,
            GeneratedUtc: DateTime.UtcNow));
    }

    /// <summary>
    /// Lightweight alert summary for the sidebar badge and quick health checks.
    /// Reads the single materialized view row + minimal indexed status columns.
    /// </summary>
    public async Task<Result<AdminAlertSummaryDto>> GetAlertSummaryAsync(
        CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var snap = await ReadSnapshotRowAsync(cancellationToken);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

        var stuckCutoff = now.AddMinutes(-30);
        var stuckRuns = await db.ScraperRuns
            .AsNoTracking()
            .CountAsync(r => r.Status == "Running" && r.StartedUtc < stuckCutoff, cancellationToken);

        var fileKeys = await db.IngestedFiles
            .AsNoTracking()
            .Select(f => new { f.RelativePath, f.Dataset })
            .ToListAsync(cancellationToken);

        var scheduleErrors = await db.ScraperScheduleStates
            .AsNoTracking()
            .Select(s => new { s.Sport, s.LastErrorMessage })
            .ToListAsync(cancellationToken);

        var checks = BuildIntegrityChecks(snap, stuckRuns, now);
        var failCount = checks.Count(c => c.Status == IntegrityCheckStatus.Fail);
        var warnCount = checks.Count(c => c.Status == IntegrityCheckStatus.Warn);

        var nbaDirExists = Directory.Exists(Path.GetFullPath(options.ScraperDataDir));
        var nhlDirExists = Directory.Exists(Path.GetFullPath(options.NhlScraperDataDir));
        var missingDirs = (!nbaDirExists ? 1 : 0) + (options.EnableNhl && !nhlDirExists ? 1 : 0);

        var nbaDatasets = fileKeys
            .Where(f => !IsNhlFile(f.RelativePath, f.Dataset))
            .Select(f => f.Dataset)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var nhlDatasets = fileKeys
            .Where(f => IsNhlFile(f.RelativePath, f.Dataset))
            .Select(f => f.Dataset)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var missingSources = 0;
        foreach (var src in DataSourceCatalog.Sources)
        {
            if (src.Sport == SportKind.Nhl && !options.EnableNhl)
                continue;

            var set = src.Sport == SportKind.Nhl ? nhlDatasets : nbaDatasets;
            if (!src.DatasetKeys.Any(set.Contains))
                missingSources++;
        }

        var activePipelineErrors = scheduleErrors.Count(s =>
            !string.IsNullOrWhiteSpace(s.LastErrorMessage)
            && (string.Equals(s.Sport, "NBA", StringComparison.OrdinalIgnoreCase)
                || (options.EnableNhl && string.Equals(s.Sport, "NHL", StringComparison.OrdinalIgnoreCase))));

        var summary = AdminAlertSummaryDto.Compute(
            integrityFailCount: failCount,
            integrityWarnCount: warnCount,
            missingDataDirCount: missingDirs,
            missingSourceCount: missingSources,
            activePipelineErrorCount: activePipelineErrors,
            stuckRunsCount: stuckRuns,
            diagnosticsComputedUtc: snap.ComputedUtc);

        return Result.Success(summary);
    }

    public AdminAlertSummaryDto BuildAlertSummary(
        AdminDataIntegrityDto integrity,
        AdminIngestionOverviewDto ingestion,
        ScraperScheduleStatusDto nbaStatus,
        ScraperScheduleStatusDto nhlStatus) =>
        AdminAlertSummaryDto.Compute(integrity, ingestion, nbaStatus, nhlStatus, options.EnableNhl);

    private async Task<AdminDiagnosticsSnapshotView> ReadSnapshotRowAsync(CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var snap = await db.AdminDiagnosticsView
            .AsNoTracking()
            .FirstOrDefaultAsync(cancellationToken);

        if (snap is not null)
            return snap;

        await RefreshMaterializedViewAsync(cancellationToken);

        await using var retryDb = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await retryDb.AdminDiagnosticsView
            .AsNoTracking()
            .FirstOrDefaultAsync(cancellationToken)
            ?? new AdminDiagnosticsSnapshotView { SingletonKey = 1, ComputedUtc = DateTime.UtcNow };
    }

    private IngestionConfigSummaryDto BuildConfigSummary()
    {
        var nbaDir = Path.GetFullPath(options.ScraperDataDir);
        var nhlDir = Path.GetFullPath(options.NhlScraperDataDir);

        return new IngestionConfigSummaryDto(
            ScraperDir: options.ScraperDir,
            NbaDataDir: nbaDir,
            NhlDataDir: nhlDir,
            NbaDataDirExists: Directory.Exists(nbaDir),
            NhlDataDirExists: Directory.Exists(nhlDir),
            NbaProxyConfigured: !string.IsNullOrWhiteSpace(options.NbaProxyUrl),
            EnableAutoScheduler: options.EnableAutoScheduler,
            EnableNhl: options.EnableNhl,
            IngestOnStartup: options.IngestOnStartup,
            IngestApiKeyConfigured: !string.IsNullOrWhiteSpace(options.IngestApiKey));
    }

    private static List<IntegrityCheckItemDto> BuildIntegrityChecks(
        AdminDiagnosticsSnapshotView snap,
        int stuckRuns,
        DateTime now)
    {
        var checks = new List<IntegrityCheckItemDto>(7);

        // Check 1: NBA Team & DNA Coverage
        var nbaTeamStatus = snap.NbaTeams == 0
            ? IntegrityCheckStatus.Fail
            : (snap.NbaTeams >= 30 && snap.DistinctNbaDnaTeams >= 30 ? IntegrityCheckStatus.Pass : IntegrityCheckStatus.Warn);
        checks.Add(new IntegrityCheckItemDto(
            Key: "nba-team-dna",
            Category: "NBA",
            Label: "NBA Team & DNA Coverage",
            Status: nbaTeamStatus,
            Summary: $"{snap.NbaTeams}/30 teams · {snap.DistinctNbaDnaTeams}/30 DNA profiles",
            Detail: nbaTeamStatus == IntegrityCheckStatus.Pass
                ? "All 30 NBA franchises and Team DNA stat profiles are populated."
                : "Expected 30 NBA teams and 30 distinct Team DNA stat profiles."));

        // Check 2: NBA Completed Game Detail Coverage
        var nbaGameCovStatus = snap.CompletedNbaGames == 0
            ? IntegrityCheckStatus.Fail
            : (snap.NbaMissingPbp == 0 && snap.NbaMissingLogs == 0 && snap.NbaMissingShots == 0
                ? IntegrityCheckStatus.Pass
                : IntegrityCheckStatus.Warn);
        checks.Add(new IntegrityCheckItemDto(
            Key: "nba-game-coverage",
            Category: "NBA",
            Label: "NBA Completed Game Coverage",
            Status: nbaGameCovStatus,
            Summary: $"{snap.CompletedNbaGames:N0} final games · {snap.NbaMissingPbp} no PBP · {snap.NbaMissingLogs} no logs",
            Detail: snap.CompletedNbaGames == 0
                ? "No completed NBA games found in PostgreSQL."
                : $"Missing across completed NBA games: {snap.NbaMissingPbp} play-by-play, {snap.NbaMissingLogs} player logs, {snap.NbaMissingShots} shot charts."));

        // Check 3: NHL Team Coverage
        var nhlTeamStatus = snap.NhlTeams == 0
            ? IntegrityCheckStatus.Fail
            : (snap.NhlTeams >= 32 ? IntegrityCheckStatus.Pass : IntegrityCheckStatus.Warn);
        checks.Add(new IntegrityCheckItemDto(
            Key: "nhl-team-coverage",
            Category: "NHL",
            Label: "NHL Team Coverage",
            Status: nhlTeamStatus,
            Summary: $"{snap.NhlTeams}/32 teams · {snap.NhlPlayers:N0} players",
            Detail: nhlTeamStatus == IntegrityCheckStatus.Pass
                ? "All 32 NHL franchises are populated in PostgreSQL."
                : "Expected 32 NHL teams in NhlTeams."));

        // Check 4: NHL Completed Game Detail Coverage
        var nhlGameCovStatus = snap.CompletedNhlGames == 0
            ? IntegrityCheckStatus.Fail
            : (snap.NhlMissingPbp == 0 && snap.NhlMissingLogs == 0 && snap.NhlMissingShots == 0
                ? IntegrityCheckStatus.Pass
                : IntegrityCheckStatus.Warn);
        checks.Add(new IntegrityCheckItemDto(
            Key: "nhl-game-coverage",
            Category: "NHL",
            Label: "NHL Completed Game Coverage",
            Status: nhlGameCovStatus,
            Summary: $"{snap.CompletedNhlGames:N0} final games · {snap.NhlMissingPbp} no PBP · {snap.NhlMissingLogs} no logs",
            Detail: snap.CompletedNhlGames == 0
                ? "No completed NHL games found in PostgreSQL."
                : $"Missing across final NHL games: {snap.NhlMissingPbp} play-by-play, {snap.NhlMissingLogs} skater logs, {snap.NhlMissingShots} shot charts. Goal replays available for {snap.NhlGamesWithReplays:N0}/{snap.CompletedNhlGames:N0} games."));

        // Check 5: Prediction Ledger & Grading
        var predStatus = snap.PredictionSnapshots > 0 && snap.PastDueUngradedPredictions == 0
            ? IntegrityCheckStatus.Pass
            : IntegrityCheckStatus.Warn;
        checks.Add(new IntegrityCheckItemDto(
            Key: "prediction-grading",
            Category: "Predictions",
            Label: "Prediction Ledger & Grading",
            Status: predStatus,
            Summary: $"{snap.GradedPredictionSnapshots:N0}/{snap.PredictionSnapshots:N0} graded · {snap.PastDueUngradedPredictions} past-due",
            Detail: snap.PastDueUngradedPredictions > 0
                ? $"{snap.PastDueUngradedPredictions} completed game(s) still have ungraded prediction snapshots (NBA graded: {snap.NbaGradedPredictions:N0}, NHL graded: {snap.NhlGradedPredictions:N0}). Run Snapshot Sync on the Jobs tab."
                : $"All completed snapped games are graded (NBA graded: {snap.NbaGradedPredictions:N0}, NHL graded: {snap.NhlGradedPredictions:N0})."));

        // Check 6: Ingestion & Injury Freshness (live age against persisted timestamps)
        var freshnessStatus = snap.LatestOverallIngestUtc is null
            ? IntegrityCheckStatus.Fail
            : (now - DateTime.SpecifyKind(snap.LatestOverallIngestUtc.Value, DateTimeKind.Utc)) <= TimeSpan.FromHours(36)
                ? IntegrityCheckStatus.Pass
                : (now - DateTime.SpecifyKind(snap.LatestOverallIngestUtc.Value, DateTimeKind.Utc)) <= TimeSpan.FromHours(72)
                    ? IntegrityCheckStatus.Warn
                    : IntegrityCheckStatus.Fail;

        checks.Add(new IntegrityCheckItemDto(
            Key: "ingestion-freshness",
            Category: "Freshness",
            Label: "Ingestion & Injury Freshness",
            Status: freshnessStatus,
            Summary: $"NBA {FormatAge(snap.LatestNbaIngestUtc, now)} · NHL {FormatAge(snap.LatestNhlIngestUtc, now)}",
            Detail: $"Latest injuries: NBA {FormatAge(snap.LatestNbaInjuryUtc, now)}, NHL {FormatAge(snap.LatestNhlInjuryUtc, now)}. Latest Team DNA snapshot: {FormatAge(snap.LatestDnaSnapshotUtc, now)}."));

        // Check 7: Stuck Scraper Runs (live)
        var stuckStatus = stuckRuns == 0 ? IntegrityCheckStatus.Pass : IntegrityCheckStatus.Warn;
        checks.Add(new IntegrityCheckItemDto(
            Key: "stuck-scraper-runs",
            Category: "Pipeline",
            Label: "Stuck Scraper Runs",
            Status: stuckStatus,
            Summary: stuckRuns == 0 ? "No stuck runs" : $"{stuckRuns} stuck (>30m)",
            Detail: stuckRuns == 0
                ? "No ScraperRuns rows have remained in Running state for more than 30 minutes."
                : $"{stuckRuns} scraper run(s) started over 30 minutes ago are still marked Running."));

        return checks;
    }

    private static bool IsNhlFile(string relativePath, string dataset) =>
        relativePath.StartsWith("nhl/", StringComparison.OrdinalIgnoreCase)
        || dataset.StartsWith("nhl_", StringComparison.OrdinalIgnoreCase)
        || string.Equals(dataset, "skater_season_stats", StringComparison.OrdinalIgnoreCase)
        || string.Equals(dataset, "goalie_season_stats", StringComparison.OrdinalIgnoreCase);

    private static string FormatAge(DateTime? utc, DateTime nowUtc)
    {
        if (!utc.HasValue) return "never";
        var elapsed = nowUtc - DateTime.SpecifyKind(utc.Value, DateTimeKind.Utc);
        if (elapsed < TimeSpan.Zero) return "just now";
        if (elapsed.TotalMinutes < 60) return $"{Math.Max(1, (int)elapsed.TotalMinutes)}m ago";
        if (elapsed.TotalHours < 48) return $"{(int)elapsed.TotalHours}h ago";
        return $"{(int)elapsed.TotalDays}d ago";
    }
}
