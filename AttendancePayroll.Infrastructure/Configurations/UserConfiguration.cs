using AttendancePayroll.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AttendancePayroll.Infrastructure.Configurations;

public sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("Users", t =>
        {
            t.HasCheckConstraint("CK_Users_FailedLoginAttempts", "[FailedLoginAttempts] >= 0");
        });

        builder.HasKey(u => u.UserId);
        builder.Property(u => u.UserId).ValueGeneratedNever();

        builder.Property(u => u.Username).HasMaxLength(50).IsRequired();
        builder.Property(u => u.NormalizedUsername).HasMaxLength(50).IsRequired();
        builder.Property(u => u.FullName).HasMaxLength(150).IsRequired();
        builder.Property(u => u.Email).HasMaxLength(200).IsRequired();
        builder.Property(u => u.Mobile).HasMaxLength(25);
        builder.Property(u => u.PasswordHash).HasMaxLength(255).IsRequired();
        builder.Property(u => u.IsActive).HasDefaultValue(true);
        builder.Property(u => u.IsLocked).HasDefaultValue(false);
        builder.Property(u => u.IsProtectedSystemAccount).HasDefaultValue(false);
        builder.Property(u => u.FailedLoginAttempts).HasDefaultValue(0);
        builder.Property(u => u.CreatedAtUtc).IsRequired();
        builder.Property(u => u.RowVersion).IsRowVersion().IsConcurrencyToken();

        builder.HasIndex(u => u.Username).IsUnique().HasDatabaseName("UX_Users_Username");
        builder.HasIndex(u => u.NormalizedUsername).IsUnique().HasDatabaseName("UX_Users_NormalizedUsername");
        builder.HasIndex(u => u.Email).HasDatabaseName("IX_Users_Email");
        builder.HasIndex(u => new { u.IsActive, u.IsLocked }).HasDatabaseName("IX_Users_Status");
    }
}
