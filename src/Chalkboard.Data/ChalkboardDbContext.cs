using Microsoft.EntityFrameworkCore;

namespace Chalkboard.Data;

public sealed class ChalkboardDbContext(DbContextOptions<ChalkboardDbContext> options)
    : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ChalkboardDbContext).Assembly);
    }
}
