using Chalkboard.Core.Admin;
using Chalkboard.Core.Auth;
using Chalkboard.Core.Common;
using Chalkboard.Core.Features;
using Chalkboard.Data.Admin;
using Chalkboard.Data.Auth;
using Chalkboard.Data.Dna;
using Chalkboard.Data.Features;
using Chalkboard.Data.Ingestion;
using Mediator;

namespace Chalkboard.Application.Features.Admin;

public sealed record AdminDashboardPageVm(
    AdminObservabilityDashboardDto? Dashboard,
    UsageDashboardDto? Usage,
    AdminDataIntegrityDto? Integrity,
    AdminIngestionOverviewDto? Ingestion,
    AdminAlertSummaryDto Alerts,
    IReadOnlyList<UserAccountDto> Users,
    IReadOnlyList<FeatureGroupAdminDto> FeatureGroups,
    AdminOperationsSnapshotDto Operations,
    IReadOnlyList<ScheduledJobAdminRowDto> ScheduledJobs);

public sealed record GetAdminDashboardPageQuery(int UsageWindowDays = 30) : IQuery<Result<AdminDashboardPageVm>>;

public sealed class GetAdminDashboardPageQueryHandler(
    ScraperObservabilityService observability,
    BackgroundJobService backgroundJobs,
    ScheduledJobConfigService scheduledJobs,
    UsageAnalyticsService usageAnalytics,
    AdminDiagnosticsService diagnostics,
    AuthService authService,
    FeatureFlagService featureFlagService) : IQueryHandler<GetAdminDashboardPageQuery, Result<AdminDashboardPageVm>>
{
    public async ValueTask<Result<AdminDashboardPageVm>> Handle(
        GetAdminDashboardPageQuery query,
        CancellationToken cancellationToken)
    {
        var dashTask = observability.GetAdminDashboardAsync(cancellationToken);
        var opsTask = backgroundJobs.GetOperationsSnapshotAsync(cancellationToken);
        var scheduledTask = scheduledJobs.GetAllForAdminAsync(cancellationToken);
        var usageTask = usageAnalytics.GetDashboardAsync(query.UsageWindowDays, cancellationToken);
        var integrityTask = diagnostics.GetDataIntegrityAsync(cancellationToken);
        var ingestionTask = diagnostics.GetIngestionOverviewAsync(cancellationToken);
        var usersTask = authService.GetAllUsersAsync(cancellationToken);
        var flagsTask = featureFlagService.GetAdminGroupsAsync(cancellationToken);
        await Task.WhenAll(dashTask, opsTask, scheduledTask, usageTask, integrityTask, ingestionTask, usersTask, flagsTask);

        var dashRes = await dashTask;
        if (dashRes.TryGetError(out var dashErr))
            return Result.Failure<AdminDashboardPageVm>(dashErr);

        var dashboard = dashRes.TryGetValue(out var d) ? d : null;
        var operations = (await opsTask).TryGetValue(out var op) ? op : AdminOperationsSnapshotDto.Empty;
        var scheduled = (await scheduledTask).TryGetValue(out var sj) ? sj : [];
        var usage = (await usageTask).TryGetValue(out var us) ? us : null;
        var integrity = (await integrityTask).TryGetValue(out var ig) ? ig : null;
        var ingestion = (await ingestionTask).TryGetValue(out var ing) ? ing : null;
        var users = (await usersTask).TryGetValue(out var u) ? u : [];
        var groups = (await flagsTask).TryGetValue(out var g) ? g : [];

        var alerts = dashboard is not null && integrity is not null && ingestion is not null
            ? diagnostics.BuildAlertSummary(integrity, ingestion, dashboard.NbaStatus, dashboard.NhlStatus)
            : AdminAlertSummaryDto.Empty;

        return Result.Success(new AdminDashboardPageVm(dashboard, usage, integrity, ingestion, alerts, users, groups, operations, scheduled));
    }
}

public sealed record GetAdminAlertSummaryQuery : IQuery<Result<AdminAlertSummaryDto>>;

public sealed class GetAdminAlertSummaryQueryHandler(AdminDiagnosticsService diagnostics)
    : IQueryHandler<GetAdminAlertSummaryQuery, Result<AdminAlertSummaryDto>>
{
    public async ValueTask<Result<AdminAlertSummaryDto>> Handle(
        GetAdminAlertSummaryQuery query,
        CancellationToken cancellationToken) =>
        await diagnostics.GetAlertSummaryAsync(cancellationToken);
}

public sealed record RefreshAdminDiagnosticsCommand : ICommand<Result>;

