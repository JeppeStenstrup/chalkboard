using Chalkboard.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Chalkboard.Data.Configurations;

internal sealed class NhlTeamConfiguration : IEntityTypeConfiguration<NhlTeamEntity>
{
    public void Configure(EntityTypeBuilder<NhlTeamEntity> builder)
    {
        builder.ToTable("NhlTeams");
        builder.HasKey(x => x.Abbreviation);
        builder.Property(x => x.Abbreviation).HasMaxLength(8);
        builder.Property(x => x.FullName).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Nickname).HasMaxLength(64).IsRequired();
        builder.Property(x => x.City).HasMaxLength(64).IsRequired();
        builder.Property(x => x.Conference).HasMaxLength(32).IsRequired();
        builder.Property(x => x.Division).HasMaxLength(32).IsRequired();
        builder.Property(x => x.StreakCode).HasMaxLength(8).IsRequired();
        builder.Property(x => x.LogoUrl).HasMaxLength(300);
        builder.Property(x => x.LogoDarkUrl).HasMaxLength(300);
    }
}

internal sealed class NhlPlayerConfiguration : IEntityTypeConfiguration<NhlPlayerEntity>
{
    public void Configure(EntityTypeBuilder<NhlPlayerEntity> builder)
    {
        builder.ToTable("NhlPlayers");
        builder.HasKey(x => x.PlayerId);
        builder.Property(x => x.PlayerId).ValueGeneratedNever();
        builder.Property(x => x.FullName).HasMaxLength(120).IsRequired();
        builder.Property(x => x.TeamAbbreviation).HasMaxLength(8).IsRequired();
        builder.Property(x => x.Position).HasMaxLength(8).IsRequired();
        builder.Property(x => x.ShootsCatches).HasMaxLength(4);
        builder.Property(x => x.BirthCountry).HasMaxLength(16);
        builder.Property(x => x.HeadshotUrl).HasMaxLength(300);
        builder.HasIndex(x => x.TeamAbbreviation);
    }
}

internal sealed class NhlGameConfiguration : IEntityTypeConfiguration<NhlGameEntity>
{
    public void Configure(EntityTypeBuilder<NhlGameEntity> builder)
    {
        builder.ToTable("NhlGames");
        builder.HasKey(x => x.GameId);
        builder.Property(x => x.GameId).HasMaxLength(16);
        builder.Property(x => x.Season).HasMaxLength(16).IsRequired();
        builder.Property(x => x.GameDate).HasMaxLength(16).IsRequired();
        builder.Property(x => x.GameTimeUtc).HasMaxLength(32);
        builder.Property(x => x.StatusText).HasMaxLength(32).IsRequired();
        builder.Property(x => x.HomeTeamAbbreviation).HasMaxLength(8).IsRequired();
        builder.Property(x => x.AwayTeamAbbreviation).HasMaxLength(8).IsRequired();
        builder.Property(x => x.ArenaName).HasMaxLength(120);
        builder.Property(x => x.Broadcaster).HasMaxLength(64);
        builder.Property(x => x.LastPeriodType).HasMaxLength(16);
        builder.Property(x => x.HighlightVideoUrl).HasMaxLength(256);
        builder.Property(x => x.HighlightVideoTitle).HasMaxLength(200);
        builder.HasIndex(x => new { x.Season, x.GameStatus, x.GameDate });
    }
}

internal sealed class NhlShotConfiguration : IEntityTypeConfiguration<NhlShotEntity>
{
    public void Configure(EntityTypeBuilder<NhlShotEntity> builder)
    {
        builder.ToTable("NhlShots");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Season).HasMaxLength(16).IsRequired();
        builder.Property(x => x.GameId).HasMaxLength(16).IsRequired();
        builder.Property(x => x.GameDate).HasMaxLength(16).IsRequired();
        builder.Property(x => x.TimeInPeriod).HasMaxLength(16).IsRequired();
        builder.Property(x => x.TeamAbbreviation).HasMaxLength(8).IsRequired();
        builder.Property(x => x.PlayerName).HasMaxLength(120).IsRequired();
        builder.Property(x => x.GoalieName).HasMaxLength(120);
        builder.Property(x => x.EventType).HasMaxLength(32).IsRequired();
        builder.Property(x => x.ShotType).HasMaxLength(32).IsRequired();
        builder.Property(x => x.ZoneCode).HasMaxLength(8).IsRequired();
        builder.Property(x => x.SituationCode).HasMaxLength(8).IsRequired();
        builder.HasIndex(x => new { x.GameId, x.EventId }).IsUnique();
        builder.HasIndex(x => new { x.Season, x.TeamAbbreviation });
        builder.HasIndex(x => new { x.Season, x.PlayerId });
    }
}

