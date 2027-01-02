using Chalkboard.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Chalkboard.Data.Configurations;

public sealed class AdminDiagnosticsSnapshotViewConfiguration : IEntityTypeConfiguration<AdminDiagnosticsSnapshotView>
{
    public void Configure(EntityTypeBuilder<AdminDiagnosticsSnapshotView> builder)
    {
        builder.HasNoKey();
        builder.ToView("admin_diagnostics_mv");
    }
}
