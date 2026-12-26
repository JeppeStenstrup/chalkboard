using Chalkboard.Core.Auth;
using Chalkboard.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Chalkboard.Data.Configurations;

internal sealed class UserAccountConfiguration : IEntityTypeConfiguration<UserAccountEntity>
{
    public void Configure(EntityTypeBuilder<UserAccountEntity> builder)
    {
        builder.ToTable("UserAccounts");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd();
        builder.Property(x => x.Username).HasMaxLength(50).IsRequired();
        builder.Property(x => x.NormalizedUsername).HasMaxLength(50).IsRequired();
        builder.Property(x => x.PasswordHash).HasMaxLength(256).IsRequired();
        builder.Property(x => x.Role).HasMaxLength(16).IsRequired().HasDefaultValue(UserRoles.User);
        builder.Property(x => x.CreatedUtc).IsRequired();

        builder.HasIndex(x => x.NormalizedUsername).IsUnique();
    }
}
