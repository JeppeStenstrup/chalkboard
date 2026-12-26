using Chalkboard.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Chalkboard.Data.Configurations;

internal sealed class NbaTeamDnaStatConfiguration : IEntityTypeConfiguration<NbaTeamDnaStatEntity>
{
    public void Configure(EntityTypeBuilder<NbaTeamDnaStatEntity> builder)
    {
        builder.ToTable("NbaTeamDnaStats");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Season).HasMaxLength(16).IsRequired();
        builder.Property(x => x.SeasonType).HasMaxLength(32).IsRequired();
        builder.Property(x => x.TeamAbbreviation).HasMaxLength(8).IsRequired();
        builder.Property(x => x.TeamName).HasMaxLength(100).IsRequired();
        builder.HasIndex(x => new { x.Season, x.SeasonType, x.TeamAbbreviation }).IsUnique();
    }
}

internal sealed class TeamDnaSnapshotConfiguration : IEntityTypeConfiguration<TeamDnaSnapshotEntity>
{
    public void Configure(EntityTypeBuilder<TeamDnaSnapshotEntity> builder)
    {
        builder.ToTable("TeamDnaSnapshots");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Sport).HasMaxLength(8).IsRequired();
        builder.Property(x => x.Season).HasMaxLength(16).IsRequired();
        builder.Property(x => x.TeamAbbreviation).HasMaxLength(8).IsRequired();
        builder.Property(x => x.TeamFullName).HasMaxLength(100).IsRequired();
        builder.Property(x => x.SnapshotDate).HasMaxLength(16).IsRequired();
        builder.Property(x => x.SummaryTagline).HasMaxLength(256).IsRequired();
        builder.Property(x => x.VolatilityLabel).HasMaxLength(32).IsRequired();
        builder.Property(x => x.ArchetypesJson).IsRequired();
        builder.Property(x => x.AxesJson).IsRequired();
        builder.HasIndex(x => new { x.Sport, x.Season, x.TeamAbbreviation, x.SnapshotDate }).IsUnique();
        builder.HasIndex(x => new { x.Sport, x.Season, x.SnapshotDate });
    }
}

internal sealed class GamePredictionSnapshotConfiguration : IEntityTypeConfiguration<GamePredictionSnapshotEntity>
{
    public void Configure(EntityTypeBuilder<GamePredictionSnapshotEntity> builder)
    {
        builder.ToTable("GamePredictionSnapshots");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Sport).HasMaxLength(8).IsRequired();
        builder.Property(x => x.Season).HasMaxLength(16).IsRequired();
        builder.Property(x => x.GameId).HasMaxLength(24).IsRequired();
        builder.Property(x => x.GameDate).HasMaxLength(16).IsRequired();
        builder.Property(x => x.AwayTeamAbbreviation).HasMaxLength(8).IsRequired();
        builder.Property(x => x.HomeTeamAbbreviation).HasMaxLength(8).IsRequired();
        builder.Property(x => x.MarginUnit).HasMaxLength(12).IsRequired();
        builder.Property(x => x.ConfidenceLabel).HasMaxLength(32).IsRequired();
        builder.Property(x => x.FavoredTeamAbbreviation).HasMaxLength(8).IsRequired();
        builder.Property(x => x.VolatilityLabel).HasMaxLength(32).IsRequired();
        builder.Property(x => x.PredictionJson).IsRequired();
        builder.Property(x => x.KeysJson).IsRequired();
        builder.Property(x => x.AwayDnaJson).IsRequired();
        builder.Property(x => x.HomeDnaJson).IsRequired();
        builder.HasIndex(x => new { x.Sport, x.GameId }).IsUnique();
        builder.HasIndex(x => new { x.Sport, x.Season, x.GameDate });
    }
}
