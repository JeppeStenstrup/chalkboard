using System.Security.Claims;
using Chalkboard.Application.Features.Auth;
using Chalkboard.Core.Auth;
using Mediator;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace Chalkboard.Web.Http;

public static class AuthEndpoints
{
    public static ClaimsPrincipal CreatePrincipal(UserAccountDto user)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.Username),
            new(ClaimTypes.Role, user.Role)
        };

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        return new ClaimsPrincipal(identity);
    }

    public static bool TryGetUserId(ClaimsPrincipal? principal, out int userId)
    {
        userId = 0;
        var raw = principal?.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(raw, out userId) && userId > 0;
    }

    public static string GetSafeReturnUrl(string? returnUrl)
    {
        if (string.IsNullOrWhiteSpace(returnUrl))
            return "/";

        var trimmed = returnUrl.Trim();
        if (!trimmed.StartsWith('/') || trimmed.StartsWith("//", StringComparison.Ordinal) || trimmed.StartsWith("/\\", StringComparison.Ordinal))
            return "/";

        return trimmed;
    }

    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/auth/login", async (HttpContext ctx, IMediator mediator, CancellationToken ct) =>
        {
            var form = await ctx.Request.ReadFormAsync(ct);
            var username = form["username"].ToString();
            var password = form["password"].ToString();
            var safeReturnUrl = GetSafeReturnUrl(form["returnUrl"].ToString());

            var res = await mediator.Send(new ValidateCredentialsQuery(username, password), ct);
            if (!res.TryGetValue(out var user))
            {
                var message = res.TryGetError(out var err) ? err.Description : "Invalid username or password.";
                return Results.Redirect($"/login?error={Uri.EscapeDataString(message)}&returnUrl={Uri.EscapeDataString(safeReturnUrl)}");
            }

            await ctx.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                CreatePrincipal(user),
                new AuthenticationProperties { IsPersistent = true });

            return Results.LocalRedirect(safeReturnUrl);
        }).DisableAntiforgery();

        endpoints.MapPost("/auth/register", async (HttpContext ctx, IMediator mediator, CancellationToken ct) =>
        {
            var form = await ctx.Request.ReadFormAsync(ct);
            var username = form["username"].ToString();
            var password = form["password"].ToString();
            var confirmPassword = form["confirmPassword"].ToString();
            var safeReturnUrl = GetSafeReturnUrl(form["returnUrl"].ToString());

            if (!string.Equals(password, confirmPassword, StringComparison.Ordinal))
            {
                return Results.Redirect($"/register?error={Uri.EscapeDataString("Passwords do not match.")}&returnUrl={Uri.EscapeDataString(safeReturnUrl)}");
            }

            var res = await mediator.Send(new RegisterUserCommand(username, password), ct);
            if (!res.TryGetValue(out var user))
            {
                var message = res.TryGetError(out var err) ? err.Description : "Registration failed.";
                return Results.Redirect($"/register?error={Uri.EscapeDataString(message)}&returnUrl={Uri.EscapeDataString(safeReturnUrl)}");
            }

            await ctx.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                CreatePrincipal(user),
                new AuthenticationProperties { IsPersistent = true });

            return Results.LocalRedirect(safeReturnUrl);
        }).DisableAntiforgery();

        endpoints.MapPost("/auth/logout", async (HttpContext ctx) =>
        {
            await ctx.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return Results.LocalRedirect("/");
        }).DisableAntiforgery();

        return endpoints;
    }
}
