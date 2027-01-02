using Chalkboard.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Chalkboard.Data.Configurations;

public sealed class ScheduledJobConfigConfiguration : IEntityTypeConfiguration<ScheduledJobConfigEntity>
{
    public void Configure(EntityTypeBuilder<ScheduledJobConfigEntity> builder)
    {
        builder.ToTable("ScheduledJobConfigs");
        builder.HasKey(x => x.Key);

        builder.Property(x => x.Key).HasMaxLength(64).IsRequired();
        builder.Property(x => x.UpdatedBy).HasMaxLength(64);
    }
}

public sealed class PrecomputedAnalyticsConfiguration : IEntityTypeConfiguration<PrecomputedAnalyticsEntity>
{
    public void Configure(EntityTypeBuilder<PrecomputedAnalyticsEntity> builder)
    {
        builder.ToTable("PrecomputedAnalytics");
        builder.HasKey(x => x.CacheKey);

        builder.Property(x => x.CacheKey).HasMaxLength(128).IsRequired();
        builder.Property(x => x.Category).HasMaxLength(32).IsRequired();
        builder.Property(x => x.Season).HasMaxLength(16).IsRequired();
        builder.Property(x => x.PayloadJson).IsRequired();

        builder.HasIndex(x => new { x.Category, x.Season });
    }
}
