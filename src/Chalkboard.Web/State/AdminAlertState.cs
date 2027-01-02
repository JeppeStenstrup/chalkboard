using Chalkboard.Core.Admin;

namespace Chalkboard.Web.State;

/// <summary>
/// Circuit-scoped holder for the current admin notification summary so the sidebar
/// <c>Admin &amp; Sync</c> badge stays live as issues are resolved inside <c>/admin</c>.
/// </summary>
public sealed class AdminAlertState
{
    public AdminAlertSummaryDto? Current { get; private set; }

    public event Action? OnChanged;

    public void Update(AdminAlertSummaryDto? summary)
    {
        Current = summary;
        OnChanged?.Invoke();
    }
}
