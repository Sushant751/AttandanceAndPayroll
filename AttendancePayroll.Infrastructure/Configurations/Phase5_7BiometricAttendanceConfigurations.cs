using AttendancePayroll.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AttendancePayroll.Infrastructure.Configurations;

public sealed class BiometricDeviceConfiguration : IEntityTypeConfiguration<BiometricDevice>
{
    public void Configure(EntityTypeBuilder<BiometricDevice> builder)
    {
        builder.ToTable("BiometricDevices");
        builder.HasKey(d => d.DeviceId);
        builder.Property(d => d.DeviceId).ValueGeneratedNever();
        builder.Property(d => d.DeviceName).HasMaxLength(150).IsRequired();
        builder.Property(d => d.Manufacturer).HasMaxLength(80).IsRequired();
        builder.Property(d => d.Model).HasMaxLength(80).IsRequired();
        builder.Property(d => d.SerialNumber).HasMaxLength(100).IsRequired();
        builder.Property(d => d.IpAddress).HasMaxLength(64).IsRequired();
        builder.Property(d => d.CredentialEncrypted).HasMaxLength(300);
        builder.Property(d => d.Location).HasMaxLength(200);
        builder.HasOne(d => d.Branch).WithMany().HasForeignKey(d => d.BranchId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(d => d.SerialNumber).IsUnique().HasDatabaseName("UX_BiometricDevices_Serial");
    }
}

public sealed class BiometricDeviceUserConfiguration : IEntityTypeConfiguration<BiometricDeviceUser>
{
    public void Configure(EntityTypeBuilder<BiometricDeviceUser> builder)
    {
        builder.ToTable("BiometricDeviceUsers");
        builder.HasKey(u => u.DeviceUserRecordId);
        builder.Property(u => u.DeviceUserRecordId).ValueGeneratedNever();
        builder.Property(u => u.DeviceUserId).HasMaxLength(50).IsRequired();
        builder.Property(u => u.DeviceUserName).HasMaxLength(150);
        builder.HasOne(u => u.Device).WithMany(d => d.DeviceUsers).HasForeignKey(u => u.DeviceId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(u => u.MappedEmployee).WithMany().HasForeignKey(u => u.MappedEmployeeId).OnDelete(DeleteBehavior.SetNull);
        builder.HasIndex(u => new { u.DeviceId, u.DeviceUserId }).IsUnique().HasDatabaseName("UX_BiometricDeviceUsers_Dev_User");
    }
}

public sealed class BiometricAttendanceLogConfiguration : IEntityTypeConfiguration<BiometricAttendanceLog>
{
    public void Configure(EntityTypeBuilder<BiometricAttendanceLog> builder)
    {
        builder.ToTable("BiometricAttendanceLogs");
        builder.HasKey(l => l.RawLogId);
        builder.Property(l => l.RawLogId).ValueGeneratedNever();
        builder.Property(l => l.DeviceUserId).HasMaxLength(50).IsRequired();
        builder.Property(l => l.VerifyMode).HasMaxLength(40).IsRequired();
        builder.Property(l => l.RawDirection).HasMaxLength(20);
        builder.Property(l => l.IdempotencyKey).HasMaxLength(160).IsRequired();
        builder.Property(l => l.ProcessingError).HasMaxLength(500);
        builder.HasOne(l => l.Device).WithMany().HasForeignKey(l => l.DeviceId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(l => l.Employee).WithMany().HasForeignKey(l => l.EmployeeId).OnDelete(DeleteBehavior.SetNull);
        builder.HasIndex(l => l.IdempotencyKey).IsUnique().HasDatabaseName("UX_BiometricAttendanceLogs_Idempotency");
        builder.HasIndex(l => l.PunchTimeUtc).HasDatabaseName("IX_BiometricAttendanceLogs_PunchTime");
    }
}

public sealed class BiometricSyncLogConfiguration : IEntityTypeConfiguration<BiometricSyncLog>
{
    public void Configure(EntityTypeBuilder<BiometricSyncLog> builder)
    {
        builder.ToTable("BiometricSyncLogs");
        builder.HasKey(s => s.SyncLogId);
        builder.Property(s => s.SyncLogId).ValueGeneratedNever();
        builder.Property(s => s.ErrorMessage).HasMaxLength(1000);
        builder.HasOne(s => s.Device).WithMany(d => d.SyncLogs).HasForeignKey(s => s.DeviceId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(s => s.StartedAtUtc).HasDatabaseName("IX_BiometricSyncLogs_StartedAt");
    }
}

public sealed class AttendancePolicyConfiguration : IEntityTypeConfiguration<AttendancePolicy>
{
    public void Configure(EntityTypeBuilder<AttendancePolicy> builder)
    {
        builder.ToTable("AttendancePolicies");
        builder.HasKey(p => p.AttendancePolicyId);
        builder.Property(p => p.AttendancePolicyId).ValueGeneratedNever();
        builder.Property(p => p.PolicyName).HasMaxLength(150).IsRequired();
        builder.Property(p => p.MinHoursForFullDay).HasPrecision(5, 2);
        builder.Property(p => p.MinHoursForHalfDay).HasPrecision(5, 2);
        builder.Property(p => p.DailyOvertimeRateMultiplier).HasPrecision(5, 2);
        builder.Property(p => p.HolidayOvertimeRateMultiplier).HasPrecision(5, 2);
        builder.HasOne(p => p.Company).WithMany().HasForeignKey(p => p.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class AttendancePunchConfiguration : IEntityTypeConfiguration<AttendancePunch>
{
    public void Configure(EntityTypeBuilder<AttendancePunch> builder)
    {
        builder.ToTable("AttendancePunches");
        builder.HasKey(p => p.PunchId);
        builder.Property(p => p.PunchId).ValueGeneratedNever();
        builder.Property(p => p.DirectionHint).HasMaxLength(20);
        builder.Property(p => p.Remarks).HasMaxLength(500);
        builder.HasOne(p => p.Employee).WithMany().HasForeignKey(p => p.EmployeeId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(p => new { p.EmployeeId, p.PunchTimeUtc }).HasDatabaseName("IX_AttendancePunches_Emp_Time");
    }
}

public sealed class AttendanceRecordConfiguration : IEntityTypeConfiguration<AttendanceRecord>
{
    public void Configure(EntityTypeBuilder<AttendanceRecord> builder)
    {
        builder.ToTable("AttendanceRecords");
        builder.HasKey(r => r.AttendanceRecordId);
        builder.Property(r => r.AttendanceRecordId).ValueGeneratedNever();
        builder.Property(r => r.TotalWorkedHours).HasPrecision(6, 2);
        builder.Property(r => r.BreakHours).HasPrecision(6, 2);
        builder.Property(r => r.NetWorkedHours).HasPrecision(6, 2);
        builder.Property(r => r.OvertimeHours).HasPrecision(6, 2);
        builder.Property(r => r.Remarks).HasMaxLength(500);
        builder.HasOne(r => r.Employee).WithMany().HasForeignKey(r => r.EmployeeId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(r => r.Shift).WithMany().HasForeignKey(r => r.ShiftId).OnDelete(DeleteBehavior.SetNull);
        builder.HasIndex(r => new { r.EmployeeId, r.AttendanceDate }).IsUnique().HasDatabaseName("UX_AttendanceRecords_Emp_Date");
        builder.HasIndex(r => r.AttendanceDate).HasDatabaseName("IX_AttendanceRecords_Date");
    }
}

public sealed class AttendanceCorrectionConfiguration : IEntityTypeConfiguration<AttendanceCorrection>
{
    public void Configure(EntityTypeBuilder<AttendanceCorrection> builder)
    {
        builder.ToTable("AttendanceCorrections");
        builder.HasKey(c => c.CorrectionId);
        builder.Property(c => c.CorrectionId).ValueGeneratedNever();
        builder.Property(c => c.Reason).HasMaxLength(1000).IsRequired();
        builder.Property(c => c.ApproverRemarks).HasMaxLength(500);
        builder.HasOne(c => c.Employee).WithMany().HasForeignKey(c => c.EmployeeId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class AttendanceSummaryConfiguration : IEntityTypeConfiguration<AttendanceSummary>
{
    public void Configure(EntityTypeBuilder<AttendanceSummary> builder)
    {
        builder.ToTable("AttendanceSummaries");
        builder.HasKey(s => s.SummaryId);
        builder.Property(s => s.SummaryId).ValueGeneratedNever();
        builder.Property(s => s.PresentDays).HasPrecision(5, 2);
        builder.Property(s => s.HalfDays).HasPrecision(5, 2);
        builder.Property(s => s.AbsentDays).HasPrecision(5, 2);
        builder.Property(s => s.PaidLeaveDays).HasPrecision(5, 2);
        builder.Property(s => s.UnpaidLeaveDays).HasPrecision(5, 2);
        builder.Property(s => s.HolidayDays).HasPrecision(5, 2);
        builder.Property(s => s.WeeklyOffDays).HasPrecision(5, 2);
        builder.Property(s => s.PayableDays).HasPrecision(5, 2);
        builder.Property(s => s.TotalOvertimeHours).HasPrecision(7, 2);
        builder.HasOne(s => s.Employee).WithMany().HasForeignKey(s => s.EmployeeId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(s => new { s.EmployeeId, s.Year, s.Month }).IsUnique().HasDatabaseName("UX_AttendanceSummaries_Emp_YM");
    }
}

public sealed class OvertimeRecordConfiguration : IEntityTypeConfiguration<OvertimeRecord>
{
    public void Configure(EntityTypeBuilder<OvertimeRecord> builder)
    {
        builder.ToTable("OvertimeRecords");
        builder.HasKey(o => o.OvertimeId);
        builder.Property(o => o.OvertimeId).ValueGeneratedNever();
        builder.Property(o => o.Hours).HasPrecision(6, 2);
        builder.Property(o => o.RateMultiplier).HasPrecision(5, 2);
        builder.Property(o => o.CalculatedAmount).HasPrecision(18, 2);
        builder.Property(o => o.Remarks).HasMaxLength(500);
        builder.HasOne(o => o.Employee).WithMany().HasForeignKey(o => o.EmployeeId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(o => new { o.EmployeeId, o.OvertimeDate }).HasDatabaseName("IX_OvertimeRecords_Emp_Date");
    }
}
