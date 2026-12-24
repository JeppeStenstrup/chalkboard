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

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ChalkboardDbContext).Assembly);
    }
}
