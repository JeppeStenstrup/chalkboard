using Chalkboard.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Chalkboard.Data.Configurations;

public sealed class ScraperRunEntityConfiguration : IEntityTypeConfiguration<ScraperRunEntity>
{
    public void Configure(EntityTypeBuilder<ScraperRunEntity> builder)
    {
        builder.ToTable("ScraperRuns");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Sport).HasMaxLength(8).IsRequired();
        builder.Property(x => x.TriggerType).HasMaxLength(32).IsRequired();
        builder.Property(x => x.Jobs).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Status).HasMaxLength(24).IsRequired();
        builder.Property(x => x.ErrorMessage).HasMaxLength(1000);
        builder.Property(x => x.LogTail).HasMaxLength(8000);

        builder.HasIndex(x => new { x.Sport, x.StartedUtc });
        builder.HasIndex(x => x.StartedUtc);
    }
}

public sealed class ScraperScheduleStateEntityConfiguration : IEntityTypeConfiguration<ScraperScheduleStateEntity>
{
    public void Configure(EntityTypeBuilder<ScraperScheduleStateEntity> builder)
    {
        builder.ToTable("ScraperScheduleStates");
        builder.HasKey(x => x.Sport);

        builder.Property(x => x.Sport).HasMaxLength(8).IsRequired();
        builder.Property(x => x.CurrentJobLabel).HasMaxLength(160);
        builder.Property(x => x.LastErrorMessage).HasMaxLength(1000);
        builder.Property(x => x.NextRunLabel).HasMaxLength(160);
        builder.Property(x => x.NextRunJobs).HasMaxLength(200);
        builder.Property(x => x.UpcomingWavesJson).IsRequired();
    }
}
