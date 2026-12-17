using AttendancePayroll.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AttendancePayroll.Infrastructure.Configurations;

public sealed class ShiftDefinitionConfiguration : IEntityTypeConfiguration<ShiftDefinition>
{
    public void Configure(EntityTypeBuilder<ShiftDefinition> builder)
    {
        builder.ToTable("ShiftDefinitions");
        builder.HasKey(s => s.ShiftId);
        builder.Property(s => s.ShiftId).ValueGeneratedNever();
        builder.Property(s => s.ShiftName).HasMaxLength(120).IsRequired();
        builder.Property(s => s.ShiftCode).HasMaxLength(30).IsRequired();
        builder.Property(s => s.TotalWorkingHours).HasPrecision(5, 2);
        builder.Property(s => s.HalfDayHours).HasPrecision(5, 2);
        builder.Property(s => s.WeeklyOffDays).HasMaxLength(100).IsRequired();
        builder.HasOne(s => s.Company).WithMany().HasForeignKey(s => s.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(s => new { s.CompanyId, s.ShiftCode }).IsUnique().HasDatabaseName("UX_ShiftDefinitions_Company_Code");
    }
}

public sealed class ShiftAssignmentConfiguration : IEntityTypeConfiguration<ShiftAssignment>
{
    public void Configure(EntityTypeBuilder<ShiftAssignment> builder)
    {
        builder.ToTable("ShiftAssignments");
        builder.HasKey(a => a.ShiftAssignmentId);
        builder.Property(a => a.ShiftAssignmentId).ValueGeneratedNever();
        builder.Property(a => a.Remarks).HasMaxLength(500);
        builder.HasOne(a => a.Shift).WithMany(s => s.Assignments).HasForeignKey(a => a.ShiftId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(a => a.Employee).WithMany().HasForeignKey(a => a.EmployeeId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(a => a.Department).WithMany().HasForeignKey(a => a.DepartmentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(a => a.Branch).WithMany().HasForeignKey(a => a.BranchId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(a => new { a.EmployeeId, a.EffectiveFrom }).HasDatabaseName("IX_ShiftAssignments_Emp_From");
    }
}

public sealed class ShiftRotationConfiguration : IEntityTypeConfiguration<ShiftRotation>
{
    public void Configure(EntityTypeBuilder<ShiftRotation> builder)
    {
        builder.ToTable("ShiftRotations");
        builder.HasKey(r => r.ShiftRotationId);
        builder.Property(r => r.ShiftRotationId).ValueGeneratedNever();
        builder.Property(r => r.RotationName).HasMaxLength(150).IsRequired();
        builder.HasOne(r => r.Company).WithMany().HasForeignKey(r => r.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class HolidayCalendarConfiguration : IEntityTypeConfiguration<HolidayCalendar>
{
    public void Configure(EntityTypeBuilder<HolidayCalendar> builder)
    {
        builder.ToTable("HolidayCalendars");
        builder.HasKey(c => c.HolidayCalendarId);
        builder.Property(c => c.HolidayCalendarId).ValueGeneratedNever();
        builder.Property(c => c.CalendarName).HasMaxLength(150).IsRequired();
        builder.Property(c => c.WeeklyOffDays).HasMaxLength(100).IsRequired();
        builder.HasOne(c => c.Company).WithMany().HasForeignKey(c => c.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(c => c.Branch).WithMany().HasForeignKey(c => c.BranchId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class HolidayConfiguration : IEntityTypeConfiguration<Holiday>
{
    public void Configure(EntityTypeBuilder<Holiday> builder)
    {
        builder.ToTable("Holidays");
        builder.HasKey(h => h.HolidayId);
        builder.Property(h => h.HolidayId).ValueGeneratedNever();
        builder.Property(h => h.Name).HasMaxLength(150).IsRequired();
        builder.Property(h => h.Description).HasMaxLength(500);
        builder.HasOne(h => h.HolidayCalendar).WithMany(c => c.Holidays).HasForeignKey(h => h.HolidayCalendarId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(h => new { h.HolidayCalendarId, h.HolidayDate }).HasDatabaseName("IX_Holidays_Cal_Date");
    }
}

public sealed class LeaveTypeConfiguration : IEntityTypeConfiguration<LeaveType>
{
    public void Configure(EntityTypeBuilder<LeaveType> builder)
    {
        builder.ToTable("LeaveTypes");
        builder.HasKey(l => l.LeaveTypeId);
        builder.Property(l => l.LeaveTypeId).ValueGeneratedNever();
        builder.Property(l => l.Code).HasMaxLength(20).IsRequired();
        builder.Property(l => l.Name).HasMaxLength(100).IsRequired();
        builder.HasIndex(l => l.Code).IsUnique().HasDatabaseName("UX_LeaveTypes_Code");
    }
}

public sealed class LeavePolicyConfiguration : IEntityTypeConfiguration<LeavePolicy>
{
    public void Configure(EntityTypeBuilder<LeavePolicy> builder)
    {
        builder.ToTable("LeavePolicies");
        builder.HasKey(p => p.LeavePolicyId);
        builder.Property(p => p.LeavePolicyId).ValueGeneratedNever();
        builder.Property(p => p.AnnualAllocationDays).HasPrecision(6, 2);
        builder.Property(p => p.MonthlyAccrualDays).HasPrecision(6, 2);
        builder.Property(p => p.MaxCarryForwardDays).HasPrecision(6, 2);
        builder.Property(p => p.MaxEncashmentDays).HasPrecision(6, 2);
        builder.HasOne(p => p.Company).WithMany().HasForeignKey(p => p.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(p => p.LeaveType).WithMany().HasForeignKey(p => p.LeaveTypeId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class LeaveBalanceConfiguration : IEntityTypeConfiguration<LeaveBalance>
{
    public void Configure(EntityTypeBuilder<LeaveBalance> builder)
    {
        builder.ToTable("LeaveBalances");
        builder.HasKey(b => b.LeaveBalanceId);
        builder.Property(b => b.LeaveBalanceId).ValueGeneratedNever();
        builder.Property(b => b.OpeningBalance).HasPrecision(6, 2);
        builder.Property(b => b.AccruedDays).HasPrecision(6, 2);
        builder.Property(b => b.UsedDays).HasPrecision(6, 2);
        builder.Property(b => b.EncashedDays).HasPrecision(6, 2);
        builder.Property(b => b.PendingDays).HasPrecision(6, 2);
        builder.Property(b => b.RowVersion).IsRowVersion().IsConcurrencyToken();
        builder.Ignore(b => b.AvailableDays);
        builder.HasOne(b => b.Employee).WithMany().HasForeignKey(b => b.EmployeeId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(b => b.LeaveType).WithMany().HasForeignKey(b => b.LeaveTypeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(b => new { b.EmployeeId, b.LeaveTypeId, b.Year }).IsUnique().HasDatabaseName("UX_LeaveBalances_Emp_Type_Year");
    }
}

public sealed class LeaveApplicationConfiguration : IEntityTypeConfiguration<LeaveApplication>
{
    public void Configure(EntityTypeBuilder<LeaveApplication> builder)
    {
        builder.ToTable("LeaveApplications");
        builder.HasKey(a => a.LeaveApplicationId);
        builder.Property(a => a.LeaveApplicationId).ValueGeneratedNever();
        builder.Property(a => a.TotalDays).HasPrecision(6, 2);
        builder.Property(a => a.Reason).HasMaxLength(1000).IsRequired();
        builder.Property(a => a.ApproverRemarks).HasMaxLength(500);
        builder.HasOne(a => a.Employee).WithMany().HasForeignKey(a => a.EmployeeId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(a => a.LeaveType).WithMany().HasForeignKey(a => a.LeaveTypeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(a => new { a.EmployeeId, a.FromDate, a.ToDate }).HasDatabaseName("IX_LeaveApplications_Emp_Dates");
    }
}

public sealed class LeaveTransactionConfiguration : IEntityTypeConfiguration<LeaveTransaction>
{
    public void Configure(EntityTypeBuilder<LeaveTransaction> builder)
    {
        builder.ToTable("LeaveTransactions");
        builder.HasKey(t => t.LeaveTransactionId);
        builder.Property(t => t.LeaveTransactionId).ValueGeneratedNever();
        builder.Property(t => t.TransactionType).HasMaxLength(50).IsRequired();
        builder.Property(t => t.DaysDelta).HasPrecision(6, 2);
        builder.Property(t => t.BalanceAfter).HasPrecision(6, 2);
        builder.Property(t => t.Remarks).HasMaxLength(500);
        builder.HasOne(t => t.Employee).WithMany().HasForeignKey(t => t.EmployeeId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(t => t.LeaveType).WithMany().HasForeignKey(t => t.LeaveTypeId).OnDelete(DeleteBehavior.Restrict);
    }
}
