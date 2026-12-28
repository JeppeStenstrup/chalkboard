using Chalkboard.Core.Common;

namespace Chalkboard.Web.Http;

public static class ChangelogEndpoints
{
    public const string SeenReleaseCookieName = "Weakside.SeenRelease";

    public static IEndpointRouteBuilder MapChangelogEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/changelog/ack", async (HttpContext ctx) =>
        {
            var form = await ctx.Request.ReadFormAsync(ctx.RequestAborted);
            var version = form["version"].ToString().Trim();
            if (string.IsNullOrWhiteSpace(version))
            {
                version = ReleaseCatalog.LatestMonthlyRelease?.Version
                    ?? AppIdentity.GetBuildInfo().Version;
            }

            var safeReturnUrl = AuthEndpoints.GetSafeReturnUrl(form["returnUrl"].ToString());

            ctx.Response.Cookies.Append(
                SeenReleaseCookieName,
                version,
                new CookieOptions
                {
                    HttpOnly = true,
                    SameSite = SameSiteMode.Lax,
                    Secure = ctx.Request.IsHttps,
                    Expires = DateTimeOffset.UtcNow.AddDays(365),
                    IsEssential = true,
                    Path = "/"
                });

            return Results.LocalRedirect(safeReturnUrl);
        }).DisableAntiforgery();

        return endpoints;
    }
}
