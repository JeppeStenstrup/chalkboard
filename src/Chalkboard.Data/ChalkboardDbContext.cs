using Chalkboard.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Chalkboard.Data;

public sealed class ChalkboardDbContext(DbContextOptions<ChalkboardDbContext> options)
    : DbContext(options)
{
    public DbSet<TeamEntity> Teams => Set<TeamEntity>();
    public DbSet<PlayerEntity> Players => Set<PlayerEntity>();
    public DbSet<ShotEntity> Shots => Set<ShotEntity>();
    public DbSet<PlayTypeStatEntity> PlayTypeStats => Set<PlayTypeStatEntity>();
    public DbSet<GameEntity> Games => Set<GameEntity>();
    public DbSet<PlayByPlayEventEntity> PlayByPlayEvents => Set<PlayByPlayEventEntity>();
    public DbSet<PlayerSeasonStatEntity> PlayerSeasonStats => Set<PlayerSeasonStatEntity>();
    public DbSet<PlayerGameLogEntity> PlayerGameLogs => Set<PlayerGameLogEntity>();
    public DbSet<ScheduledGameEntity> ScheduledGames => Set<ScheduledGameEntity>();
    public DbSet<PlayerInjuryEntity> PlayerInjuries => Set<PlayerInjuryEntity>();
    public DbSet<PlayerPassingStatEntity> PlayerPassingStats => Set<PlayerPassingStatEntity>();
    public DbSet<PlayDefinitionEntity> PlayDefinitions => Set<PlayDefinitionEntity>();
    public DbSet<QuizAttemptEntity> QuizAttempts => Set<QuizAttemptEntity>();
    public DbSet<PlayMasteryEntity> PlayMasteries => Set<PlayMasteryEntity>();
    public DbSet<PossessionTagEntity> PossessionTags => Set<PossessionTagEntity>();
    public DbSet<IngestedFileEntity> IngestedFiles => Set<IngestedFileEntity>();
    public DbSet<UserSettingsEntity> UserSettings => Set<UserSettingsEntity>();
    public DbSet<UserAccountEntity> UserAccounts => Set<UserAccountEntity>();
    public DbSet<FeatureFlagEntity> FeatureFlags => Set<FeatureFlagEntity>();

    // NHL entities
    public DbSet<NhlTeamEntity> NhlTeams => Set<NhlTeamEntity>();
    public DbSet<NhlPlayerEntity> NhlPlayers => Set<NhlPlayerEntity>();
    public DbSet<NhlGameEntity> NhlGames => Set<NhlGameEntity>();
    public DbSet<NhlShotEntity> NhlShots => Set<NhlShotEntity>();
    public DbSet<NhlPlayByPlayEventEntity> NhlPlayByPlayEvents => Set<NhlPlayByPlayEventEntity>();
    public DbSet<NhlShiftEntity> NhlShifts => Set<NhlShiftEntity>();
    public DbSet<NhlGoalReplayEntity> NhlGoalReplays => Set<NhlGoalReplayEntity>();
    public DbSet<NhlSkaterSeasonStatEntity> NhlSkaterSeasonStats => Set<NhlSkaterSeasonStatEntity>();
    public DbSet<NhlGoalieSeasonStatEntity> NhlGoalieSeasonStats => Set<NhlGoalieSeasonStatEntity>();
    public DbSet<NhlTeamGameLogEntity> NhlTeamGameLogs => Set<NhlTeamGameLogEntity>();
    public DbSet<NhlSkaterGameLogEntity> NhlSkaterGameLogs => Set<NhlSkaterGameLogEntity>();
    public DbSet<NhlGoalieGameLogEntity> NhlGoalieGameLogs => Set<NhlGoalieGameLogEntity>();
    public DbSet<NhlPlayerInjuryEntity> NhlPlayerInjuries => Set<NhlPlayerInjuryEntity>();

    // DNA & Prediction Snapshots (NBA + NHL)
    public DbSet<NbaTeamDnaStatEntity> NbaTeamDnaStats => Set<NbaTeamDnaStatEntity>();
    public DbSet<TeamDnaSnapshotEntity> TeamDnaSnapshots => Set<TeamDnaSnapshotEntity>();
    public DbSet<GamePredictionSnapshotEntity> GamePredictionSnapshots => Set<GamePredictionSnapshotEntity>();
    public DbSet<NotableMomentEntity> NotableMoments => Set<NotableMomentEntity>();
    public DbSet<ModelCalibrationSnapshotEntity> ModelCalibrationSnapshots => Set<ModelCalibrationSnapshotEntity>();
    public DbSet<LiveGameStateEntity> LiveGameStates => Set<LiveGameStateEntity>();

    // Scraper & Worker Observability
    public DbSet<ScraperRunEntity> ScraperRuns => Set<ScraperRunEntity>();
    public DbSet<ScraperScheduleStateEntity> ScraperScheduleStates => Set<ScraperScheduleStateEntity>();
    public DbSet<BackgroundJobEntity> BackgroundJobs => Set<BackgroundJobEntity>();
    public DbSet<ScheduledJobConfigEntity> ScheduledJobConfigs => Set<ScheduledJobConfigEntity>();
    public DbSet<PrecomputedAnalyticsEntity> PrecomputedAnalytics => Set<PrecomputedAnalyticsEntity>();

    // First-Party Usage Analytics
    public DbSet<UsageEventEntity> UsageEvents => Set<UsageEventEntity>();
    public DbSet<UsageDailyRollupEntity> UsageDailyRollups => Set<UsageDailyRollupEntity>();

    // Materialized Admin Diagnostics View
    public DbSet<AdminDiagnosticsSnapshotView> AdminDiagnosticsView => Set<AdminDiagnosticsSnapshotView>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ChalkboardDbContext).Assembly);
    }
}
