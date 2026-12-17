using AttendancePayroll.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AttendancePayroll.Infrastructure.Configurations;

public sealed class LoginHistoryConfiguration : IEntityTypeConfiguration<LoginHistory>
{
    public void Configure(EntityTypeBuilder<LoginHistory> builder)
    {
        builder.ToTable("LoginHistory");

        builder.HasKey(lh => lh.LoginHistoryId);
        builder.Property(lh => lh.LoginHistoryId).ValueGeneratedNever();

        builder.Property(lh => lh.AttemptedUsername).HasMaxLength(100).IsRequired();
        builder.Property(lh => lh.LoginTimeUtc).IsRequired();
        builder.Property(lh => lh.Success).IsRequired();
        builder.Property(lh => lh.FailureReason).HasMaxLength(500);
        builder.Property(lh => lh.MachineName).HasMaxLength(150).IsRequired();

        builder.HasOne(lh => lh.User)
            .WithMany(u => u.LoginHistories)
            .HasForeignKey(lh => lh.UserId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(lh => lh.LoginTimeUtc).HasDatabaseName("IX_LoginHistory_LoginTimeUtc");
        builder.HasIndex(lh => new { lh.UserId, lh.LoginTimeUtc }).HasDatabaseName("IX_LoginHistory_User_Time");
        builder.HasIndex(lh => lh.Success).HasDatabaseName("IX_LoginHistory_Success");
    }
}

public sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.ToTable("AuditLogs");

        builder.HasKey(a => a.AuditId);
        builder.Property(a => a.AuditId).ValueGeneratedNever();

        builder.Property(a => a.Username).HasMaxLength(100);
        builder.Property(a => a.Action).HasMaxLength(100).IsRequired();
        builder.Property(a => a.Module).HasMaxLength(100).IsRequired();
        builder.Property(a => a.EntityName).HasMaxLength(100).IsRequired();
        builder.Property(a => a.EntityId).HasMaxLength(100);
        builder.Property(a => a.Description).HasMaxLength(1000).IsRequired();
        builder.Property(a => a.MachineName).HasMaxLength(150).IsRequired();
        builder.Property(a => a.CreatedAtUtc).IsRequired();

        builder.HasOne(a => a.User)
            .WithMany(u => u.AuditLogs)
            .HasForeignKey(a => a.UserId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(a => a.CreatedAtUtc).HasDatabaseName("IX_AuditLogs_CreatedAtUtc");
        builder.HasIndex(a => a.Module).HasDatabaseName("IX_AuditLogs_Module");
        builder.HasIndex(a => a.Action).HasDatabaseName("IX_AuditLogs_Action");
        builder.HasIndex(a => a.UserId).HasDatabaseName("IX_AuditLogs_UserId");
    }
}

public sealed class SystemSettingConfiguration : IEntityTypeConfiguration<SystemSetting>
{
    public void Configure(EntityTypeBuilder<SystemSetting> builder)
    {
        builder.ToTable("SystemSettings");

        builder.HasKey(s => s.SettingKey);
        builder.Property(s => s.SettingKey).HasMaxLength(150).IsRequired();
        builder.Property(s => s.SettingValue).HasMaxLength(2000).IsRequired();
        builder.Property(s => s.Category).HasMaxLength(100).IsRequired();
        builder.Property(s => s.DisplayName).HasMaxLength(150).IsRequired();
        builder.Property(s => s.Description).HasMaxLength(500);
        builder.Property(s => s.UpdatedAtUtc).IsRequired();
        builder.Property(s => s.RowVersion).IsRowVersion().IsConcurrencyToken();
    }
}
