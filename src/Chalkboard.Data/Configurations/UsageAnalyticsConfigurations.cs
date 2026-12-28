using Chalkboard.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Chalkboard.Data.Configurations;

public sealed class UsageEventEntityConfiguration : IEntityTypeConfiguration<UsageEventEntity>
{
    public void Configure(EntityTypeBuilder<UsageEventEntity> builder)
    {
        builder.ToTable("UsageEvents");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.DayUtc).HasMaxLength(10).IsRequired();
        builder.Property(x => x.EventType).HasMaxLength(32).IsRequired();
        builder.Property(x => x.TrafficClass).HasMaxLength(16).IsRequired();
        builder.Property(x => x.Sport).HasMaxLength(8).IsRequired();
        builder.Property(x => x.RouteTemplate).HasMaxLength(128).IsRequired();
        builder.Property(x => x.TargetKey).HasMaxLength(128);
        builder.Property(x => x.TargetLabel).HasMaxLength(160);
        builder.Property(x => x.ReferrerHost).HasMaxLength(128).IsRequired();
        builder.Property(x => x.VisitorHash).HasMaxLength(32).IsRequired();
        builder.Property(x => x.UserAgentFamily).HasMaxLength(64);

        builder.HasIndex(x => x.DayUtc);
        builder.HasIndex(x => new { x.TrafficClass, x.OccurredUtc });
        builder.HasIndex(x => new { x.EventType, x.OccurredUtc });
    }
}

public sealed class UsageDailyRollupEntityConfiguration : IEntityTypeConfiguration<UsageDailyRollupEntity>
{
    public void Configure(EntityTypeBuilder<UsageDailyRollupEntity> builder)
    {
        builder.ToTable("UsageDailyRollups");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.DayUtc).HasMaxLength(10).IsRequired();
        builder.Property(x => x.DimensionType).HasMaxLength(24).IsRequired();
        builder.Property(x => x.DimensionKey).HasMaxLength(128).IsRequired();
        builder.Property(x => x.DimensionLabel).HasMaxLength(160);

        builder.HasIndex(x => new { x.DayUtc, x.DimensionType, x.DimensionKey }).IsUnique();
        builder.HasIndex(x => new { x.DimensionType, x.DayUtc });
    }
}
