using Chalkboard.Core.Infrastructure;
using Chalkboard.Data.Admin;
using Chalkboard.Data.Auth;
using Chalkboard.Data.Dna;
using Chalkboard.Data.Features;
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
        var connectionString =
            configuration.GetConnectionString("chalkboard")
            ?? configuration.GetConnectionString("Chalkboard")
            ?? "Host=localhost;Port=5432;Database=chalkboard;Username=postgres;Password=postgres";

        var nbaProxy = configuration[$"{IngestionOptions.SectionName}:NbaProxyUrl"];
        if (string.IsNullOrWhiteSpace(nbaProxy))
            nbaProxy = Environment.GetEnvironmentVariable("CHALKBOARD_NBA_PROXY");

        var ingestApiKey = configuration[$"{IngestionOptions.SectionName}:IngestApiKey"];
        if (string.IsNullOrWhiteSpace(ingestApiKey))
            ingestApiKey = Environment.GetEnvironmentVariable("CHALKBOARD_INGEST_API_KEY");

        var ingestionOptions = new IngestionOptions
        {
            ScraperDir = configuration[$"{IngestionOptions.SectionName}:ScraperDir"],
            ScraperDataDir = configuration[$"{IngestionOptions.SectionName}:ScraperDataDir"]
                ?? "../../data/nba",
            NhlScraperDataDir = configuration[$"{IngestionOptions.SectionName}:NhlScraperDataDir"]
                ?? "../../data/nhl",
            NbaProxyUrl = string.IsNullOrWhiteSpace(nbaProxy) ? null : nbaProxy.Trim(),
            IngestApiKey = string.IsNullOrWhiteSpace(ingestApiKey) ? null : ingestApiKey.Trim(),
            IngestOnStartup = bool.TryParse(
                configuration[$"{IngestionOptions.SectionName}:IngestOnStartup"],
                out var ingestOnStartup) && ingestOnStartup,
            EnableAutoScheduler = !bool.TryParse(
                configuration[$"{IngestionOptions.SectionName}:EnableAutoScheduler"],
                out var enableAuto) || enableAuto,
            EnableNhl = !bool.TryParse(
                configuration[$"{IngestionOptions.SectionName}:EnableNhl"],
                out var enableNhl) || enableNhl,
            WorkerRole = string.IsNullOrWhiteSpace(configuration[$"{IngestionOptions.SectionName}:WorkerRole"])
                ? "All"
                : configuration[$"{IngestionOptions.SectionName}:WorkerRole"]!.Trim(),
            WebInternalUrl = string.IsNullOrWhiteSpace(configuration[$"{IngestionOptions.SectionName}:WebInternalUrl"])
                ? null
                : configuration[$"{IngestionOptions.SectionName}:WebInternalUrl"]!.Trim(),
            BackupDir = string.IsNullOrWhiteSpace(configuration[$"{IngestionOptions.SectionName}:BackupDir"])
                ? null
                : configuration[$"{IngestionOptions.SectionName}:BackupDir"]!.Trim(),
            ShareCardCacheDir = string.IsNullOrWhiteSpace(configuration[$"{IngestionOptions.SectionName}:ShareCardCacheDir"])
                ? null
                : configuration[$"{IngestionOptions.SectionName}:ShareCardCacheDir"]!.Trim()
        };

        var adminUsername = configuration[$"{AuthOptions.SectionName}:AdminUsername"];
        if (string.IsNullOrWhiteSpace(adminUsername))
            adminUsername = Environment.GetEnvironmentVariable("CHALKBOARD_ADMIN_USERNAME");

        var dpKeysDir = configuration[$"{AuthOptions.SectionName}:DataProtectionKeysDir"];
        if (string.IsNullOrWhiteSpace(dpKeysDir))
            dpKeysDir = Environment.GetEnvironmentVariable("CHALKBOARD_DPKEYS_DIR");

        var authOptions = new AuthOptions
        {
            AdminUsername = string.IsNullOrWhiteSpace(adminUsername) ? null : adminUsername.Trim(),
            DataProtectionKeysDir = string.IsNullOrWhiteSpace(dpKeysDir) ? null : dpKeysDir.Trim()
        };

        services.AddSingleton(ingestionOptions);
        services.AddSingleton(authOptions);
        services.AddScoped(_ => new ChalkboardPreferences());
        services.AddDbContextFactory<ChalkboardDbContext>(options =>
            options.UseNpgsql(connectionString));
        services.AddScoped<AuthService>();
        services.AddSingleton<FeatureFlagCache>();
        services.AddScoped<FeatureFlagService>();
        services.AddScoped<ScraperObservabilityService>();
        services.AddScoped<BackgroundJobService>();
        services.AddScoped<ScheduledJobConfigService>();
        services.AddScoped<SelfHealIntegrityService>();
        services.AddScoped<DbHousekeepingService>();
        services.AddScoped<AnalyticsPrecomputeService>();
        services.AddScoped<ShareCardPrewarmService>();
        services.AddScoped<AdminDiagnosticsService>();
        services.AddSingleton<UsageEventQueue>();
        services.AddScoped<UsageAnalyticsService>();
        services.AddScoped<NbaDataIngestionService>();
        services.AddScoped<NbaScraperRunnerService>();
        services.AddScoped<NhlDataIngestionService>();
        services.AddScoped<NhlScraperRunnerService>();
        services.AddScoped<NhlAnalyticsService>();
        services.AddScoped<NhlStatsService>();
        services.AddScoped<NhlGameOverviewService>();
        services.AddScoped<NhlGamePrepService>();
        services.AddScoped<NhlFilmStudyService>();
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
        services.AddScoped<NotableMomentsService>();
        services.AddScoped<ModelCalibrationService>();
        services.AddSingleton<LiveGamePulseService>();
        services.AddScoped<UserSettingsService>();

        return services;
    }

    public static async Task InitializeChalkboardDatabaseAsync(
        this IServiceProvider services,
        CancellationToken cancellationToken = default,
        bool isWorker = false)
    {
        await using var scope = services.CreateAsyncScope();
        var dbFactory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<ChalkboardDbContext>>();
        await using (var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken))
        {
            await dbContext.Database.OpenConnectionAsync(cancellationToken);
            try
            {
                await dbContext.Database.ExecuteSqlRawAsync(
                    "SELECT pg_advisory_lock(hashtext('chalkboard_ef_migrate'));",
                    cancellationToken);
                try
                {
                    await dbContext.Database.MigrateAsync(cancellationToken);
                }
                finally
                {
                    await dbContext.Database.ExecuteSqlRawAsync(
                        "SELECT pg_advisory_unlock(hashtext('chalkboard_ef_migrate'));",
                        CancellationToken.None);
                }
            }
            finally
            {
                await dbContext.Database.CloseConnectionAsync();
            }
        }

        var seeder = scope.ServiceProvider.GetRequiredService<PlaybookSeeder>();
        await seeder.SeedAsync(cancellationToken);

        var options = scope.ServiceProvider.GetRequiredService<IngestionOptions>();
        if (isWorker && options.IngestOnStartup)
        {
            var ingestion = scope.ServiceProvider.GetRequiredService<NbaDataIngestionService>();
            await ingestion.IngestAsync(cancellationToken: cancellationToken);

            if (options.EnableNhl)
            {
                var nhlIngestion = scope.ServiceProvider.GetRequiredService<NhlDataIngestionService>();
                await nhlIngestion.IngestAsync(cancellationToken: cancellationToken);
            }
        }

        var authService = scope.ServiceProvider.GetRequiredService<AuthService>();
        await authService.EnsureBootstrapAdminAsync(cancellationToken);

        var featureFlags = scope.ServiceProvider.GetRequiredService<FeatureFlagService>();
        await featureFlags.EnsureSeededAndWarmCacheAsync(cancellationToken);

        var scheduledJobs = scope.ServiceProvider.GetRequiredService<ScheduledJobConfigService>();
        await scheduledJobs.EnsureSeededAsync(cancellationToken);

        if (isWorker)
        {
            var diagnostics = scope.ServiceProvider.GetRequiredService<AdminDiagnosticsService>();
            await diagnostics.TryRefreshMaterializedViewSafeAsync("Startup", cancellationToken);
        }
    }
}
