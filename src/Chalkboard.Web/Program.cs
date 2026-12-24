using Chalkboard.Components;
using Chalkboard.Data;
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

app.MapPost("/api/ingest", (NbaDataIngestionService ingestion, CancellationToken ct) =>
    ingestion.IngestAsync(cancellationToken: ct).ToHttpResultAsync());
app.MapPost("/api/ingest/nhl", (NhlDataIngestionService ingestion, CancellationToken ct) =>
    ingestion.IngestAsync(cancellationToken: ct).ToHttpResultAsync());
app.MapStatsExportEndpoints();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
