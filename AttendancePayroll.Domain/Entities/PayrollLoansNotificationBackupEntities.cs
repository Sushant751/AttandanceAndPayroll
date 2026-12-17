using AttendancePayroll.Domain.Enums;

namespace AttendancePayroll.Domain.Entities;

public class SalaryComponent
{
    public Guid ComponentId { get; set; }
    public string Code { get; set; } = string.Empty; // BASIC, HRA, CONV, MED, SPECIAL, OT, PF, ESI, PT, TDS, LOAN, LWP
    public string Name { get; set; } = string.Empty;
    public SalaryComponentType ComponentType { get; set; } = SalaryComponentType.Earning;
    public SalaryCalculationMethod CalculationMethod { get; set; } = SalaryCalculationMethod.FixedAmount;
    public decimal DefaultValue { get; set; }
    public string? FormulaExpression { get; set; }
    public bool IsTaxable { get; set; } = true;
    public bool IsStatutory { get; set; }
    public DateTime EffectiveDate { get; set; }
    public bool IsActive { get; set; } = true;
}

public class SalaryStructure
{
    public Guid StructureId { get; set; }
    public Guid CompanyId { get; set; }
    public string StructureName { get; set; } = string.Empty;
    public string? Grade { get; set; }
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; }

    public Company Company { get; set; } = null!;
    public ICollection<SalaryStructureItem> Items { get; set; } = new List<SalaryStructureItem>();
}

public class SalaryStructureItem
{
    public Guid ItemId { get; set; }
    public Guid StructureId { get; set; }
    public Guid ComponentId { get; set; }
    public SalaryCalculationMethod CalculationMethod { get; set; }
    public decimal Value { get; set; }

    public SalaryStructure Structure { get; set; } = null!;
    public SalaryComponent Component { get; set; } = null!;
}

public class EmployeeSalaryAssignment
{
    public Guid AssignmentId { get; set; }
    public Guid EmployeeId { get; set; }
    public Guid? StructureId { get; set; }
    public string? SalaryGrade { get; set; }
    public DateTime EffectiveFrom { get; set; }
    public DateTime? EffectiveTo { get; set; }
    public decimal BasicSalary { get; set; }
    public decimal HraAmount { get; set; }
    public decimal ConveyanceAmount { get; set; }
    public decimal MedicalAllowance { get; set; }
    public decimal SpecialAllowance { get; set; }
    public decimal OtherAllowances { get; set; }
    public decimal MonthlyCtc { get; set; }
    public decimal MonthlyGross { get; set; }
    public bool IsPfApplicable { get; set; } = true;
    public bool IsEsiApplicable { get; set; } = true;
    public bool IsPtApplicable { get; set; } = true;
    public string? StateForPt { get; set; } = "Maharashtra";
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; }
    public Guid? CreatedBy { get; set; }

    public Employee Employee { get; set; } = null!;
    public SalaryStructure? Structure { get; set; }
}

/// <summary>
/// Versioned, effective-date-based statutory payroll configuration (EPF, ESI, state PT slabs, TDS slabs).
/// Never hardcoded in calculation logic; administrators update rates and effective dates here.
/// </summary>
public class StatutoryConfiguration
{
    public Guid ConfigId { get; set; }
    public string ConfigType { get; set; } = string.Empty; // EPF, ESI, PT, TDS
    public string StateCode { get; set; } = "ALL"; // ALL or state name for PT
    public string VersionLabel { get; set; } = "v1";
    public DateTime EffectiveFrom { get; set; }
    public DateTime? EffectiveTo { get; set; }
    public decimal EmployeeRatePercent { get; set; }
    public decimal EmployerRatePercent { get; set; }
    public decimal WageCeiling { get; set; }
    public string SlabsJson { get; set; } = "[]"; // JSON array of { MinGross, MaxGross, FixedTax, RatePercent }
    public string? Notes { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; }
    public Guid? CreatedBy { get; set; }
}

public class PayrollPeriod
{
    public Guid PeriodId { get; set; }
    public Guid CompanyId { get; set; }
    public int Year { get; set; }
    public int Month { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public bool IsLocked { get; set; }
    public DateTime? LockedAtUtc { get; set; }
    public Guid? LockedBy { get; set; }

    public Company Company { get; set; } = null!;
}

public class PayrollRun
{
    public Guid PayrollRunId { get; set; }
    public Guid CompanyId { get; set; }
    public Guid? BranchId { get; set; }
    public int Year { get; set; }
    public int Month { get; set; }
    public PayrollRunStatus Status { get; set; } = PayrollRunStatus.Draft;
    public int TotalEmployees { get; set; }
    public decimal TotalGross { get; set; }
    public decimal TotalDeductions { get; set; }
    public decimal TotalNetPay { get; set; }
    public DateTime ProcessedAtUtc { get; set; }
    public Guid? ProcessedBy { get; set; }
    public DateTime? ApprovedAtUtc { get; set; }
    public Guid? ApprovedBy { get; set; }
    public DateTime? LockedAtUtc { get; set; }
    public Guid? LockedBy { get; set; }
    public string? ReopenReason { get; set; }
    public byte[] RowVersion { get; set; } = [];

