using Chalkboard.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Chalkboard.Data.Configurations;

public sealed class NotableMomentConfiguration : IEntityTypeConfiguration<NotableMomentEntity>
{
    public void Configure(EntityTypeBuilder<NotableMomentEntity> builder)
    {
        builder.ToTable("NotableMoments");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.MomentKey).HasMaxLength(128).IsRequired();
        builder.Property(x => x.Sport).HasMaxLength(8).IsRequired();
        builder.Property(x => x.Season).HasMaxLength(16).IsRequired();
        builder.Property(x => x.GameId).HasMaxLength(16).IsRequired();
        builder.Property(x => x.GameDate).HasMaxLength(16).IsRequired();
        builder.Property(x => x.Category).HasMaxLength(32).IsRequired();
        builder.Property(x => x.Severity).HasMaxLength(16).IsRequired();
        builder.Property(x => x.TeamAbbreviation).HasMaxLength(8).IsRequired();
        builder.Property(x => x.OpponentAbbreviation).HasMaxLength(8).IsRequired();
        builder.Property(x => x.PlayerName).HasMaxLength(120);
        builder.Property(x => x.Title).HasMaxLength(160).IsRequired();
        builder.Property(x => x.Detail).HasMaxLength(400).IsRequired();
        builder.Property(x => x.MetricBadge).HasMaxLength(48).IsRequired();

        builder.HasIndex(x => x.MomentKey).IsUnique();
        builder.HasIndex(x => new { x.Sport, x.GameDate });
        builder.HasIndex(x => new { x.Sport, x.DetectedUtc });
    }
}

public sealed class ModelCalibrationSnapshotConfiguration : IEntityTypeConfiguration<ModelCalibrationSnapshotEntity>
{
    public void Configure(EntityTypeBuilder<ModelCalibrationSnapshotEntity> builder)
    {
        builder.ToTable("ModelCalibrationSnapshots");
        builder.HasKey(x => x.Sport);

        builder.Property(x => x.Sport).HasMaxLength(8).IsRequired();
        builder.Property(x => x.Season).HasMaxLength(16).IsRequired();
        builder.Property(x => x.BucketsJson).IsRequired();
        builder.Property(x => x.TrendJson).IsRequired();
    }
}

public sealed class LiveGameStateConfiguration : IEntityTypeConfiguration<LiveGameStateEntity>
{
    public void Configure(EntityTypeBuilder<LiveGameStateEntity> builder)
    {
        builder.ToTable("LiveGameStates");
        builder.HasKey(x => x.GameKey);

        builder.Property(x => x.GameKey).HasMaxLength(32).IsRequired();
        builder.Property(x => x.Sport).HasMaxLength(8).IsRequired();
        builder.Property(x => x.GameId).HasMaxLength(16).IsRequired();
        builder.Property(x => x.GameDate).HasMaxLength(16).IsRequired();
        builder.Property(x => x.AwayTeamAbbreviation).HasMaxLength(8).IsRequired();
        builder.Property(x => x.HomeTeamAbbreviation).HasMaxLength(8).IsRequired();
        builder.Property(x => x.StatusText).HasMaxLength(64).IsRequired();
        builder.Property(x => x.Clock).HasMaxLength(24);
        builder.Property(x => x.ClutchLabel).HasMaxLength(48);

        builder.HasIndex(x => new { x.Sport, x.GameStatus });
        builder.HasIndex(x => new { x.Sport, x.GameDate });
    }
}
