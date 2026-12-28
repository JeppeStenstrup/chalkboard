using System.Globalization;
using Chalkboard.Application.Features.Exports;
using Chalkboard.Core.Auth;
using Chalkboard.Core.Common;
using Chalkboard.Core.Features;
using Chalkboard.Core.Nba;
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

        var rules = ParseRules(httpContext.Request.Query["rule"]);
        return await mediator.Send(new ExportPlayerStatsCsvQuery(
                isNhl ? SportKind.Nhl : SportKind.Nba,
                role, team, search, minGp, minMpg, sortBy, desc, rules), ct)
            .ToHttpResultAsync(file => Results.File(file.Content, file.ContentType, file.FileName));
    }

    private static async Task<IResult> ExportFunStatsDigestAsync(
        HttpContext httpContext,
        FeatureFlagCache featureFlags,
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

        int? userId = AuthEndpoints.TryGetUserId(httpContext.User, out var id) ? id : null;
        return await mediator.Send(new ExportFunStatsDigestQuery(
                isNhl ? SportKind.Nhl : SportKind.Nba,
                userId,
                focusOnly ?? false), ct)
            .ToHttpResultAsync(file => Results.File(file.Content, file.ContentType, file.FileName));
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
