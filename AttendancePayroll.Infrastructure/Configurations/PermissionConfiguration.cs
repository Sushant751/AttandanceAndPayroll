using AttendancePayroll.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AttendancePayroll.Infrastructure.Configurations;

public sealed class PermissionConfiguration : IEntityTypeConfiguration<Permission>
{
    public void Configure(EntityTypeBuilder<Permission> builder)
    {
        builder.ToTable("Permissions");

        builder.HasKey(p => p.PermissionId);
        builder.Property(p => p.PermissionId).ValueGeneratedNever();

        builder.Property(p => p.Code).HasMaxLength(100).IsRequired();
        builder.Property(p => p.Name).HasMaxLength(150).IsRequired();
        builder.Property(p => p.ModuleCode).HasMaxLength(50).IsRequired();
        builder.Property(p => p.ModuleName).HasMaxLength(100).IsRequired();
        builder.Property(p => p.ActionType).HasMaxLength(50).IsRequired();
        builder.Property(p => p.Description).HasMaxLength(500);
        builder.Property(p => p.IsModuleImplemented).HasDefaultValue(true);

        builder.HasIndex(p => p.Code).IsUnique().HasDatabaseName("UX_Permissions_Code");
        builder.HasIndex(p => p.ModuleCode).HasDatabaseName("IX_Permissions_ModuleCode");
    }
}