    public Company Company { get; set; } = null!;
    public Branch? Branch { get; set; }
    public ICollection<PayrollDetail> Details { get; set; } = new List<PayrollDetail>();
}

public class PayrollDetail
{
    public Guid PayrollDetailId { get; set; }
    public Guid PayrollRunId { get; set; }
    public Guid EmployeeId { get; set; }
    public decimal WorkingDays { get; set; }
    public decimal PayableDays { get; set; }
    public decimal UnpaidDays { get; set; }
    public decimal OvertimeHours { get; set; }
    public decimal OvertimeAmount { get; set; }
    public decimal BonusAmount { get; set; }
    public decimal ArrearsAmount { get; set; }
    public decimal GrossEarnings { get; set; }
    public decimal PfEmployee { get; set; }
    public decimal PfEmployer { get; set; }
    public decimal EsiEmployee { get; set; }
    public decimal EsiEmployer { get; set; }
    public decimal ProfessionalTax { get; set; }
    public decimal TdsAmount { get; set; }
    public decimal LoanDeduction { get; set; }
    public decimal UnpaidLeaveDeduction { get; set; }
    public decimal OtherDeductions { get; set; }
    public decimal TotalDeductions { get; set; }
    public decimal NetSalary { get; set; }

    public PayrollRun PayrollRun { get; set; } = null!;
    public Employee Employee { get; set; } = null!;
    public ICollection<PayrollEarning> Earnings { get; set; } = new List<PayrollEarning>();
    public ICollection<PayrollDeduction> Deductions { get; set; } = new List<PayrollDeduction>();
}

public class PayrollEarning
{
    public Guid PayrollEarningId { get; set; }
    public Guid PayrollDetailId { get; set; }
    public string ComponentCode { get; set; } = string.Empty;
    public string ComponentName { get; set; } = string.Empty;
    public decimal Amount { get; set; }

    public PayrollDetail PayrollDetail { get; set; } = null!;
}

public class PayrollDeduction
{
    public Guid PayrollDeductionId { get; set; }
    public Guid PayrollDetailId { get; set; }
    public string ComponentCode { get; set; } = string.Empty;
    public string ComponentName { get; set; } = string.Empty;
    public decimal Amount { get; set; }

    public PayrollDetail PayrollDetail { get; set; } = null!;
}

public class Payslip
{
    public Guid PayslipId { get; set; }
    public Guid PayrollDetailId { get; set; }
    public Guid EmployeeId { get; set; }
    public int Year { get; set; }
    public int Month { get; set; }
    public string PayslipNumber { get; set; } = string.Empty;
    public decimal GrossSalary { get; set; }
    public decimal TotalDeductions { get; set; }
    public decimal NetSalary { get; set; }
    public string AmountInWords { get; set; } = string.Empty;
    public DateTime GeneratedAtUtc { get; set; }
    public Guid? GeneratedBy { get; set; }

    public PayrollDetail PayrollDetail { get; set; } = null!;
    public Employee Employee { get; set; } = null!;
}

public class EmployeeLoan
{
    public Guid LoanId { get; set; }
    public Guid EmployeeId { get; set; }
    public LoanType LoanType { get; set; } = LoanType.PersonalLoan;
    public decimal PrincipalAmount { get; set; }
    public decimal AnnualInterestRatePercent { get; set; }
    public int TenureMonths { get; set; }
    public decimal MonthlyEmi { get; set; }
    public decimal TotalPayable { get; set; }
    public decimal OutstandingBalance { get; set; }
    public DateTime ApplicationDate { get; set; }
    public DateTime? DisbursedDate { get; set; }
    public DateTime? ClosedDate { get; set; }
    public LoanStatus Status { get; set; } = LoanStatus.Pending;
    public Guid? ApprovedBy { get; set; }
    public string? Remarks { get; set; }
    public DateTime CreatedAtUtc { get; set; }

    public Employee Employee { get; set; } = null!;
    public ICollection<LoanTransaction> Transactions { get; set; } = new List<LoanTransaction>();
}

public class LoanTransaction
{
    public Guid LoanTransactionId { get; set; }
    public Guid LoanId { get; set; }
    public string TransactionType { get; set; } = string.Empty; // Disbursement, PayrollEmi, EarlySettlement
    public decimal Amount { get; set; }
    public decimal BalanceAfter { get; set; }
    public Guid? PayrollRunId { get; set; }
    public DateTime TransactionDateUtc { get; set; }
    public string? Remarks { get; set; }

    public EmployeeLoan Loan { get; set; } = null!;
}

public class Notification
{
    public Guid NotificationId { get; set; }
    public Guid? TargetUserId { get; set; }
    public NotificationCategory Category { get; set; } = NotificationCategory.General;
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public bool IsRead { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? ReadAtUtc { get; set; }
}

public class BackupHistory
{
    public Guid BackupId { get; set; }
    public string DatabaseName { get; set; } = string.Empty;
    public string BackupFilePath { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    public BackupStatus Status { get; set; } = BackupStatus.Completed;
    public bool IsVerified { get; set; }
    public string? Remarks { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public Guid? CreatedBy { get; set; }
}
