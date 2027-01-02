using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Chalkboard.Application;
using Chalkboard.Application.Features.Admin;
using Chalkboard.Application.Features.Auth;
using Chalkboard.Application.Features.Ingestion;
using Chalkboard.Components;
using Chalkboard.Core.Auth;
using Chalkboard.Core.Common;
using Chalkboard.Data;
using Chalkboard.Data.Auth;
using Chalkboard.Data.Ingestion;
using Chalkboard.Web.Components;
using Chalkboard.Web.Http;
using Chalkboard.Web.State;
using Mediator;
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

                var mediator = context.HttpContext.RequestServices.GetRequiredService<IMediator>();
                var userRes = await mediator.Send(new GetUserByIdQuery(userId), context.HttpContext.RequestAborted);
                var user = userRes.TryGetValue(out var foundUser) ? foundUser : null;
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

builder.Services.AddMemoryCache();
builder.Services.AddSingleton<ShareCardPngRasterizer>();
builder.Services.AddSingleton<LiveScoreboardState>();
builder.Services.AddScoped<CbToastService>();
builder.Services.AddScoped<SportState>();
builder.Services.AddScoped<ThemeState>();
builder.Services.AddScoped<AdminAlertState>();
builder.Services.AddScoped<CircuitUsageContext>();
builder.Services.AddHostedService<UsageEventWriterService>();
builder.Services.AddHostedService<LiveScoreboardListenerService>();
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

var app = builder.Build();

await app.Services.InitializeChalkboardDatabaseAsync(isWorker: false);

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
app.UseMiddleware<UsageTrackingMiddleware>();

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

app.MapPost("/api/ingest", async (HttpContext ctx, IngestionOptions opts, IMediator mediator, CancellationToken ct) =>
{
    if (!IsAuthorizedApiRequest(ctx, opts)) return Results.Unauthorized();
    var force = string.Equals(ctx.Request.Query["force"].FirstOrDefault(), "true", StringComparison.OrdinalIgnoreCase);
    var res = await mediator.Send(new EnqueueIngestJobCommand(SportKind.Nba, Force: force, RequestedBy: "Api"), ct);
    return res.TryGetValue(out var job)
        ? Results.Accepted($"/api/admin/jobs?id={job.Id}", job)
        : res.ToHttpResult();
});
app.MapPost("/api/ingest/nhl", async (HttpContext ctx, IngestionOptions opts, IMediator mediator, CancellationToken ct) =>
{
    if (!IsAuthorizedApiRequest(ctx, opts)) return Results.Unauthorized();
    var force = string.Equals(ctx.Request.Query["force"].FirstOrDefault(), "true", StringComparison.OrdinalIgnoreCase);
    var res = await mediator.Send(new EnqueueIngestJobCommand(SportKind.Nhl, Force: force, RequestedBy: "Api"), ct);
    return res.TryGetValue(out var job)
        ? Results.Accepted($"/api/admin/jobs?id={job.Id}", job)
        : res.ToHttpResult();
});
app.MapGet("/api/admin/jobs", async (HttpContext ctx, IngestionOptions opts, IMediator mediator, CancellationToken ct) =>
{
    if (!IsAuthorizedApiRequest(ctx, opts)) return Results.Unauthorized();
    return await mediator.Send(new GetAdminOperationsSnapshotQuery(), ct).ToHttpResultAsync();
});
app.MapPost("/api/admin/jobs/run/{key}", async (string key, HttpContext ctx, IngestionOptions opts, IMediator mediator, CancellationToken ct) =>
{
    if (!IsAuthorizedApiRequest(ctx, opts)) return Results.Unauthorized();
    var res = await mediator.Send(new RunScheduledJobNowCommand(key, RequestedBy: "Api"), ct);
    return res.TryGetValue(out var job)
        ? Results.Accepted($"/api/admin/jobs?id={job.Id}", job)
        : res.ToHttpResult();
});
app.MapGet("/api/admin/status", async (HttpContext ctx, IngestionOptions opts, IMediator mediator, CancellationToken ct) =>
{
    if (!IsAuthorizedApiRequest(ctx, opts)) return Results.Unauthorized();
    return await mediator.Send(new GetAdminObservabilityStatusQuery(), ct).ToHttpResultAsync();
});
app.MapAuthEndpoints();
app.MapChangelogEndpoints();
app.MapGuestPreferencesEndpoints();
app.MapStatsExportEndpoints();
app.MapShareCardEndpoints();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
