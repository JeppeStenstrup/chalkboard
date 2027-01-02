namespace Chalkboard.Core.Admin;

public static class BackgroundJobTypes
{
    public const string ScrapeAndIngest = "ScrapeAndIngest";
    public const string IngestFromDisk = "IngestFromDisk";
    public const string SyncSnapshots = "SyncSnapshots";
    public const string UsageRollup = "UsageRollup";
    public const string RefreshDiagnostics = "RefreshDiagnostics";
    public const string SelfHealIntegrity = "SelfHealIntegrity";
    public const string DbHousekeeping = "DbHousekeeping";
    public const string AnalyticsPrecompute = "AnalyticsPrecompute";
    public const string ShareCardPrewarm = "ShareCardPrewarm";
    public const string DetectNotableMoments = "DetectNotableMoments";
    public const string ModelCalibration = "ModelCalibration";
    public const string LiveGamePulse = "LiveGamePulse";
}

public static class BackgroundJobLanes
{
    public const string Fast = "Fast";
    public const string Heavy = "Heavy";
}

public static class BackgroundJobScopes
{
    public const string Nba = "NBA";
    public const string Nhl = "NHL";
    public const string System = "System";
}

public static class BackgroundJobStatuses
{
    public const string Queued = "Queued";
    public const string Running = "Running";
    public const string Succeeded = "Succeeded";
    public const string Failed = "Failed";
    public const string Cancelled = "Cancelled";

    public static bool IsActive(string status) =>
        string.Equals(status, Queued, StringComparison.OrdinalIgnoreCase)
        || string.Equals(status, Running, StringComparison.OrdinalIgnoreCase);
}

public sealed record BackgroundJobDto(
    long Id,
    string JobType,
    string Lane,
    string Scope,
    string Label,
    string Status,
    string? Phase,
    int? ProgressCurrent,
    int? ProgressTotal,
    string? ProgressDetail,
    IReadOnlyList<string> LogTail,
    string RequestedBy,
    DateTime RequestedUtc,
    DateTime? StartedUtc,
    DateTime? FinishedUtc,
    DateTime? HeartbeatUtc,
    string? WorkerInstance,
    bool CancelRequested,
    string? ErrorMessage,
    string? ResultSummary,
    long? ScraperRunId,
    int QueuePosition = 0)
{
    public int? ProgressPercent =>
        ProgressCurrent.HasValue && ProgressTotal is > 0
            ? Math.Clamp((int)Math.Round(ProgressCurrent.Value * 100.0 / ProgressTotal.Value), 0, 100)
            : null;

    public TimeSpan? Duration =>
        StartedUtc.HasValue && FinishedUtc.HasValue
            ? FinishedUtc.Value - StartedUtc.Value
            : null;
}

/// <summary>
/// Closed discriminated state union representing the live state of a background job scope (NBA, NHL, System).
/// </summary>
public abstract record AdminJobState(string Scope)
{
    public sealed record Idle(string Scope) : AdminJobState(Scope);

    public sealed record Queued(
        long JobId,
        string Scope,
        string JobType,
        string Label,
        DateTime RequestedUtc,
        int QueuePosition,
        bool CancelRequested) : AdminJobState(Scope);

    public sealed record Running(
        long JobId,
        string Scope,
        string JobType,
        string Label,
        string Phase,
        int? ProgressCurrent,
        int? ProgressTotal,
        string? ProgressDetail,
        DateTime StartedUtc,
        IReadOnlyList<string> LogTail,
        bool CancelRequested) : AdminJobState(Scope)
    {
        public int? ProgressPercent =>
            ProgressCurrent.HasValue && ProgressTotal is > 0
                ? Math.Clamp((int)Math.Round(ProgressCurrent.Value * 100.0 / ProgressTotal.Value), 0, 100)
                : null;
    }

    public sealed record Completed(
        long JobId,
        string Scope,
        string JobType,
        string Label,
        string Summary,
        TimeSpan Duration,
        DateTime FinishedUtc) : AdminJobState(Scope);

    public sealed record Failed(
        long JobId,
        string Scope,
        string JobType,
        string Label,
        string Error,
        DateTime FinishedUtc) : AdminJobState(Scope);
}

public sealed record AdminOperationsSnapshotDto(
    IReadOnlyList<BackgroundJobDto> ActiveJobs,
    IReadOnlyList<BackgroundJobDto> RecentFinishedJobs,
    IReadOnlyDictionary<string, AdminJobState> ScopeStates,
    DateTime GeneratedUtc)
{
    public static readonly AdminOperationsSnapshotDto Empty = new(
        ActiveJobs: [],
        RecentFinishedJobs: [],
        ScopeStates: new Dictionary<string, AdminJobState>(StringComparer.OrdinalIgnoreCase)
        {
            [BackgroundJobScopes.Nba] = new AdminJobState.Idle(BackgroundJobScopes.Nba),
            [BackgroundJobScopes.Nhl] = new AdminJobState.Idle(BackgroundJobScopes.Nhl),
            [BackgroundJobScopes.System] = new AdminJobState.Idle(BackgroundJobScopes.System)
        },
        GeneratedUtc: DateTime.UtcNow);

    public bool HasActiveWork => ActiveJobs.Count > 0;

    public int RunningCount => ActiveJobs.Count(j =>
        string.Equals(j.Status, BackgroundJobStatuses.Running, StringComparison.OrdinalIgnoreCase));

    public int QueuedCount => ActiveJobs.Count(j =>
        string.Equals(j.Status, BackgroundJobStatuses.Queued, StringComparison.OrdinalIgnoreCase));

    public AdminJobState ForScope(string scope) =>
        ScopeStates.TryGetValue(scope, out var state)
            ? state
            : new AdminJobState.Idle(scope);

    public bool IsScopeActive(string scope) =>
        ForScope(scope) is AdminJobState.Running or AdminJobState.Queued;
}
