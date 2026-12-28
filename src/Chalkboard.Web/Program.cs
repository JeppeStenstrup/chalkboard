using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Chalkboard.Application;
using Chalkboard.Components;
using Chalkboard.Core.Auth;
using Chalkboard.Data;
using Chalkboard.Data.Admin;
using Chalkboard.Data.Auth;
using Chalkboard.Data.Ingestion;
using Chalkboard.Web.Components;
using Chalkboard.Web.Http;
using Chalkboard.Web.State;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

// Add services to the container.
builder.Services.AddChalkboardData(builder.Configuration);
builder.Services.AddChalkboardApplication();

var dpDir = builder.Configuration[$"{AuthOptions.SectionName}:DataProtectionKeysDir"]
    ?? Environment.GetEnvironmentVariable("CHALKBOARD_DPKEYS_DIR");
if (!string.IsNullOrWhiteSpace(dpDir))
{
    Directory.CreateDirectory(dpDir);
    builder.Services.AddDataProtection()
        .SetApplicationName("Chalkboard")
        .PersistKeysToFileSystem(new DirectoryInfo(dpDir));
}

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "Chalkboard.Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        options.LoginPath = "/login";
        options.AccessDeniedPath = "/login?denied=1";
        options.ExpireTimeSpan = TimeSpan.FromDays(30);
        options.SlidingExpiration = true;
        options.Events = new CookieAuthenticationEvents
        {
            OnValidatePrincipal = async context =>
            {
                if (!AuthEndpoints.TryGetUserId(context.Principal, out var userId))
                {
                    context.RejectPrincipal();
                    return;
                }

                var authService = context.HttpContext.RequestServices.GetRequiredService<AuthService>();
                var user = await authService.GetUserByIdAsync(userId, context.HttpContext.RequestAborted);
                if (user is null)
                {
                    context.RejectPrincipal();
                    await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                    return;
                }

                var currentRole = context.Principal?.FindFirstValue(ClaimTypes.Role);
                if (!string.Equals(currentRole, user.Role, StringComparison.Ordinal))
                {
                    context.ReplacePrincipal(AuthEndpoints.CreatePrincipal(user));
                    context.ShouldRenew = true;
                }
            }
        };
    });
builder.Services.AddAuthorization();
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddHttpContextAccessor();
builder.Services.AddHttpClient(LogoEndpoints.HttpClientName, client =>
{
    client.Timeout = TimeSpan.FromSeconds(15);
    client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (X11; Linux x86_64) Chalkboard/1.0");
});

builder.Services.AddScoped<CbToastService>();
builder.Services.AddScoped<SportState>();
builder.Services.AddScoped<ThemeState>();
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

var app = builder.Build();

await app.Services.InitializeChalkboardDatabaseAsync();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();

app.MapDefaultEndpoints();

static bool IsAuthorizedApiRequest(HttpContext ctx, IngestionOptions opts)
{
    if (ctx.User.IsInRole(UserRoles.Admin))
        return true;

    if (string.IsNullOrWhiteSpace(opts.IngestApiKey))
        return false;

    string? provided = ctx.Request.Headers["X-Api-Key"].FirstOrDefault();
    if (string.IsNullOrWhiteSpace(provided))
    {
        var auth = ctx.Request.Headers.Authorization.FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(auth) && auth.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            provided = auth["Bearer ".Length..].Trim();
    }

    if (string.IsNullOrWhiteSpace(provided))
        return false;

    return CryptographicOperations.FixedTimeEquals(
        Encoding.UTF8.GetBytes(provided),
        Encoding.UTF8.GetBytes(opts.IngestApiKey));
}

app.MapPost("/api/ingest", async (HttpContext ctx, IngestionOptions opts, NbaDataIngestionService ingestion, CancellationToken ct) =>
{
    if (!IsAuthorizedApiRequest(ctx, opts)) return Results.Unauthorized();
    return await ingestion.IngestAsync(cancellationToken: ct).ToHttpResultAsync();
});
app.MapPost("/api/ingest/nhl", async (HttpContext ctx, NhlDataIngestionService ingestion, CancellationToken ct) =>
{
    if (!IsAuthorizedApiRequest(ctx, ctx.RequestServices.GetRequiredService<IngestionOptions>())) return Results.Unauthorized();
    return await ingestion.IngestAsync(cancellationToken: ct).ToHttpResultAsync();
});
app.MapGet("/api/admin/status", async (HttpContext ctx, IngestionOptions opts, ScraperObservabilityService obs, CancellationToken ct) =>
{
    if (!IsAuthorizedApiRequest(ctx, opts)) return Results.Unauthorized();
    return await obs.GetAdminDashboardAsync(ct).ToHttpResultAsync();
});
app.MapAuthEndpoints();
app.MapStatsExportEndpoints();
app.MapLogoEndpoints();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
