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
    IReadOnlyList<UserAccountDto> Users,
    IReadOnlyList<FeatureGroupAdminDto> FeatureGroups);

public sealed record GetAdminDashboardPageQuery : IQuery<Result<AdminDashboardPageVm>>;

public sealed class GetAdminDashboardPageQueryHandler(
    ScraperObservabilityService observability,
    AuthService authService,
    FeatureFlagService featureFlagService) : IQueryHandler<GetAdminDashboardPageQuery, Result<AdminDashboardPageVm>>
{
    public async ValueTask<Result<AdminDashboardPageVm>> Handle(
        GetAdminDashboardPageQuery query,
        CancellationToken cancellationToken)
    {
        var dashTask = observability.GetAdminDashboardAsync(cancellationToken);
        var usersTask = authService.GetAllUsersAsync(cancellationToken);
        var flagsTask = featureFlagService.GetAdminGroupsAsync(cancellationToken);
        await Task.WhenAll(dashTask, usersTask, flagsTask);

        var dashRes = await dashTask;
        if (dashRes.TryGetError(out var dashErr))
            return Result.Failure<AdminDashboardPageVm>(dashErr);

        var dashboard = dashRes.TryGetValue(out var d) ? d : null;
        var users = (await usersTask).TryGetValue(out var u) ? u : [];
        var groups = (await flagsTask).TryGetValue(out var g) ? g : [];

        return Result.Success(new AdminDashboardPageVm(dashboard, users, groups));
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

public sealed class SyncPredictionSnapshotsCommandHandler(TeamDnaService teamDnaService)
    : ICommandHandler<SyncPredictionSnapshotsCommand, Result<int>>
{
    public async ValueTask<Result<int>> Handle(
        SyncPredictionSnapshotsCommand command,
        CancellationToken cancellationToken)
    {
        var synced = await teamDnaService.SyncDailyPredictionSnapshotsAsync(command.Sport, cancellationToken);
        return Result.Success(synced);
    }
}

public sealed record GetAdminLaunchReadinessQuery : IQuery<Result<LaunchReadinessDto>>;

public sealed class GetAdminLaunchReadinessQueryHandler(UsageAnalyticsService usageAnalytics)
    : IQueryHandler<GetAdminLaunchReadinessQuery, Result<LaunchReadinessDto>>
{
    public async ValueTask<Result<LaunchReadinessDto>> Handle(
        GetAdminLaunchReadinessQuery query,
        CancellationToken cancellationToken) =>
        await usageAnalytics.GetLaunchReadinessAsync(cancellationToken);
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
