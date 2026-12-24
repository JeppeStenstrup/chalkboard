using Chalkboard.Core.Infrastructure;
using Chalkboard.Data.Dna;
using Chalkboard.Data.Ingestion;
using Chalkboard.Data.Nba;
using Chalkboard.Data.Nhl;
using Chalkboard.Data.Playbook;
using Chalkboard.Data.Quizzes;
using Chalkboard.Data.Seeding;
using Chalkboard.Data.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Chalkboard.Data;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddChalkboardData(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = DatabasePathResolver.ResolveConnectionString(
            configuration.GetConnectionString("Chalkboard"),
            defaultFileName: "chalkboard.db");

        var ingestionOptions = new IngestionOptions
        {
            ScraperDataDir = configuration[$"{IngestionOptions.SectionName}:ScraperDataDir"]
                ?? "../../data/nba",
            NhlScraperDataDir = configuration[$"{IngestionOptions.SectionName}:NhlScraperDataDir"]
                ?? "../../data/nhl",
            IngestOnStartup = bool.TryParse(
                configuration[$"{IngestionOptions.SectionName}:IngestOnStartup"],
                out var ingestOnStartup) && ingestOnStartup
        };

        var defaultTeam = configuration[$"{ChalkboardPreferences.SectionName}:DefaultTeamAbbreviation"];
        var preferences = new ChalkboardPreferences
        {
            DefaultTeamAbbreviation = string.IsNullOrWhiteSpace(defaultTeam)
                ? ChalkboardPreferences.InitialDefaultTeamAbbreviation
                : defaultTeam.Trim().ToUpperInvariant()
        };

        services.AddSingleton(ingestionOptions);
        services.AddSingleton(preferences);
        services.AddDbContext<ChalkboardDbContext>(options =>
            options.UseSqlite(connectionString));
        services.AddScoped<NbaDataIngestionService>();
        services.AddScoped<NbaScraperRunnerService>();
        services.AddScoped<NhlDataIngestionService>();
        services.AddScoped<NhlScraperRunnerService>();
        services.AddScoped<NhlAnalyticsService>();
        services.AddScoped<PlaybookSeeder>();
        services.AddScoped<PlaybookService>();
        services.AddScoped<QuizProgressService>();
        services.AddScoped<ShotChartService>();
        services.AddScoped<PlayTypePairingService>();
        services.AddScoped<FilmStudyService>();
        services.AddScoped<PlayerStatsService>();
        services.AddScoped<TeamStatsService>();
        services.AddScoped<TeamHubService>();
        services.AddSingleton<PbpAnalyticsCache>();
        services.AddScoped<PbpAnalyticsService>();
        services.AddScoped<MatchupBlueprintService>();
        services.AddScoped<GameOverviewService>();
        services.AddScoped<GamePrepService>();
        services.AddScoped<DailyHubService>();
        services.AddScoped<TeamDnaService>();
        services.AddScoped<UserSettingsService>();

        return services;
    }

    public static async Task InitializeChalkboardDatabaseAsync(
        this IServiceProvider services,
        CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ChalkboardDbContext>();
        await dbContext.Database.MigrateAsync(cancellationToken);

        var seeder = scope.ServiceProvider.GetRequiredService<PlaybookSeeder>();
        await seeder.SeedAsync(cancellationToken);

        var options = scope.ServiceProvider.GetRequiredService<IngestionOptions>();
        if (options.IngestOnStartup)
        {
            var ingestion = scope.ServiceProvider.GetRequiredService<NbaDataIngestionService>();
            await ingestion.IngestAsync(cancellationToken: cancellationToken);

            var nhlIngestion = scope.ServiceProvider.GetRequiredService<NhlDataIngestionService>();
            await nhlIngestion.IngestAsync(cancellationToken: cancellationToken);
        }

        var settingsService = scope.ServiceProvider.GetRequiredService<UserSettingsService>();
        await settingsService.GetSettingsAsync(cancellationToken);
    }
}