internal sealed class NhlPlayByPlayEventConfiguration : IEntityTypeConfiguration<NhlPlayByPlayEventEntity>
{
    public void Configure(EntityTypeBuilder<NhlPlayByPlayEventEntity> builder)
    {
        builder.ToTable("NhlPlayByPlayEvents");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.GameId).HasMaxLength(16).IsRequired();
        builder.Property(x => x.TimeInPeriod).HasMaxLength(16).IsRequired();
        builder.Property(x => x.TimeRemaining).HasMaxLength(16).IsRequired();
        builder.Property(x => x.SituationCode).HasMaxLength(8);
        builder.Property(x => x.TeamAbbreviation).HasMaxLength(8);
        builder.Property(x => x.PlayerName).HasMaxLength(120);
        builder.Property(x => x.Assist1PlayerName).HasMaxLength(120);
        builder.Property(x => x.Assist2PlayerName).HasMaxLength(120);
        builder.Property(x => x.EventType).HasMaxLength(40).IsRequired();
        builder.Property(x => x.ShotType).HasMaxLength(32);
        builder.Property(x => x.ZoneCode).HasMaxLength(8);
        builder.Property(x => x.Description).HasMaxLength(500).IsRequired();
        builder.HasIndex(x => new { x.GameId, x.EventId }).IsUnique();
    }
}

internal sealed class NhlShiftConfiguration : IEntityTypeConfiguration<NhlShiftEntity>
{
    public void Configure(EntityTypeBuilder<NhlShiftEntity> builder)
    {
        builder.ToTable("NhlShifts");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.GameId).HasMaxLength(16).IsRequired();
        builder.Property(x => x.PlayerName).HasMaxLength(120).IsRequired();
        builder.Property(x => x.TeamAbbreviation).HasMaxLength(8).IsRequired();
        builder.Property(x => x.StartTime).HasMaxLength(16).IsRequired();
        builder.Property(x => x.EndTime).HasMaxLength(16).IsRequired();
        builder.HasIndex(x => new { x.GameId, x.PlayerId, x.Period, x.ShiftNumber });
    }
}

internal sealed class NhlGoalReplayConfiguration : IEntityTypeConfiguration<NhlGoalReplayEntity>
{
    public void Configure(EntityTypeBuilder<NhlGoalReplayEntity> builder)
    {
        builder.ToTable("NhlGoalReplays");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Season).HasMaxLength(16).IsRequired();
        builder.Property(x => x.GameId).HasMaxLength(16).IsRequired();
        builder.Property(x => x.TimeInPeriod).HasMaxLength(16).IsRequired();
        builder.Property(x => x.TeamAbbreviation).HasMaxLength(8).IsRequired();
        builder.Property(x => x.ScorerName).HasMaxLength(120).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(500).IsRequired();
        builder.Property(x => x.HomeTeamAbbreviation).HasMaxLength(8).IsRequired();
        builder.Property(x => x.AwayTeamAbbreviation).HasMaxLength(8).IsRequired();
        builder.Property(x => x.FramesJson).IsRequired();
        builder.HasIndex(x => new { x.GameId, x.EventId }).IsUnique();
    }
}

internal sealed class NhlSkaterSeasonStatConfiguration : IEntityTypeConfiguration<NhlSkaterSeasonStatEntity>
{
    public void Configure(EntityTypeBuilder<NhlSkaterSeasonStatEntity> builder)
    {
        builder.ToTable("NhlSkaterSeasonStats");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Season).HasMaxLength(16).IsRequired();
        builder.Property(x => x.SeasonType).HasMaxLength(32).IsRequired();
        builder.Property(x => x.PlayerName).HasMaxLength(120).IsRequired();
        builder.Property(x => x.TeamAbbreviation).HasMaxLength(8).IsRequired();
        builder.Property(x => x.Position).HasMaxLength(8).IsRequired();
        builder.Property(x => x.HeadshotUrl).HasMaxLength(300);
        builder.HasIndex(x => new { x.Season, x.SeasonType, x.PlayerId }).IsUnique();
        builder.HasIndex(x => new { x.Season, x.TeamAbbreviation });
    }
}

internal sealed class NhlGoalieSeasonStatConfiguration : IEntityTypeConfiguration<NhlGoalieSeasonStatEntity>
{
    public void Configure(EntityTypeBuilder<NhlGoalieSeasonStatEntity> builder)
    {
        builder.ToTable("NhlGoalieSeasonStats");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Season).HasMaxLength(16).IsRequired();
        builder.Property(x => x.SeasonType).HasMaxLength(32).IsRequired();
        builder.Property(x => x.PlayerName).HasMaxLength(120).IsRequired();
        builder.Property(x => x.TeamAbbreviation).HasMaxLength(8).IsRequired();
        builder.Property(x => x.HeadshotUrl).HasMaxLength(300);
        builder.HasIndex(x => new { x.Season, x.SeasonType, x.PlayerId }).IsUnique();
        builder.HasIndex(x => new { x.Season, x.TeamAbbreviation });
    }
}

