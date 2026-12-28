using System.Globalization;
using Chalkboard.Application.Features.Exports;
using Chalkboard.Core.Admin;
using Chalkboard.Core.Auth;
using Chalkboard.Core.Common;
using Chalkboard.Core.Features;
using Chalkboard.Core.Nba;
using Chalkboard.Data.Admin;
using Chalkboard.Data.Features;
using Mediator;

namespace Chalkboard.Web.Http;

public static class StatsExportEndpoints
{
    public static IEndpointRouteBuilder MapStatsExportEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/stats/export.csv", ExportPlayerStatsCsvAsync);
        endpoints.MapGet("/api/fun-stats/digest.md", ExportFunStatsDigestAsync);
        return endpoints;
    }

    private static async Task<IResult> ExportPlayerStatsCsvAsync(
        HttpContext httpContext,
        FeatureFlagCache featureFlags,
        UsageEventQueue usageQueue,
        IMediator mediator,
        string? sport,
        string? role,
        string? team,
        string? search,
        int? minGp,
        double? minMpg,
        string? sortBy,
        bool? desc,
        CancellationToken ct)
    {
        if (!httpContext.User.IsInRole(UserRoles.Admin) && !featureFlags.IsFeatureEnabled(FeatureKeys.AnalyticsPlayers))
        {
            return Results.NotFound();
        }

        var isNhl = string.Equals(sport, "nhl", StringComparison.OrdinalIgnoreCase);
        if (isNhl && !httpContext.User.IsInRole(UserRoles.Admin) && !featureFlags.IsFeatureEnabled(FeatureKeys.SportNhl))
        {
            return Results.NotFound();
        }

        TrackExport(httpContext, usageQueue, UsageEventTypes.CsvExport, isNhl ? "NHL" : "NBA", "/api/stats/export.csv");

        var rules = ParseRules(httpContext.Request.Query["rule"]);
        return await mediator.Send(new ExportPlayerStatsCsvQuery(
                isNhl ? SportKind.Nhl : SportKind.Nba,
                role, team, search, minGp, minMpg, sortBy, desc, rules), ct)
            .ToHttpResultAsync(file => Results.File(file.Content, file.ContentType, file.FileName));
    }

    private static async Task<IResult> ExportFunStatsDigestAsync(
        HttpContext httpContext,
        FeatureFlagCache featureFlags,
        UsageEventQueue usageQueue,
        IMediator mediator,
        string? sport,
        bool? focusOnly,
        CancellationToken ct)
    {
        if (!httpContext.User.IsInRole(UserRoles.Admin) && !featureFlags.IsFeatureEnabled(FeatureKeys.AnalyticsFunStats))
        {
            return Results.NotFound();
        }

        var isNhl = string.Equals(sport, "nhl", StringComparison.OrdinalIgnoreCase);
        if (isNhl && !httpContext.User.IsInRole(UserRoles.Admin) && !featureFlags.IsFeatureEnabled(FeatureKeys.SportNhl))
        {
            return Results.NotFound();
        }

        TrackExport(httpContext, usageQueue, UsageEventTypes.DigestExport, isNhl ? "NHL" : "NBA", "/api/fun-stats/digest.md");

        int? userId = AuthEndpoints.TryGetUserId(httpContext.User, out var id) ? id : null;
        return await mediator.Send(new ExportFunStatsDigestQuery(
                isNhl ? SportKind.Nhl : SportKind.Nba,
                userId,
                focusOnly ?? false), ct)
            .ToHttpResultAsync(file => Results.File(file.Content, file.ContentType, file.FileName));
    }

    private static void TrackExport(
        HttpContext httpContext,
        UsageEventQueue usageQueue,
        string eventType,
        string sport,
        string routeTemplate)
    {
        if (httpContext.User.IsInRole(UserRoles.Admin))
            return;

        var visitorHash = httpContext.Items.TryGetValue(UsageTrackingMiddleware.ItemVisitorHash, out var vh) && vh is string v
            ? v
            : usageQueue.ComputeVisitorHash(httpContext.Connection.RemoteIpAddress?.ToString(), httpContext.Request.Headers.UserAgent.FirstOrDefault());
        var refHost = httpContext.Items.TryGetValue(UsageTrackingMiddleware.ItemReferrerHost, out var rh) && rh is string r
            ? r
            : "direct";
        var isReturning = httpContext.Items.TryGetValue(UsageTrackingMiddleware.ItemIsReturning, out var ir) && ir is bool b && b;
        var uaFamily = httpContext.Items.TryGetValue(UsageTrackingMiddleware.ItemUaFamily, out var uf) && uf is string f ? f : null;

        usageQueue.Enqueue(new UsageEventInput(
            OccurredUtc: DateTime.UtcNow,
            EventType: eventType,
            TrafficClass: UsageTrafficClass.Human,
            Sport: sport,
            RouteTemplate: routeTemplate,
            TargetKey: null,
            TargetLabel: null,
            ReferrerHost: refHost,
            VisitorHash: visitorHash,
            IsReturning: isReturning,
            UserAgentFamily: uaFamily));
    }

    private static List<NumericStatRule> ParseRules(Microsoft.Extensions.Primitives.StringValues rawRules)
    {
        var parsed = new List<NumericStatRule>();
        foreach (var raw in rawRules)
        {
            if (string.IsNullOrWhiteSpace(raw)) continue;
            var parts = raw.Split(':');
            if (parts.Length != 3) continue;
            if (!double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var val)) continue;

            var op = parts[1].ToLowerInvariant() switch
            {
                "gte" => StatComparisonOperator.GreaterThanOrEqual,
                "lte" => StatComparisonOperator.LessThanOrEqual,
                "eq" => StatComparisonOperator.Equal,
                _ => StatComparisonOperator.GreaterThanOrEqual
            };

            parsed.Add(new NumericStatRule(parts[0], op, val));
        }

        return parsed;
    }
}
