using System.Globalization;
using Chalkboard.Core.Admin;
using Chalkboard.Core.Auth;
using Chalkboard.Data.Admin;

namespace Chalkboard.Web.Http;

/// <summary>
/// First-party, privacy-respecting server-side HTTP telemetry middleware.
/// Captures initial page loads, social unfurl bots (Discord/X/Reddit/Bluesky),
/// and sets an anonymous date-only returning-visitor cookie (never stores raw IPs).
/// </summary>
public sealed class UsageTrackingMiddleware(RequestDelegate next)
{
    public const string VisitCookieName = "Weakside.Visit";
    public const string ItemVisitorHash = "Weakside.Usage.VisitorHash";
    public const string ItemReferrerHost = "Weakside.Usage.ReferrerHost";
    public const string ItemIsReturning = "Weakside.Usage.IsReturning";
    public const string ItemUaFamily = "Weakside.Usage.UaFamily";

    public async Task InvokeAsync(HttpContext ctx, UsageEventQueue queue)
    {
        if (!HttpMethods.IsGet(ctx.Request.Method) && !HttpMethods.IsHead(ctx.Request.Method))
        {
            await next(ctx);
            return;
        }

        var path = ctx.Request.Path.Value ?? "/";
        if (UsageClassifier.ShouldIgnorePath(path))
        {
            await next(ctx);
            return;
        }

        var isAdmin = ctx.User.IsInRole(UserRoles.Admin);
        var userAgent = ctx.Request.Headers.UserAgent.FirstOrDefault();
        var (trafficClass, uaFamily) = UsageClassifier.ClassifyUserAgent(userAgent);
        var clientIp = ResolveClientIp(ctx);
        var visitorHash = queue.ComputeVisitorHash(clientIp, userAgent);
        var referrerHost = UsageClassifier.NormalizeReferrerHost(
            ctx.Request.Headers.Referer.FirstOrDefault(),
            ctx.Request.Host.Host);

        var todayUtc = DateTime.UtcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var isReturning = false;

        if (!isAdmin && trafficClass == UsageTrafficClass.Human && !path.StartsWith("/api/", StringComparison.OrdinalIgnoreCase))
        {
            isReturning = ProcessVisitCookie(ctx, todayUtc);
        }

        ctx.Items[ItemVisitorHash] = visitorHash;
        ctx.Items[ItemReferrerHost] = referrerHost;
        ctx.Items[ItemIsReturning] = isReturning;
        ctx.Items[ItemUaFamily] = uaFamily;

        if (!isAdmin && trafficClass != UsageTrafficClass.Crawler)
        {
            var routeTemplate = UsageClassifier.NormalizeRouteTemplate(path);
            var sport = ResolveSportHint(ctx);

            if (trafficClass == UsageTrafficClass.SocialUnfurl)
            {
                queue.Enqueue(new UsageEventInput(
                    OccurredUtc: DateTime.UtcNow,
                    EventType: UsageEventTypes.SocialUnfurl,
                    TrafficClass: UsageTrafficClass.SocialUnfurl,
                    Sport: sport,
                    RouteTemplate: routeTemplate,
                    TargetKey: path.Length > 128 ? path[..128] : path,
                    TargetLabel: uaFamily,
                    ReferrerHost: referrerHost,
                    VisitorHash: visitorHash,
                    IsReturning: false,
                    UserAgentFamily: uaFamily));
            }
            else if (!path.StartsWith("/api/", StringComparison.OrdinalIgnoreCase))
            {
                queue.Enqueue(new UsageEventInput(
                    OccurredUtc: DateTime.UtcNow,
                    EventType: UsageEventTypes.PageView,
                    TrafficClass: UsageTrafficClass.Human,
                    Sport: sport,
                    RouteTemplate: routeTemplate,
                    TargetKey: null,
                    TargetLabel: null,
                    ReferrerHost: referrerHost,
                    VisitorHash: visitorHash,
                    IsReturning: isReturning,
                    UserAgentFamily: uaFamily));
            }
        }

        await next(ctx);
    }

    private static bool ProcessVisitCookie(HttpContext ctx, string todayUtc)
    {
        var raw = ctx.Request.Cookies[VisitCookieName];
        string firstDay = todayUtc;
        string lastDay = string.Empty;
        int daysCount = 1;
        bool isReturning = false;

        if (!string.IsNullOrWhiteSpace(raw))
        {
            var parts = raw.Split('|', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 2 && parts[0].Length == 10 && parts[1].Length == 10)
            {
                firstDay = parts[0];
                lastDay = parts[1];
                if (parts.Length >= 3 && int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedDays) && parsedDays > 0)
                {
                    daysCount = parsedDays;
                }

                isReturning = string.Compare(firstDay, todayUtc, StringComparison.Ordinal) < 0;
            }
        }

        if (!string.Equals(lastDay, todayUtc, StringComparison.Ordinal))
        {
            var nextDays = string.IsNullOrEmpty(lastDay) ? 1 : daysCount + 1;
            ctx.Response.Cookies.Append(
                VisitCookieName,
                $"{firstDay}|{todayUtc}|{nextDays}",
                new CookieOptions
                {
                    HttpOnly = true,
                    SameSite = SameSiteMode.Lax,
                    Secure = ctx.Request.IsHttps,
                    Expires = DateTimeOffset.UtcNow.AddDays(365),
                    IsEssential = true,
                    Path = "/"
                });
        }

        return isReturning;
    }

    private static string ResolveSportHint(HttpContext ctx)
    {
        var querySport = ctx.Request.Query["sport"].FirstOrDefault();
        if (string.Equals(querySport, "nhl", StringComparison.OrdinalIgnoreCase))
            return "NHL";

        var path = ctx.Request.Path.Value ?? string.Empty;
        if (path.Contains("/nhl/", StringComparison.OrdinalIgnoreCase))
            return "NHL";

        return "NBA";
    }

    private static string? ResolveClientIp(HttpContext ctx)
    {
        var forwarded = ctx.Request.Headers["X-Forwarded-For"].FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(forwarded))
        {
            var first = forwarded.Split(',')[0].Trim();
            if (!string.IsNullOrWhiteSpace(first))
                return first;
        }

        return ctx.Connection.RemoteIpAddress?.ToString();
    }
}
