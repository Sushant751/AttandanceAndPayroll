using AttendancePayroll.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace AttendancePayroll.Infrastructure.Data;

public class AttendancePayrollDbContext : DbContext
{
    public AttendancePayrollDbContext(DbContextOptions<AttendancePayrollDbContext> options)
        : base(options)
    {
    }

    // Phase 1: Auth, Users, Roles, Permissions, Audit, Settings
    public DbSet<User> Users => Set<User>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<UserRole> UserRoles => Set<UserRole>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<UserPermission> UserPermissions => Set<UserPermission>();
    public DbSet<LoginHistory> LoginHistory => Set<LoginHistory>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<SystemSetting> SystemSettings => Set<SystemSetting>();

    // Phase 2: Organization & Employee Management
    public DbSet<Company> Companies => Set<Company>();
    public DbSet<Branch> Branches => Set<Branch>();
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<Designation> Designations => Set<Designation>();
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<EmployeeBankAccount> EmployeeBankAccounts => Set<EmployeeBankAccount>();
    public DbSet<EmployeeDocument> EmployeeDocuments => Set<EmployeeDocument>();
    public DbSet<EmployeeHistory> EmployeeHistory => Set<EmployeeHistory>();

    // Phase 3 & 4: Shifts, Holidays & Leave Management
    public DbSet<ShiftDefinition> ShiftDefinitions => Set<ShiftDefinition>();
    public DbSet<ShiftAssignment> ShiftAssignments => Set<ShiftAssignment>();
    public DbSet<ShiftRotation> ShiftRotations => Set<ShiftRotation>();
    public DbSet<HolidayCalendar> HolidayCalendars => Set<HolidayCalendar>();
    public DbSet<Holiday> Holidays => Set<Holiday>();
    public DbSet<LeaveType> LeaveTypes => Set<LeaveType>();
    public DbSet<LeavePolicy> LeavePolicies => Set<LeavePolicy>();
    public DbSet<LeaveBalance> LeaveBalances => Set<LeaveBalance>();
    public DbSet<LeaveApplication> LeaveApplications => Set<LeaveApplication>();
    public DbSet<LeaveTransaction> LeaveTransactions => Set<LeaveTransaction>();

    // Phase 5, 6 & 7: Biometric, Attendance & Overtime
    public DbSet<BiometricDevice> BiometricDevices => Set<BiometricDevice>();
    public DbSet<BiometricDeviceUser> BiometricDeviceUsers => Set<BiometricDeviceUser>();
    public DbSet<BiometricAttendanceLog> BiometricAttendanceLogs => Set<BiometricAttendanceLog>();
    public DbSet<BiometricSyncLog> BiometricSyncLogs => Set<BiometricSyncLog>();
    public DbSet<AttendancePolicy> AttendancePolicies => Set<AttendancePolicy>();
    public DbSet<AttendancePunch> AttendancePunches => Set<AttendancePunch>();
    public DbSet<AttendanceRecord> AttendanceRecords => Set<AttendanceRecord>();
    public DbSet<AttendanceCorrection> AttendanceCorrections => Set<AttendanceCorrection>();
    public DbSet<AttendanceSummary> AttendanceSummaries => Set<AttendanceSummary>();
    public DbSet<OvertimeRecord> OvertimeRecords => Set<OvertimeRecord>();

    // Phase 8 - 14: Payroll, Statutory, Loans, Payslips, Notifications & Backup
    public DbSet<SalaryComponent> SalaryComponents => Set<SalaryComponent>();
    public DbSet<SalaryStructure> SalaryStructures => Set<SalaryStructure>();
    public DbSet<SalaryStructureItem> SalaryStructureItems => Set<SalaryStructureItem>();
    public DbSet<EmployeeSalaryAssignment> EmployeeSalaryAssignments => Set<EmployeeSalaryAssignment>();
    public DbSet<StatutoryConfiguration> StatutoryConfigurations => Set<StatutoryConfiguration>();
    public DbSet<PayrollPeriod> PayrollPeriods => Set<PayrollPeriod>();
    public DbSet<PayrollRun> PayrollRuns => Set<PayrollRun>();
    public DbSet<PayrollDetail> PayrollDetails => Set<PayrollDetail>();
    public DbSet<PayrollEarning> PayrollEarnings => Set<PayrollEarning>();
    public DbSet<PayrollDeduction> PayrollDeductions => Set<PayrollDeduction>();
    public DbSet<Payslip> Payslips => Set<Payslip>();
    public DbSet<EmployeeLoan> EmployeeLoans => Set<EmployeeLoan>();
    public DbSet<LoanTransaction> LoanTransactions => Set<LoanTransaction>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<BackupHistory> BackupHistory => Set<BackupHistory>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AttendancePayrollDbContext).Assembly);

        // SQLite (used in isolated unit/integration tests) does not auto-generate SQL Server rowversion columns.
        if (!Database.IsSqlServer())
        {
            modelBuilder.Entity<User>().Property(u => u.RowVersion).ValueGeneratedNever().IsRequired(false);
            modelBuilder.Entity<Role>().Property(r => r.RowVersion).ValueGeneratedNever().IsRequired(false);
            modelBuilder.Entity<SystemSetting>().Property(s => s.RowVersion).ValueGeneratedNever().IsRequired(false);
            modelBuilder.Entity<Company>().Property(c => c.RowVersion).ValueGeneratedNever().IsRequired(false);
            modelBuilder.Entity<Branch>().Property(b => b.RowVersion).ValueGeneratedNever().IsRequired(false);
            modelBuilder.Entity<Employee>().Property(e => e.RowVersion).ValueGeneratedNever().IsRequired(false);
            modelBuilder.Entity<LeaveBalance>().Property(l => l.RowVersion).ValueGeneratedNever().IsRequired(false);
            modelBuilder.Entity<PayrollRun>().Property(p => p.RowVersion).ValueGeneratedNever().IsRequired(false);
        }
    }
}
