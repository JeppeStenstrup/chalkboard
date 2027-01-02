using Chalkboard.Core.Infrastructure;

var builder = DistributedApplication.CreateBuilder(args);

var repoRoot = DatabasePathResolver.FindRepositoryRoot() ?? Directory.GetCurrentDirectory();
var webProjectPath = Path.Combine(repoRoot, "src", "Chalkboard.Web", "Chalkboard.Web.csproj");
var workerProjectPath = Path.Combine(repoRoot, "src", "Chalkboard.Worker", "Chalkboard.Worker.csproj");
var scraperDir = Path.Combine(repoRoot, "scraper");
var scraperDataDir = Path.Combine(repoRoot, "data", "nba");
var nhlScraperDataDir = Path.Combine(repoRoot, "data", "nhl");
var nbaProxy = Environment.GetEnvironmentVariable("CHALKBOARD_NBA_PROXY") ?? "";

var postgres = builder.AddPostgres("postgres")
    .WithDataVolume("chalkboard-pgdata")
    .AddDatabase("chalkboard");

builder.AddDotnetProject("chalkboard-web", webProjectPath)
    .WithReference(postgres)
    .WaitFor(postgres)
    .WithExternalHttpEndpoints()
    .WithHttpHealthCheck("/health")
    .WithEnvironment("Chalkboard__ScraperDir", scraperDir)
    .WithEnvironment("Chalkboard__ScraperDataDir", scraperDataDir)
    .WithEnvironment("Chalkboard__NhlScraperDataDir", nhlScraperDataDir)
    .WithEnvironment("Chalkboard__NbaProxyUrl", nbaProxy);

builder.AddDotnetProject("chalkboard-worker", workerProjectPath)
    .WithReference(postgres)
    .WaitFor(postgres)
    .WithEnvironment("Chalkboard__ScraperDir", scraperDir)
    .WithEnvironment("Chalkboard__ScraperDataDir", scraperDataDir)
    .WithEnvironment("Chalkboard__NhlScraperDataDir", nhlScraperDataDir)
    .WithEnvironment("Chalkboard__NbaProxyUrl", nbaProxy)
    .WithEnvironment("Chalkboard__WorkerRole", "All");

if (Directory.Exists(scraperDir))
{
    builder.AddExecutable("nba-scraper", "bash", scraperDir, "./run", "--max-games", "10")
        .WithEnvironment("CHALKBOARD_NBA_PROXY", nbaProxy)
        .WithExplicitStart();
    builder.AddExecutable("nhl-scraper", "bash", scraperDir, "./run-nhl", "--max-games", "10")
        .WithExplicitStart();
}

await builder.Build().RunAsync();
