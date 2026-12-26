using Chalkboard.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Chalkboard.Data.Configurations;

internal sealed class FeatureFlagConfiguration : IEntityTypeConfiguration<FeatureFlagEntity>
{
    public void Configure(EntityTypeBuilder<FeatureFlagEntity> builder)
    {
        builder.ToTable("FeatureFlags");
        builder.HasKey(x => x.Key);
        builder.Property(x => x.Key).HasMaxLength(64).IsRequired();
        builder.Property(x => x.IsEnabled).IsRequired().HasDefaultValue(true);
        builder.Property(x => x.UpdatedUtc).IsRequired();
        builder.Property(x => x.UpdatedByUsername).HasMaxLength(50);
    }
}
