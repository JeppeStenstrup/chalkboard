using Chalkboard.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Chalkboard.Data.Configurations;

public sealed class BackgroundJobConfiguration : IEntityTypeConfiguration<BackgroundJobEntity>
{
    public void Configure(EntityTypeBuilder<BackgroundJobEntity> builder)
    {
        builder.ToTable("BackgroundJobs");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.JobType).HasMaxLength(40).IsRequired();
        builder.Property(x => x.Lane).HasMaxLength(16).IsRequired();
        builder.Property(x => x.Scope).HasMaxLength(16).IsRequired();
        builder.Property(x => x.Label).HasMaxLength(160).IsRequired();
        builder.Property(x => x.PayloadJson).IsRequired();
        builder.Property(x => x.Status).HasMaxLength(24).IsRequired();
        builder.Property(x => x.Phase).HasMaxLength(48);
        builder.Property(x => x.ProgressDetail).HasMaxLength(240);
        builder.Property(x => x.LogTail).HasMaxLength(12000);
        builder.Property(x => x.RequestedBy).HasMaxLength(64).IsRequired();
        builder.Property(x => x.WorkerInstance).HasMaxLength(80);
        builder.Property(x => x.ErrorMessage).HasMaxLength(1000);
        builder.Property(x => x.ResultSummary).HasMaxLength(500);

        builder.HasIndex(x => new { x.Status, x.Lane, x.RequestedUtc });
        builder.HasIndex(x => new { x.Scope, x.Status });
        builder.HasIndex(x => x.RequestedUtc);
    }
}
