using Chalkboard.Data;
using Chalkboard.Data.Ingestion;
using Chalkboard.Web.Components;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddChalkboardData(builder.Configuration);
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

app.MapPost("/api/ingest", async (NbaDataIngestionService ingestion, CancellationToken ct) =>
{
    var result = await ingestion.IngestAsync(cancellationToken: ct);
    return result.Match(
        onSuccess: summary => Results.Ok(summary),
        onFailure: error => error.Code.EndsWith("NotFound", StringComparison.Ordinal)
            ? Results.NotFound(error)
            : Results.BadRequest(error));
});

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
