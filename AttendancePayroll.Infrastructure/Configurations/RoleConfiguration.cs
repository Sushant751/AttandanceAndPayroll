using AttendancePayroll.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AttendancePayroll.Infrastructure.Configurations;

public sealed class RoleConfiguration : IEntityTypeConfiguration<Role>
{
    public void Configure(EntityTypeBuilder<Role> builder)
    {
        builder.ToTable("Roles");

        builder.HasKey(r => r.RoleId);
        builder.Property(r => r.RoleId).ValueGeneratedNever();

        builder.Property(r => r.Name).HasMaxLength(100).IsRequired();
        builder.Property(r => r.NormalizedName).HasMaxLength(100).IsRequired();
        builder.Property(r => r.Description).HasMaxLength(500);
        builder.Property(r => r.IsSystemRole).HasDefaultValue(false);
        builder.Property(r => r.IsProtected).HasDefaultValue(false);
        builder.Property(r => r.IsActive).HasDefaultValue(true);
        builder.Property(r => r.CreatedAtUtc).IsRequired();
        builder.Property(r => r.RowVersion).IsRowVersion().IsConcurrencyToken();

        builder.HasIndex(r => r.Name).IsUnique().HasDatabaseName("UX_Roles_Name");
        builder.HasIndex(r => r.NormalizedName).IsUnique().HasDatabaseName("UX_Roles_NormalizedName");
    }
}
