using System.Security.Cryptography;
using System.Text;
using Chalkboard.Components;
using Chalkboard.Data;
using Chalkboard.Data.Admin;
using Chalkboard.Data.Ingestion;
using Chalkboard.Web.Components;
using Chalkboard.Web.Http;
using Chalkboard.Web.State;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

// Add services to the container.
builder.Services.AddChalkboardData(builder.Configuration);
builder.Services.AddScoped<CbToastService>();
builder.Services.AddScoped<SportState>();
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

app.MapDefaultEndpoints();

static bool IsAuthorizedApiRequest(HttpContext ctx, IngestionOptions opts)
{
    if (string.IsNullOrWhiteSpace(opts.IngestApiKey))
        return true;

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
app.MapPost("/api/ingest/nhl", async (HttpContext ctx, IngestionOptions opts, NhlDataIngestionService ingestion, CancellationToken ct) =>
{
    if (!opts.EnableNhl) return Results.NotFound();
    if (!IsAuthorizedApiRequest(ctx, opts)) return Results.Unauthorized();
    return await ingestion.IngestAsync(cancellationToken: ct).ToHttpResultAsync();
});
app.MapGet("/api/admin/status", async (HttpContext ctx, IngestionOptions opts, ScraperObservabilityService obs, CancellationToken ct) =>
{
    if (!IsAuthorizedApiRequest(ctx, opts)) return Results.Unauthorized();
    return await obs.GetAdminDashboardAsync(ct).ToHttpResultAsync();
});
app.MapStatsExportEndpoints();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