public sealed class RefreshAdminDiagnosticsCommandHandler(AdminDiagnosticsService diagnostics)
    : ICommandHandler<RefreshAdminDiagnosticsCommand, Result>
{
    public async ValueTask<Result> Handle(
        RefreshAdminDiagnosticsCommand command,
        CancellationToken cancellationToken)
    {
        await diagnostics.RefreshMaterializedViewAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed record GetAdminObservabilityStatusQuery : IQuery<Result<AdminObservabilityDashboardDto>>;

public sealed class GetAdminObservabilityStatusQueryHandler(ScraperObservabilityService observability)
    : IQueryHandler<GetAdminObservabilityStatusQuery, Result<AdminObservabilityDashboardDto>>
{
    public async ValueTask<Result<AdminObservabilityDashboardDto>> Handle(
        GetAdminObservabilityStatusQuery query,
        CancellationToken cancellationToken) =>
        await observability.GetAdminDashboardAsync(cancellationToken);
}

public sealed record GetAdminUsageAnalyticsQuery(int Days = 30) : IQuery<Result<UsageDashboardDto>>;

public sealed class GetAdminUsageAnalyticsQueryHandler(UsageAnalyticsService usageAnalytics)
    : IQueryHandler<GetAdminUsageAnalyticsQuery, Result<UsageDashboardDto>>
{
    public async ValueTask<Result<UsageDashboardDto>> Handle(
        GetAdminUsageAnalyticsQuery query,
        CancellationToken cancellationToken) =>
        await usageAnalytics.GetDashboardAsync(query.Days, cancellationToken);
}

public sealed record RunUsageRollupCommand(int RetentionDays = 30) : ICommand<Result<UsageRollupResultDto>>;

public sealed class RunUsageRollupCommandHandler(UsageAnalyticsService usageAnalytics)
    : ICommandHandler<RunUsageRollupCommand, Result<UsageRollupResultDto>>
{
    public async ValueTask<Result<UsageRollupResultDto>> Handle(
        RunUsageRollupCommand command,
        CancellationToken cancellationToken) =>
        await usageAnalytics.RollupAndPruneAsync(command.RetentionDays, cancellationToken);
}

public sealed record GetAdminDataIntegrityQuery : IQuery<Result<AdminDataIntegrityDto>>;

public sealed class GetAdminDataIntegrityQueryHandler(AdminDiagnosticsService diagnostics)
    : IQueryHandler<GetAdminDataIntegrityQuery, Result<AdminDataIntegrityDto>>
{
    public async ValueTask<Result<AdminDataIntegrityDto>> Handle(
        GetAdminDataIntegrityQuery query,
        CancellationToken cancellationToken) =>
        await diagnostics.GetDataIntegrityAsync(cancellationToken);
}

public sealed record GetAdminIngestionOverviewQuery : IQuery<Result<AdminIngestionOverviewDto>>;

public sealed class GetAdminIngestionOverviewQueryHandler(AdminDiagnosticsService diagnostics)
    : IQueryHandler<GetAdminIngestionOverviewQuery, Result<AdminIngestionOverviewDto>>
{
    public async ValueTask<Result<AdminIngestionOverviewDto>> Handle(
        GetAdminIngestionOverviewQuery query,
        CancellationToken cancellationToken) =>
        await diagnostics.GetIngestionOverviewAsync(cancellationToken);
}

public sealed record SyncPredictionSnapshotsCommand(SportKind Sport) : ICommand<Result<int>>;

public sealed class SyncPredictionSnapshotsCommandHandler(
    TeamDnaService teamDnaService,
    AdminDiagnosticsService diagnostics)
    : ICommandHandler<SyncPredictionSnapshotsCommand, Result<int>>
{
    public async ValueTask<Result<int>> Handle(
        SyncPredictionSnapshotsCommand command,
        CancellationToken cancellationToken)
    {
        var synced = await teamDnaService.SyncDailyPredictionSnapshotsAsync(command.Sport, cancellationToken);
        await diagnostics.TryRefreshMaterializedViewSafeAsync($"ManualSnapshotSync:{command.Sport}", cancellationToken);
        return Result.Success(synced);
    }
}

public sealed record SetAutoSchedulePausedCommand(string Sport, bool Paused) : ICommand<Result>;

public sealed class SetAutoSchedulePausedCommandHandler(ScraperObservabilityService observability)
    : ICommandHandler<SetAutoSchedulePausedCommand, Result>
{
    public async ValueTask<Result> Handle(
        SetAutoSchedulePausedCommand command,
        CancellationToken cancellationToken)
    {
        await observability.SetAutoSchedulePausedAsync(command.Sport, command.Paused, cancellationToken);
        return Result.Success();
    }
}

public sealed record ClearStuckScraperRunsCommand(long? RunId = null) : ICommand<Result<int>>;

public sealed class ClearStuckScraperRunsCommandHandler(ScraperObservabilityService observability)
    : ICommandHandler<ClearStuckScraperRunsCommand, Result<int>>
{
    public async ValueTask<Result<int>> Handle(
        ClearStuckScraperRunsCommand command,
        CancellationToken cancellationToken) =>
        await observability.ClearStuckRunsAsync(command.RunId, cancellationToken);
}

public sealed record ClearPipelineErrorCommand(string Sport) : ICommand<Result>;

public sealed class ClearPipelineErrorCommandHandler(ScraperObservabilityService observability)
    : ICommandHandler<ClearPipelineErrorCommand, Result>
{
    public async ValueTask<Result> Handle(
        ClearPipelineErrorCommand command,
        CancellationToken cancellationToken) =>
        await observability.ClearPipelineErrorAsync(command.Sport, cancellationToken);
}

public sealed record UpdateUserRoleCommand(int UserId, string NewRole) : ICommand<Result<UserAccountDto>>;

public sealed class UpdateUserRoleCommandHandler(AuthService authService)
    : ICommandHandler<UpdateUserRoleCommand, Result<UserAccountDto>>
{
    public async ValueTask<Result<UserAccountDto>> Handle(
        UpdateUserRoleCommand command,
        CancellationToken cancellationToken) =>
        await authService.UpdateUserRoleAsync(command.UserId, command.NewRole, cancellationToken);
}

public sealed record SetFeatureFlagCommand(string Key, bool IsEnabled, string? UpdatedBy) : ICommand<Result>;

public sealed class SetFeatureFlagCommandHandler(FeatureFlagService featureFlagService)
    : ICommandHandler<SetFeatureFlagCommand, Result>
{
    public async ValueTask<Result> Handle(
        SetFeatureFlagCommand command,
        CancellationToken cancellationToken) =>
        await featureFlagService.SetFlagAsync(command.Key, command.IsEnabled, command.UpdatedBy, cancellationToken);
}

public sealed record SetAllFeatureFlagsCommand(bool IsEnabled, string? UpdatedBy) : ICommand<Result>;

public sealed class SetAllFeatureFlagsCommandHandler(FeatureFlagService featureFlagService)
    : ICommandHandler<SetAllFeatureFlagsCommand, Result>
{
    public async ValueTask<Result> Handle(
        SetAllFeatureFlagsCommand command,
        CancellationToken cancellationToken) =>
        await featureFlagService.SetAllFlagsAsync(command.IsEnabled, command.UpdatedBy, cancellationToken);
}

public sealed record RunScraperCommand(
    SportKind Sport,
    bool ForceIngest,
    int MaxGames,
    IReadOnlyList<string>? Jobs = null,
    double DelaySeconds = 0.9,
    string TriggerType = "Manual",
    Action<string>? OnOutputLine = null) : ICommand<Result<ScrapeAndIngestSummary>>;

public sealed class RunScraperCommandHandler(
    NbaScraperRunnerService nbaRunner,
    NhlScraperRunnerService nhlRunner) : ICommandHandler<RunScraperCommand, Result<ScrapeAndIngestSummary>>
{
    public async ValueTask<Result<ScrapeAndIngestSummary>> Handle(
        RunScraperCommand command,
        CancellationToken cancellationToken)
    {
        return command.Sport == SportKind.Nhl
            ? await nhlRunner.RunScraperAndIngestAsync(
                forceIngest: command.ForceIngest,
                maxGames: command.MaxGames,
                onOutputLine: command.OnOutputLine,
                jobs: command.Jobs,
                delaySeconds: command.DelaySeconds,
                triggerType: command.TriggerType,
                cancellationToken: cancellationToken)
            : await nbaRunner.RunScraperAndIngestAsync(
                forceIngest: command.ForceIngest,
                maxGames: command.MaxGames,
                onOutputLine: command.OnOutputLine,
                jobs: command.Jobs,
                delaySeconds: command.DelaySeconds,
                triggerType: command.TriggerType,
                cancellationToken: cancellationToken);
    }
}

public sealed record GetAdminOperationsSnapshotQuery : IQuery<Result<AdminOperationsSnapshotDto>>;

public sealed class GetAdminOperationsSnapshotQueryHandler(BackgroundJobService backgroundJobs)
    : IQueryHandler<GetAdminOperationsSnapshotQuery, Result<AdminOperationsSnapshotDto>>
{
    public async ValueTask<Result<AdminOperationsSnapshotDto>> Handle(
        GetAdminOperationsSnapshotQuery query,
        CancellationToken cancellationToken) =>
        await backgroundJobs.GetOperationsSnapshotAsync(cancellationToken);
}

public sealed record EnqueueScraperJobCommand(
    SportKind Sport,
    bool ForceIngest,
    int MaxGames,
    IReadOnlyList<string>? Jobs = null,
    double DelaySeconds = 0.6,
    string TriggerType = "Manual",
    string RequestedBy = "Admin") : ICommand<Result<BackgroundJobDto>>;

public sealed class EnqueueScraperJobCommandHandler(BackgroundJobService backgroundJobs)
    : ICommandHandler<EnqueueScraperJobCommand, Result<BackgroundJobDto>>
{
    public async ValueTask<Result<BackgroundJobDto>> Handle(
        EnqueueScraperJobCommand command,
        CancellationToken cancellationToken)
    {
        var sport = command.Sport == SportKind.Nhl ? BackgroundJobScopes.Nhl : BackgroundJobScopes.Nba;
        var lane = BackgroundJobService.DetermineLane(BackgroundJobTypes.ScrapeAndIngest, command.TriggerType, command.ForceIngest);
        var jobsSummary = command.Jobs is { Count: > 0 } ? $" ({string.Join(", ", command.Jobs)})" : string.Empty;
        var label = $"{sport} {command.TriggerType}{jobsSummary}";

        return await backgroundJobs.EnqueueAsync(
            jobType: BackgroundJobTypes.ScrapeAndIngest,
            lane: lane,
            scope: sport,
            label: label,
            payload: new ScrapeAndIngestJobPayload(
                Sport: sport,
                TriggerType: command.TriggerType,
                Jobs: command.Jobs,
                MaxGames: command.MaxGames,
                ForceIngest: command.ForceIngest,
                DelaySeconds: command.DelaySeconds),
            requestedBy: command.RequestedBy,
            deduplicateExactQueued: true,
            cancellationToken: cancellationToken);
    }
}

public sealed record EnqueueIngestJobCommand(
    SportKind Sport,
    bool Force = false,
    string RequestedBy = "Admin") : ICommand<Result<BackgroundJobDto>>;

public sealed class EnqueueIngestJobCommandHandler(BackgroundJobService backgroundJobs)
    : ICommandHandler<EnqueueIngestJobCommand, Result<BackgroundJobDto>>
{
    public async ValueTask<Result<BackgroundJobDto>> Handle(
        EnqueueIngestJobCommand command,
        CancellationToken cancellationToken)
    {
        var sport = command.Sport == SportKind.Nhl ? BackgroundJobScopes.Nhl : BackgroundJobScopes.Nba;
        var mode = command.Force ? "Force Re-Ingest" : "Disk Ingest";
        var label = $"{sport} {mode}";

        return await backgroundJobs.EnqueueAsync(
            jobType: BackgroundJobTypes.IngestFromDisk,
            lane: BackgroundJobLanes.Heavy,
            scope: sport,
            label: label,
            payload: new IngestFromDiskJobPayload(sport, command.Force),
            requestedBy: command.RequestedBy,
            deduplicateExactQueued: true,
            cancellationToken: cancellationToken);
    }
}

public sealed record EnqueueSnapshotSyncJobCommand(
    SportKind Sport,
    string RequestedBy = "Admin") : ICommand<Result<BackgroundJobDto>>;

public sealed class EnqueueSnapshotSyncJobCommandHandler(BackgroundJobService backgroundJobs)
    : ICommandHandler<EnqueueSnapshotSyncJobCommand, Result<BackgroundJobDto>>
{
    public async ValueTask<Result<BackgroundJobDto>> Handle(
        EnqueueSnapshotSyncJobCommand command,
        CancellationToken cancellationToken)
    {
        var sport = command.Sport == SportKind.Nhl ? BackgroundJobScopes.Nhl : BackgroundJobScopes.Nba;
        return await backgroundJobs.EnqueueAsync(
            jobType: BackgroundJobTypes.SyncSnapshots,
            lane: BackgroundJobLanes.Fast,
            scope: sport,
            label: $"{sport} Snapshot Sync",
            payload: new SyncSnapshotsJobPayload(sport),
            requestedBy: command.RequestedBy,
            deduplicateExactQueued: true,
            cancellationToken: cancellationToken);
    }
}

public sealed record EnqueueUsageRollupJobCommand(
    int RetentionDays = 30,
    string RequestedBy = "Admin") : ICommand<Result<BackgroundJobDto>>;

public sealed class EnqueueUsageRollupJobCommandHandler(BackgroundJobService backgroundJobs)
    : ICommandHandler<EnqueueUsageRollupJobCommand, Result<BackgroundJobDto>>
{
    public async ValueTask<Result<BackgroundJobDto>> Handle(
        EnqueueUsageRollupJobCommand command,
        CancellationToken cancellationToken) =>
        await backgroundJobs.EnqueueAsync(
            jobType: BackgroundJobTypes.UsageRollup,
            lane: BackgroundJobLanes.Fast,
            scope: BackgroundJobScopes.System,
            label: "Usage Analytics Rollup",
            payload: new UsageRollupJobPayload(command.RetentionDays),
            requestedBy: command.RequestedBy,
            deduplicateExactQueued: true,
            cancellationToken: cancellationToken);
}

public sealed record EnqueueRefreshDiagnosticsJobCommand(
    string RequestedBy = "Admin") : ICommand<Result<BackgroundJobDto>>;

public sealed class EnqueueRefreshDiagnosticsJobCommandHandler(BackgroundJobService backgroundJobs)
    : ICommandHandler<EnqueueRefreshDiagnosticsJobCommand, Result<BackgroundJobDto>>
{
    public async ValueTask<Result<BackgroundJobDto>> Handle(
        EnqueueRefreshDiagnosticsJobCommand command,
        CancellationToken cancellationToken) =>
        await backgroundJobs.EnqueueAsync(
            jobType: BackgroundJobTypes.RefreshDiagnostics,
            lane: BackgroundJobLanes.Fast,
            scope: BackgroundJobScopes.System,
            label: "Refresh Diagnostics View",
            payload: new { },
            requestedBy: command.RequestedBy,
            deduplicateExactQueued: true,
            cancellationToken: cancellationToken);
}

public sealed record CancelBackgroundJobCommand(long JobId) : ICommand<Result>;

public sealed class CancelBackgroundJobCommandHandler(BackgroundJobService backgroundJobs)
    : ICommandHandler<CancelBackgroundJobCommand, Result>
{
    public async ValueTask<Result> Handle(
        CancelBackgroundJobCommand command,
        CancellationToken cancellationToken) =>
        await backgroundJobs.RequestCancelAsync(command.JobId, cancellationToken);
}

public sealed record SetScheduledJobEnabledCommand(
    string Key,
    bool IsEnabled,
    string? UpdatedBy) : ICommand<Result>;

public sealed class SetScheduledJobEnabledCommandHandler(ScheduledJobConfigService scheduledJobs)
    : ICommandHandler<SetScheduledJobEnabledCommand, Result>
{
    public async ValueTask<Result> Handle(
        SetScheduledJobEnabledCommand command,
        CancellationToken cancellationToken) =>
        await scheduledJobs.SetEnabledAsync(command.Key, command.IsEnabled, command.UpdatedBy, cancellationToken);
}

public sealed record RunScheduledJobNowCommand(
    string Key,
    string RequestedBy = "Admin") : ICommand<Result<BackgroundJobDto>>;

public sealed class RunScheduledJobNowCommandHandler(BackgroundJobService backgroundJobs)
    : ICommandHandler<RunScheduledJobNowCommand, Result<BackgroundJobDto>>
{
    public async ValueTask<Result<BackgroundJobDto>> Handle(
        RunScheduledJobNowCommand command,
        CancellationToken cancellationToken)
    {
        if (!ScheduledJobCatalog.TryGet(command.Key, out var def) || def is null)
            return Result.Failure<BackgroundJobDto>(Error.BadRequest("ScheduledJob.InvalidKey", $"Unknown scheduled job '{command.Key}'."));

        object payload = def.Key switch
        {
            ScheduledJobKeys.NbaDynamicWaves => new ScrapeAndIngestJobPayload(
                BackgroundJobScopes.Nba, "PostGameWave", DynamicSchedulePlanner.NbaPartialJobs, 10, false, 0.25),
            ScheduledJobKeys.NhlDynamicWaves => new ScrapeAndIngestJobPayload(
                BackgroundJobScopes.Nhl, "PostGameWave", DynamicSchedulePlanner.NhlPartialJobs, 15, false, 0.6),
            ScheduledJobKeys.UsageRollup => new UsageRollupJobPayload(30),
            _ => new { }
        };

        return await backgroundJobs.EnqueueAsync(
            jobType: def.JobType,
            lane: def.Lane,
            scope: def.Scope,
            label: def.DisplayName,
            payload: payload,
            requestedBy: command.RequestedBy,
            deduplicateExactQueued: true,
            cancellationToken: cancellationToken);
    }
}
