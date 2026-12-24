using Chalkboard.Core.Infrastructure;

var builder = DistributedApplication.CreateBuilder(args);

var repoRoot = DatabasePathResolver.FindRepositoryRoot() ?? Directory.GetCurrentDirectory();
var webProjectPath = Path.Combine(repoRoot, "src", "Chalkboard.Web", "Chalkboard.Web.csproj");
var scraperDir = Path.Combine(repoRoot, "scraper");
var scraperDataDir = Path.Combine(repoRoot, "data", "nba");
var nhlScraperDataDir = Path.Combine(repoRoot, "data", "nhl");

builder.AddDotnetProject("chalkboard-web", webProjectPath)
    .WithExternalHttpEndpoints()
    .WithHttpHealthCheck("/health")
    .WithEnvironment("Chalkboard__ScraperDataDir", scraperDataDir)
    .WithEnvironment("Chalkboard__NhlScraperDataDir", nhlScraperDataDir);

if (Directory.Exists(scraperDir))
{
    builder.AddExecutable("nba-scraper", "bash", scraperDir, "./run", "--max-games", "10")
        .WithExplicitStart();
    builder.AddExecutable("nhl-scraper", "bash", scraperDir, "./run-nhl", "--max-games", "10")
        .WithExplicitStart();
}

await builder.Build().RunAsync();
