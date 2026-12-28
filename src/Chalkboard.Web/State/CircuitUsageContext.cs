using Chalkboard.Core.Admin;
using Chalkboard.Core.Common;
using Chalkboard.Data.Admin;

namespace Chalkboard.Web.State;

/// <summary>
/// Per-circuit usage context initialized from SSR HTTP metadata so SignalR SPA
/// navigations and product actions record cleanly without client-side JavaScript.
/// </summary>
public sealed class CircuitUsageContext(UsageEventQueue queue)
{
    public string VisitorHash { get; private set; } = "anon";
    public string ReferrerHost { get; private set; } = "direct";
    public bool IsReturning { get; private set; }
    public string? UserAgentFamily { get; private set; }
    public bool IsAdmin { get; private set; }

    private string? _lastTrackedPath;
    private bool _initialized;

    public void Initialize(
        string? visitorHash,
        string? referrerHost,
        bool isReturning,
        string? uaFamily,
        bool isAdmin,
        string? initialRelativePath)
    {
        IsAdmin = isAdmin;
        if (!string.IsNullOrWhiteSpace(visitorHash))
            VisitorHash = visitorHash;
        if (!string.IsNullOrWhiteSpace(referrerHost))
            ReferrerHost = referrerHost;
        IsReturning = isReturning;
        UserAgentFamily = uaFamily;

        if (!_initialized)
        {
            _initialized = true;
            _lastTrackedPath = NormalizeRawPath(initialRelativePath);
        }
    }

    public void TrackPageView(string? relativePath, SportKind sport)
    {
        if (IsAdmin)
            return;

        var normalizedRaw = NormalizeRawPath(relativePath);
        if (string.Equals(normalizedRaw, _lastTrackedPath, StringComparison.OrdinalIgnoreCase))
            return;

        _lastTrackedPath = normalizedRaw;

        if (UsageClassifier.ShouldIgnorePath(normalizedRaw))
            return;

        var template = UsageClassifier.NormalizeRouteTemplate(normalizedRaw);
        queue.Enqueue(new UsageEventInput(
            OccurredUtc: DateTime.UtcNow,
            EventType: UsageEventTypes.PageView,
            TrafficClass: UsageTrafficClass.Human,
            Sport: sport.DisplayName(),
            RouteTemplate: template,
            TargetKey: null,
            TargetLabel: null,
            ReferrerHost: ReferrerHost,
            VisitorHash: VisitorHash,
            IsReturning: IsReturning,
            UserAgentFamily: UserAgentFamily));
    }

    public void TrackEvent(
        string eventType,
        SportKind sport,
        string? routeTemplate = null,
        string? targetKey = null,
        string? targetLabel = null)
    {
        if (IsAdmin || string.IsNullOrWhiteSpace(eventType))
            return;

        queue.Enqueue(new UsageEventInput(
            OccurredUtc: DateTime.UtcNow,
            EventType: eventType,
            TrafficClass: UsageTrafficClass.Human,
            Sport: sport.DisplayName(),
            RouteTemplate: string.IsNullOrWhiteSpace(routeTemplate) ? "/" : routeTemplate,
            TargetKey: targetKey,
            TargetLabel: targetLabel,
            ReferrerHost: ReferrerHost,
            VisitorHash: VisitorHash,
            IsReturning: IsReturning,
            UserAgentFamily: UserAgentFamily));
    }

    private static string NormalizeRawPath(string? relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath))
            return "/";

        var clean = relativePath.Trim();
        var qIdx = clean.IndexOfAny(['?', '#']);
        if (qIdx >= 0)
            clean = clean[..qIdx];

        if (!clean.StartsWith('/'))
            clean = "/" + clean;

        return clean.Length > 1 ? clean.TrimEnd('/') : clean;
    }
}
