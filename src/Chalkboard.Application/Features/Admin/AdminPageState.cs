using Chalkboard.Core.Admin;

namespace Chalkboard.Application.Features.Admin;

/// <summary>
/// Closed discriminated state union for the Admin Control Center shell.
/// Eliminates loose boolean/string combinations and keeps live background job state
/// cleanly separated from initial page load and error states.
/// </summary>
public abstract record AdminPageState
{
    public sealed record Loading : AdminPageState;

    public sealed record LoadFailed(string Error) : AdminPageState;

    public sealed record Ready(
        AdminDashboardPageVm Data,
        AdminOperationsSnapshotDto Operations,
        bool IsRefreshing,
        long? InspectedJobId) : AdminPageState;
}