internal sealed class NhlTeamGameLogConfiguration : IEntityTypeConfiguration<NhlTeamGameLogEntity>
{
    public void Configure(EntityTypeBuilder<NhlTeamGameLogEntity> builder)
    {
        builder.ToTable("NhlTeamGameLogs");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Season).HasMaxLength(16).IsRequired();
        builder.Property(x => x.GameId).HasMaxLength(16).IsRequired();
        builder.Property(x => x.GameDate).HasMaxLength(16).IsRequired();
        builder.Property(x => x.TeamAbbreviation).HasMaxLength(8).IsRequired();
        builder.Property(x => x.OpponentAbbreviation).HasMaxLength(8).IsRequired();
        builder.HasIndex(x => new { x.GameId, x.TeamAbbreviation }).IsUnique();
        builder.HasIndex(x => new { x.Season, x.TeamAbbreviation, x.GameDate });
    }
}

internal sealed class NhlSkaterGameLogConfiguration : IEntityTypeConfiguration<NhlSkaterGameLogEntity>
{
    public void Configure(EntityTypeBuilder<NhlSkaterGameLogEntity> builder)
    {
        builder.ToTable("NhlSkaterGameLogs");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Season).HasMaxLength(16).IsRequired();
        builder.Property(x => x.GameId).HasMaxLength(16).IsRequired();
        builder.Property(x => x.GameDate).HasMaxLength(16).IsRequired();
        builder.Property(x => x.PlayerName).HasMaxLength(120).IsRequired();
        builder.Property(x => x.TeamAbbreviation).HasMaxLength(8).IsRequired();
        builder.Property(x => x.OpponentAbbreviation).HasMaxLength(8).IsRequired();
        builder.Property(x => x.Position).HasMaxLength(8).IsRequired();
        builder.HasIndex(x => new { x.GameId, x.PlayerId }).IsUnique();
        builder.HasIndex(x => new { x.Season, x.TeamAbbreviation, x.GameDate });
        builder.HasIndex(x => new { x.Season, x.PlayerId });
    }
}

internal sealed class NhlGoalieGameLogConfiguration : IEntityTypeConfiguration<NhlGoalieGameLogEntity>
{
    public void Configure(EntityTypeBuilder<NhlGoalieGameLogEntity> builder)
    {
        builder.ToTable("NhlGoalieGameLogs");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Season).HasMaxLength(16).IsRequired();
        builder.Property(x => x.GameId).HasMaxLength(16).IsRequired();
        builder.Property(x => x.GameDate).HasMaxLength(16).IsRequired();
        builder.Property(x => x.PlayerName).HasMaxLength(120).IsRequired();
        builder.Property(x => x.TeamAbbreviation).HasMaxLength(8).IsRequired();
        builder.Property(x => x.OpponentAbbreviation).HasMaxLength(8).IsRequired();
        builder.Property(x => x.Decision).HasMaxLength(8).IsRequired();
        builder.HasIndex(x => new { x.GameId, x.PlayerId }).IsUnique();
        builder.HasIndex(x => new { x.Season, x.TeamAbbreviation, x.GameDate });
    }
}

internal sealed class NhlPlayerInjuryConfiguration : IEntityTypeConfiguration<NhlPlayerInjuryEntity>
{
    public void Configure(EntityTypeBuilder<NhlPlayerInjuryEntity> builder)
    {
        builder.ToTable("NhlPlayerInjuries");
        builder.HasKey(x => x.InjuryId);
        builder.Property(x => x.InjuryId).HasMaxLength(128);
        builder.Property(x => x.TeamAbbreviation).HasMaxLength(8).IsRequired();
        builder.Property(x => x.TeamName).HasMaxLength(100).IsRequired();
        builder.Property(x => x.PlayerName).HasMaxLength(120).IsRequired();
        builder.Property(x => x.Position).HasMaxLength(16);
        builder.Property(x => x.Status).HasMaxLength(40).IsRequired();
        builder.Property(x => x.InjuryType).HasMaxLength(120);
        builder.Property(x => x.ReturnDate).HasMaxLength(32);
        builder.Property(x => x.ShortComment).HasMaxLength(600);
        builder.Property(x => x.UpdatedUtc).HasMaxLength(48);
        builder.HasIndex(x => x.TeamAbbreviation);
    }
}
