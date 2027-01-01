using Chalkboard.Core.Admin;
using Chalkboard.Core.Common;
using Chalkboard.Core.Sources;
using Chalkboard.Data.Entities;
using Chalkboard.Data.Ingestion;
using Microsoft.EntityFrameworkCore;

namespace Chalkboard.Data.Admin;

public sealed class AdminDiagnosticsService(
    IDbContextFactory<ChalkboardDbContext> dbFactory,
    IngestionOptions options)
{
    public async Task<Result<AdminDataIntegrityDto>> GetDataIntegrityAsync(
        CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var now = DateTime.UtcNow;

        // 1. Grouped PostgreSQL table inventory
        var nbaTeams = await db.Teams.AsNoTracking().CountAsync(cancellationToken);
        var nbaPlayers = await db.Players.AsNoTracking().CountAsync(cancellationToken);
        var nbaScheduledGames = await db.ScheduledGames.AsNoTracking().CountAsync(cancellationToken);
        var nbaGames = await db.Games.AsNoTracking().CountAsync(cancellationToken);
        var nbaPlayerGameLogs = await db.PlayerGameLogs.AsNoTracking().CountAsync(cancellationToken);
        var nbaShots = await db.Shots.AsNoTracking().CountAsync(cancellationToken);
        var nbaPlayByPlayEvents = await db.PlayByPlayEvents.AsNoTracking().CountAsync(cancellationToken);
        var nbaTeamDnaStats = await db.NbaTeamDnaStats.AsNoTracking().CountAsync(cancellationToken);
        var nbaInjuries = await db.PlayerInjuries.AsNoTracking().CountAsync(cancellationToken);

        var nhlTeams = await db.NhlTeams.AsNoTracking().CountAsync(cancellationToken);
        var nhlPlayers = await db.NhlPlayers.AsNoTracking().CountAsync(cancellationToken);
        var nhlGames = await db.NhlGames.AsNoTracking().CountAsync(cancellationToken);
        var nhlSkaterGameLogs = await db.NhlSkaterGameLogs.AsNoTracking().CountAsync(cancellationToken);
        var nhlGoalieGameLogs = await db.NhlGoalieGameLogs.AsNoTracking().CountAsync(cancellationToken);
        var nhlShots = await db.NhlShots.AsNoTracking().CountAsync(cancellationToken);
        var nhlPlayByPlayEvents = await db.NhlPlayByPlayEvents.AsNoTracking().CountAsync(cancellationToken);
        var nhlGoalReplays = await db.NhlGoalReplays.AsNoTracking().CountAsync(cancellationToken);
        var nhlInjuries = await db.NhlPlayerInjuries.AsNoTracking().CountAsync(cancellationToken);

        var ingestedFilesCount = await db.IngestedFiles.AsNoTracking().CountAsync(cancellationToken);
        var teamDnaSnapshots = await db.TeamDnaSnapshots.AsNoTracking().CountAsync(cancellationToken);
        var predictionSnapshots = await db.GamePredictionSnapshots.AsNoTracking().CountAsync(cancellationToken);
        var gradedPredictionSnapshots = await db.GamePredictionSnapshots.AsNoTracking().CountAsync(s => s.IsGraded, cancellationToken);
        var usageEvents = await db.UsageEvents.AsNoTracking().CountAsync(cancellationToken);
        var usageDailyRollups = await db.UsageDailyRollups.AsNoTracking().CountAsync(cancellationToken);
        var scraperRuns = await db.ScraperRuns.AsNoTracking().CountAsync(cancellationToken);

        var inventory = new DatabaseInventoryDto(
            NbaTeams: nbaTeams,
            NbaPlayers: nbaPlayers,
            NbaScheduledGames: nbaScheduledGames,
            NbaGames: nbaGames,
            NbaPlayerGameLogs: nbaPlayerGameLogs,
            NbaShots: nbaShots,
            NbaPlayByPlayEvents: nbaPlayByPlayEvents,
            NbaTeamDnaStats: nbaTeamDnaStats,
            NbaInjuries: nbaInjuries,
            NhlTeams: nhlTeams,
            NhlPlayers: nhlPlayers,
            NhlGames: nhlGames,
            NhlSkaterGameLogs: nhlSkaterGameLogs,
            NhlGoalieGameLogs: nhlGoalieGameLogs,
            NhlShots: nhlShots,
            NhlPlayByPlayEvents: nhlPlayByPlayEvents,
            NhlGoalReplays: nhlGoalReplays,
            NhlInjuries: nhlInjuries,
            IngestedFiles: ingestedFilesCount,
            TeamDnaSnapshots: teamDnaSnapshots,
            PredictionSnapshots: predictionSnapshots,
            GradedPredictionSnapshots: gradedPredictionSnapshots,
            UsageEvents: usageEvents,
            UsageDailyRollups: usageDailyRollups,
            ScraperRuns: scraperRuns);

        var checks = new List<IntegrityCheckItemDto>(7);

        // Check 1: NBA Team & DNA Coverage
        var distinctNbaDnaTeams = await db.NbaTeamDnaStats
            .AsNoTracking()
            .Select(x => x.TeamAbbreviation)
            .Distinct()
            .CountAsync(cancellationToken);
        var nbaTeamStatus = nbaTeams == 0
            ? IntegrityCheckStatus.Fail
            : (nbaTeams >= 30 && distinctNbaDnaTeams >= 30 ? IntegrityCheckStatus.Pass : IntegrityCheckStatus.Warn);
        checks.Add(new IntegrityCheckItemDto(
            Key: "nba-team-dna",
            Category: "NBA",
            Label: "NBA Team & DNA Coverage",
            Status: nbaTeamStatus,
            Summary: $"{nbaTeams}/30 teams · {distinctNbaDnaTeams}/30 DNA profiles",
            Detail: nbaTeamStatus == IntegrityCheckStatus.Pass
                ? "All 30 NBA franchises and Team DNA stat profiles are populated."
                : "Expected 30 NBA teams and 30 distinct Team DNA stat profiles."));

        // Check 2: NBA Completed Game Detail Coverage
        var completedNbaGameIds = (await db.Games
            .AsNoTracking()
            .Where(g => g.HomeScore != null && g.AwayScore != null)
            .Select(g => g.GameId)
            .ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var nbaPbpGameIds = (await db.PlayByPlayEvents
            .AsNoTracking()
            .Select(e => e.GameId)
            .Distinct()
            .ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var nbaLogGameIds = (await db.PlayerGameLogs
            .AsNoTracking()
            .Select(l => l.GameId)
            .Distinct()
            .ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var nbaShotGameIds = (await db.Shots
            .AsNoTracking()
            .Select(s => s.GameId)
            .Distinct()
            .ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var nbaMissingPbp = completedNbaGameIds.Count(id => !nbaPbpGameIds.Contains(id));
        var nbaMissingLogs = completedNbaGameIds.Count(id => !nbaLogGameIds.Contains(id));
        var nbaMissingShots = completedNbaGameIds.Count(id => !nbaShotGameIds.Contains(id));

        var nbaGameCovStatus = completedNbaGameIds.Count == 0
            ? IntegrityCheckStatus.Fail
            : (nbaMissingPbp == 0 && nbaMissingLogs == 0 && nbaMissingShots == 0
                ? IntegrityCheckStatus.Pass
                : IntegrityCheckStatus.Warn);
        checks.Add(new IntegrityCheckItemDto(
            Key: "nba-game-coverage",
            Category: "NBA",
            Label: "NBA Completed Game Coverage",
            Status: nbaGameCovStatus,
            Summary: $"{completedNbaGameIds.Count:N0} final games · {nbaMissingPbp} no PBP · {nbaMissingLogs} no logs",
            Detail: completedNbaGameIds.Count == 0
                ? "No completed NBA games found in PostgreSQL."
                : $"Missing across completed NBA games: {nbaMissingPbp} play-by-play, {nbaMissingLogs} player logs, {nbaMissingShots} shot charts."));

        // Check 3: NHL Team Coverage
        var nhlTeamStatus = nhlTeams == 0
            ? IntegrityCheckStatus.Fail
            : (nhlTeams >= 32 ? IntegrityCheckStatus.Pass : IntegrityCheckStatus.Warn);
        checks.Add(new IntegrityCheckItemDto(
            Key: "nhl-team-coverage",
            Category: "NHL",
            Label: "NHL Team Coverage",
            Status: nhlTeamStatus,
            Summary: $"{nhlTeams}/32 teams · {nhlPlayers:N0} players",
            Detail: nhlTeamStatus == IntegrityCheckStatus.Pass
                ? "All 32 NHL franchises are populated in PostgreSQL."
                : "Expected 32 NHL teams in NhlTeams."));

        // Check 4: NHL Completed Game Detail Coverage
        var completedNhlGameIds = (await db.NhlGames
            .AsNoTracking()
            .Where(g => g.GameStatus == 3)
            .Select(g => g.GameId)
            .ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var nhlPbpGameIds = (await db.NhlPlayByPlayEvents
            .AsNoTracking()
            .Select(e => e.GameId)
            .Distinct()
            .ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var nhlLogGameIds = (await db.NhlSkaterGameLogs
            .AsNoTracking()
            .Select(l => l.GameId)
            .Distinct()
            .ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var nhlShotGameIds = (await db.NhlShots
            .AsNoTracking()
            .Select(s => s.GameId)
            .Distinct()
            .ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var nhlReplayGameIds = (await db.NhlGoalReplays
            .AsNoTracking()
            .Select(r => r.GameId)
            .Distinct()
            .ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var nhlMissingPbp = completedNhlGameIds.Count(id => !nhlPbpGameIds.Contains(id));
        var nhlMissingLogs = completedNhlGameIds.Count(id => !nhlLogGameIds.Contains(id));
        var nhlMissingShots = completedNhlGameIds.Count(id => !nhlShotGameIds.Contains(id));
        var nhlWithReplays = completedNhlGameIds.Count(id => nhlReplayGameIds.Contains(id));

        var nhlGameCovStatus = completedNhlGameIds.Count == 0
            ? IntegrityCheckStatus.Fail
            : (nhlMissingPbp == 0 && nhlMissingLogs == 0 && nhlMissingShots == 0
                ? IntegrityCheckStatus.Pass
                : IntegrityCheckStatus.Warn);
        checks.Add(new IntegrityCheckItemDto(
            Key: "nhl-game-coverage",
            Category: "NHL",
            Label: "NHL Completed Game Coverage",
            Status: nhlGameCovStatus,
            Summary: $"{completedNhlGameIds.Count:N0} final games · {nhlMissingPbp} no PBP · {nhlMissingLogs} no logs",
            Detail: completedNhlGameIds.Count == 0
                ? "No completed NHL games found in PostgreSQL."
                : $"Missing across final NHL games: {nhlMissingPbp} play-by-play, {nhlMissingLogs} skater logs, {nhlMissingShots} shot charts. Goal replays available for {nhlWithReplays:N0}/{completedNhlGameIds.Count:N0} games."));

        // Check 5: Prediction Ledger & Grading
        var snapshots = await db.GamePredictionSnapshots
            .AsNoTracking()
            .Select(s => new { s.Sport, s.GameId, s.IsGraded })
            .ToListAsync(cancellationToken);

        var pastDueUngraded = snapshots.Count(s =>
            !s.IsGraded
            && (string.Equals(s.Sport, "NHL", StringComparison.OrdinalIgnoreCase)
                ? completedNhlGameIds.Contains(s.GameId)
                : completedNbaGameIds.Contains(s.GameId)));

        var nbaGraded = snapshots.Count(s => s.IsGraded && !string.Equals(s.Sport, "NHL", StringComparison.OrdinalIgnoreCase));
        var nhlGraded = snapshots.Count(s => s.IsGraded && string.Equals(s.Sport, "NHL", StringComparison.OrdinalIgnoreCase));

        var predStatus = predictionSnapshots > 0 && pastDueUngraded == 0
            ? IntegrityCheckStatus.Pass
            : IntegrityCheckStatus.Warn;
        checks.Add(new IntegrityCheckItemDto(
            Key: "prediction-grading",
            Category: "Predictions",
            Label: "Prediction Ledger & Grading",
            Status: predStatus,
            Summary: $"{gradedPredictionSnapshots:N0}/{predictionSnapshots:N0} graded · {pastDueUngraded} past-due",
            Detail: pastDueUngraded > 0
                ? $"{pastDueUngraded} completed game(s) still have ungraded prediction snapshots (NBA graded: {nbaGraded:N0}, NHL graded: {nhlGraded:N0}). Run Snapshot Sync on the Jobs tab."
                : $"All completed snapped games are graded (NBA graded: {nbaGraded:N0}, NHL graded: {nhlGraded:N0})."));

        // Check 6: Ingestion & Injury Freshness
        var fileDates = await db.IngestedFiles
            .AsNoTracking()
            .Select(f => new { f.RelativePath, f.Dataset, f.IngestedUtc })
            .ToListAsync(cancellationToken);

        DateTime? latestNbaIngest = fileDates
            .Where(f => !IsNhlFile(f.RelativePath, f.Dataset))
            .Select(f => (DateTime?)f.IngestedUtc)
            .Max();
        DateTime? latestNhlIngest = fileDates
            .Where(f => IsNhlFile(f.RelativePath, f.Dataset))
            .Select(f => (DateTime?)f.IngestedUtc)
            .Max();
        DateTime? latestOverallIngest = fileDates.Count > 0
            ? fileDates.Max(f => (DateTime?)f.IngestedUtc)
            : null;

        DateTime? latestNbaInjury = nbaInjuries > 0
            ? await db.PlayerInjuries.AsNoTracking().MaxAsync(i => (DateTime?)i.IngestedUtc, cancellationToken)
            : null;
        DateTime? latestNhlInjury = nhlInjuries > 0
            ? await db.NhlPlayerInjuries.AsNoTracking().MaxAsync(i => (DateTime?)i.IngestedUtc, cancellationToken)
            : null;
        DateTime? latestDnaSnapshot = teamDnaSnapshots > 0
            ? await db.TeamDnaSnapshots.AsNoTracking().MaxAsync(s => (DateTime?)s.CapturedUtc, cancellationToken)
            : null;

        var freshnessStatus = latestOverallIngest is null
            ? IntegrityCheckStatus.Fail
            : (now - DateTime.SpecifyKind(latestOverallIngest.Value, DateTimeKind.Utc)) <= TimeSpan.FromHours(36)
                ? IntegrityCheckStatus.Pass
                : (now - DateTime.SpecifyKind(latestOverallIngest.Value, DateTimeKind.Utc)) <= TimeSpan.FromHours(72)
                    ? IntegrityCheckStatus.Warn
                    : IntegrityCheckStatus.Fail;

        checks.Add(new IntegrityCheckItemDto(
            Key: "ingestion-freshness",
            Category: "Freshness",
            Label: "Ingestion & Injury Freshness",
            Status: freshnessStatus,
            Summary: $"NBA {FormatAge(latestNbaIngest, now)} · NHL {FormatAge(latestNhlIngest, now)}",
            Detail: $"Latest injuries: NBA {FormatAge(latestNbaInjury, now)}, NHL {FormatAge(latestNhlInjury, now)}. Latest Team DNA snapshot: {FormatAge(latestDnaSnapshot, now)}."));

        // Check 7: Stuck Scraper Runs
        var stuckCutoff = now.AddMinutes(-30);
        var stuckRuns = await db.ScraperRuns
            .AsNoTracking()
            .CountAsync(r => r.Status == "Running" && r.StartedUtc < stuckCutoff, cancellationToken);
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

        var passCount = checks.Count(c => c.Status == IntegrityCheckStatus.Pass);
        var warnCount = checks.Count(c => c.Status == IntegrityCheckStatus.Warn);
        var failCount = checks.Count(c => c.Status == IntegrityCheckStatus.Fail);

        return Result.Success(new AdminDataIntegrityDto(
            Checks: checks,
            PassCount: passCount,
            WarnCount: warnCount,
            FailCount: failCount,
            Inventory: inventory,
            GeneratedUtc: now));
    }

    public async Task<Result<AdminIngestionOverviewDto>> GetIngestionOverviewAsync(
        CancellationToken cancellationToken = default)
    {
        var nbaDir = Path.GetFullPath(options.ScraperDataDir);
        var nhlDir = Path.GetFullPath(options.NhlScraperDataDir);

        var config = new IngestionConfigSummaryDto(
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
