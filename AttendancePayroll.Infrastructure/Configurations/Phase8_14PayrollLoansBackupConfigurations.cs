using AttendancePayroll.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AttendancePayroll.Infrastructure.Configurations;

public sealed class SalaryComponentConfiguration : IEntityTypeConfiguration<SalaryComponent>
{
    public void Configure(EntityTypeBuilder<SalaryComponent> builder)
    {
        builder.ToTable("SalaryComponents");
        builder.HasKey(c => c.ComponentId);
        builder.Property(c => c.ComponentId).ValueGeneratedNever();
        builder.Property(c => c.Code).HasMaxLength(30).IsRequired();
        builder.Property(c => c.Name).HasMaxLength(120).IsRequired();
        builder.Property(c => c.DefaultValue).HasPrecision(18, 2);
        builder.Property(c => c.FormulaExpression).HasMaxLength(300);
        builder.HasIndex(c => c.Code).IsUnique().HasDatabaseName("UX_SalaryComponents_Code");
    }
}

public sealed class SalaryStructureConfiguration : IEntityTypeConfiguration<SalaryStructure>
{
    public void Configure(EntityTypeBuilder<SalaryStructure> builder)
    {
        builder.ToTable("SalaryStructures");
        builder.HasKey(s => s.StructureId);
        builder.Property(s => s.StructureId).ValueGeneratedNever();
        builder.Property(s => s.StructureName).HasMaxLength(150).IsRequired();
        builder.Property(s => s.Grade).HasMaxLength(40);
        builder.Property(s => s.Description).HasMaxLength(500);
        builder.HasOne(s => s.Company).WithMany().HasForeignKey(s => s.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class SalaryStructureItemConfiguration : IEntityTypeConfiguration<SalaryStructureItem>
{
    public void Configure(EntityTypeBuilder<SalaryStructureItem> builder)
    {
        builder.ToTable("SalaryStructureItems");
        builder.HasKey(i => i.ItemId);
        builder.Property(i => i.ItemId).ValueGeneratedNever();
        builder.Property(i => i.Value).HasPrecision(18, 2);
        builder.HasOne(i => i.Structure).WithMany(s => s.Items).HasForeignKey(i => i.StructureId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(i => i.Component).WithMany().HasForeignKey(i => i.ComponentId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class EmployeeSalaryAssignmentConfiguration : IEntityTypeConfiguration<EmployeeSalaryAssignment>
{
    public void Configure(EntityTypeBuilder<EmployeeSalaryAssignment> builder)
    {
        builder.ToTable("EmployeeSalaryAssignments");
        builder.HasKey(a => a.AssignmentId);
        builder.Property(a => a.AssignmentId).ValueGeneratedNever();
        builder.Property(a => a.SalaryGrade).HasMaxLength(40);
        builder.Property(a => a.StateForPt).HasMaxLength(80);
        builder.Property(a => a.BasicSalary).HasPrecision(18, 2);
        builder.Property(a => a.HraAmount).HasPrecision(18, 2);
        builder.Property(a => a.ConveyanceAmount).HasPrecision(18, 2);
        builder.Property(a => a.MedicalAllowance).HasPrecision(18, 2);
        builder.Property(a => a.SpecialAllowance).HasPrecision(18, 2);
        builder.Property(a => a.OtherAllowances).HasPrecision(18, 2);
        builder.Property(a => a.MonthlyCtc).HasPrecision(18, 2);
        builder.Property(a => a.MonthlyGross).HasPrecision(18, 2);
        builder.HasOne(a => a.Employee).WithMany().HasForeignKey(a => a.EmployeeId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(a => a.Structure).WithMany().HasForeignKey(a => a.StructureId).OnDelete(DeleteBehavior.SetNull);
        builder.HasIndex(a => new { a.EmployeeId, a.EffectiveFrom }).HasDatabaseName("IX_EmpSalary_Emp_From");
    }
}

public sealed class StatutoryConfigurationEntityConfiguration : IEntityTypeConfiguration<StatutoryConfiguration>
{
    public void Configure(EntityTypeBuilder<StatutoryConfiguration> builder)
    {
        builder.ToTable("StatutoryConfigurations");
        builder.HasKey(s => s.ConfigId);
        builder.Property(s => s.ConfigId).ValueGeneratedNever();
        builder.Property(s => s.ConfigType).HasMaxLength(30).IsRequired();
        builder.Property(s => s.StateCode).HasMaxLength(80).IsRequired();
        builder.Property(s => s.VersionLabel).HasMaxLength(40).IsRequired();
        builder.Property(s => s.EmployeeRatePercent).HasPrecision(6, 3);
        builder.Property(s => s.EmployerRatePercent).HasPrecision(6, 3);
        builder.Property(s => s.WageCeiling).HasPrecision(18, 2);
        builder.Property(s => s.Notes).HasMaxLength(1000);
        builder.HasIndex(s => new { s.ConfigType, s.StateCode, s.EffectiveFrom }).HasDatabaseName("IX_Statutory_Type_State_From");
    }
}

public sealed class PayrollPeriodConfiguration : IEntityTypeConfiguration<PayrollPeriod>
{
    public void Configure(EntityTypeBuilder<PayrollPeriod> builder)
    {
        builder.ToTable("PayrollPeriods");
        builder.HasKey(p => p.PeriodId);
        builder.Property(p => p.PeriodId).ValueGeneratedNever();
        builder.HasOne(p => p.Company).WithMany().HasForeignKey(p => p.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(p => new { p.CompanyId, p.Year, p.Month }).IsUnique().HasDatabaseName("UX_PayrollPeriods_Comp_YM");
    }
}

public sealed class PayrollRunConfiguration : IEntityTypeConfiguration<PayrollRun>
{
    public void Configure(EntityTypeBuilder<PayrollRun> builder)
    {
        builder.ToTable("PayrollRuns");
        builder.HasKey(r => r.PayrollRunId);
        builder.Property(r => r.PayrollRunId).ValueGeneratedNever();
        builder.Property(r => r.TotalGross).HasPrecision(18, 2);
        builder.Property(r => r.TotalDeductions).HasPrecision(18, 2);
        builder.Property(r => r.TotalNetPay).HasPrecision(18, 2);
        builder.Property(r => r.ReopenReason).HasMaxLength(500);
        builder.Property(r => r.RowVersion).IsRowVersion().IsConcurrencyToken();
        builder.HasOne(r => r.Company).WithMany().HasForeignKey(r => r.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(r => r.Branch).WithMany().HasForeignKey(r => r.BranchId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(r => new { r.CompanyId, r.Year, r.Month }).HasDatabaseName("IX_PayrollRuns_Comp_YM");
    }
}

public sealed class PayrollDetailConfiguration : IEntityTypeConfiguration<PayrollDetail>
{
    public void Configure(EntityTypeBuilder<PayrollDetail> builder)
    {
        builder.ToTable("PayrollDetails");
        builder.HasKey(d => d.PayrollDetailId);
        builder.Property(d => d.PayrollDetailId).ValueGeneratedNever();
        builder.Property(d => d.WorkingDays).HasPrecision(5, 2);
        builder.Property(d => d.PayableDays).HasPrecision(5, 2);
        builder.Property(d => d.UnpaidDays).HasPrecision(5, 2);
        builder.Property(d => d.OvertimeHours).HasPrecision(6, 2);
        builder.Property(d => d.OvertimeAmount).HasPrecision(18, 2);
        builder.Property(d => d.BonusAmount).HasPrecision(18, 2);
        builder.Property(d => d.ArrearsAmount).HasPrecision(18, 2);
        builder.Property(d => d.GrossEarnings).HasPrecision(18, 2);
        builder.Property(d => d.PfEmployee).HasPrecision(18, 2);
        builder.Property(d => d.PfEmployer).HasPrecision(18, 2);
        builder.Property(d => d.EsiEmployee).HasPrecision(18, 2);
        builder.Property(d => d.EsiEmployer).HasPrecision(18, 2);
        builder.Property(d => d.ProfessionalTax).HasPrecision(18, 2);
        builder.Property(d => d.TdsAmount).HasPrecision(18, 2);
        builder.Property(d => d.LoanDeduction).HasPrecision(18, 2);
        builder.Property(d => d.UnpaidLeaveDeduction).HasPrecision(18, 2);
        builder.Property(d => d.OtherDeductions).HasPrecision(18, 2);
        builder.Property(d => d.TotalDeductions).HasPrecision(18, 2);
        builder.Property(d => d.NetSalary).HasPrecision(18, 2);
        builder.HasOne(d => d.PayrollRun).WithMany(r => r.Details).HasForeignKey(d => d.PayrollRunId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(d => d.Employee).WithMany().HasForeignKey(d => d.EmployeeId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class PayrollEarningConfiguration : IEntityTypeConfiguration<PayrollEarning>
{
    public void Configure(EntityTypeBuilder<PayrollEarning> builder)
    {
        builder.ToTable("PayrollEarnings");
        builder.HasKey(e => e.PayrollEarningId);
        builder.Property(e => e.PayrollEarningId).ValueGeneratedNever();
        builder.Property(e => e.ComponentCode).HasMaxLength(30).IsRequired();
        builder.Property(e => e.ComponentName).HasMaxLength(120).IsRequired();
        builder.Property(e => e.Amount).HasPrecision(18, 2);
        builder.HasOne(e => e.PayrollDetail).WithMany(d => d.Earnings).HasForeignKey(e => e.PayrollDetailId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class PayrollDeductionConfiguration : IEntityTypeConfiguration<PayrollDeduction>
{
    public void Configure(EntityTypeBuilder<PayrollDeduction> builder)
    {
        builder.ToTable("PayrollDeductions");
        builder.HasKey(d => d.PayrollDeductionId);
        builder.Property(d => d.PayrollDeductionId).ValueGeneratedNever();
        builder.Property(d => d.ComponentCode).HasMaxLength(30).IsRequired();
        builder.Property(d => d.ComponentName).HasMaxLength(120).IsRequired();
        builder.Property(d => d.Amount).HasPrecision(18, 2);
        builder.HasOne(d => d.PayrollDetail).WithMany(pd => pd.Deductions).HasForeignKey(d => d.PayrollDetailId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class PayslipConfiguration : IEntityTypeConfiguration<Payslip>
{
    public void Configure(EntityTypeBuilder<Payslip> builder)
    {
        builder.ToTable("Payslips");
        builder.HasKey(p => p.PayslipId);
        builder.Property(p => p.PayslipId).ValueGeneratedNever();
        builder.Property(p => p.PayslipNumber).HasMaxLength(60).IsRequired();
        builder.Property(p => p.GrossSalary).HasPrecision(18, 2);
        builder.Property(p => p.TotalDeductions).HasPrecision(18, 2);
        builder.Property(p => p.NetSalary).HasPrecision(18, 2);
        builder.Property(p => p.AmountInWords).HasMaxLength(500).IsRequired();
        builder.HasOne(p => p.PayrollDetail).WithMany().HasForeignKey(p => p.PayrollDetailId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(p => p.Employee).WithMany().HasForeignKey(p => p.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(p => p.PayslipNumber).IsUnique().HasDatabaseName("UX_Payslips_Number");
    }
}

public sealed class EmployeeLoanConfiguration : IEntityTypeConfiguration<EmployeeLoan>
{
    public void Configure(EntityTypeBuilder<EmployeeLoan> builder)
    {
        builder.ToTable("EmployeeLoans");
        builder.HasKey(l => l.LoanId);
        builder.Property(l => l.LoanId).ValueGeneratedNever();
        builder.Property(l => l.PrincipalAmount).HasPrecision(18, 2);
        builder.Property(l => l.AnnualInterestRatePercent).HasPrecision(6, 2);
        builder.Property(l => l.MonthlyEmi).HasPrecision(18, 2);
        builder.Property(l => l.TotalPayable).HasPrecision(18, 2);
        builder.Property(l => l.OutstandingBalance).HasPrecision(18, 2);
        builder.Property(l => l.Remarks).HasMaxLength(500);
        builder.HasOne(l => l.Employee).WithMany().HasForeignKey(l => l.EmployeeId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class LoanTransactionConfiguration : IEntityTypeConfiguration<LoanTransaction>
{
    public void Configure(EntityTypeBuilder<LoanTransaction> builder)
    {
        builder.ToTable("LoanTransactions");
        builder.HasKey(t => t.LoanTransactionId);
        builder.Property(t => t.LoanTransactionId).ValueGeneratedNever();
        builder.Property(t => t.TransactionType).HasMaxLength(50).IsRequired();
        builder.Property(t => t.Amount).HasPrecision(18, 2);
        builder.Property(t => t.BalanceAfter).HasPrecision(18, 2);
        builder.Property(t => t.Remarks).HasMaxLength(500);
        builder.HasOne(t => t.Loan).WithMany(l => l.Transactions).HasForeignKey(t => t.LoanId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.ToTable("Notifications");
        builder.HasKey(n => n.NotificationId);
        builder.Property(n => n.NotificationId).ValueGeneratedNever();
        builder.Property(n => n.Title).HasMaxLength(200).IsRequired();
        builder.Property(n => n.Message).HasMaxLength(1500).IsRequired();
        builder.HasIndex(n => new { n.TargetUserId, n.IsRead, n.CreatedAtUtc }).HasDatabaseName("IX_Notifications_User_Read");
    }
}

public sealed class BackupHistoryConfiguration : IEntityTypeConfiguration<BackupHistory>
{
    public void Configure(EntityTypeBuilder<BackupHistory> builder)
    {
        builder.ToTable("BackupHistory");
        builder.HasKey(b => b.BackupId);
        builder.Property(b => b.BackupId).ValueGeneratedNever();
        builder.Property(b => b.DatabaseName).HasMaxLength(128).IsRequired();
        builder.Property(b => b.BackupFilePath).HasMaxLength(500).IsRequired();
        builder.Property(b => b.Remarks).HasMaxLength(1000);
        builder.HasIndex(b => b.CreatedAtUtc).HasDatabaseName("IX_BackupHistory_Created");
    }
}
