using AttendancePayroll.Domain.Enums;

namespace AttendancePayroll.Application.DTOs;

// Phase 8 - 11: Payroll, Statutory, Loans & Payslips
public sealed record EmployeeSalaryAssignmentDto(
    Guid AssignmentId, Guid EmployeeId, string EmployeeCode, string EmployeeName, string? SalaryGrade,
    DateTime EffectiveFrom, decimal BasicSalary, decimal HraAmount, decimal ConveyanceAmount,
    decimal MedicalAllowance, decimal SpecialAllowance, decimal OtherAllowances,
    decimal MonthlyGross, decimal MonthlyCtc, bool IsPfApplicable, bool IsEsiApplicable, bool IsPtApplicable, string? StateForPt);

public sealed record SaveEmployeeSalaryRequestDto(
    Guid EmployeeId, string? SalaryGrade, DateTime EffectiveFrom,
    decimal BasicSalary, decimal HraAmount, decimal ConveyanceAmount,
    decimal MedicalAllowance, decimal SpecialAllowance, decimal OtherAllowances,
    bool IsPfApplicable, bool IsEsiApplicable, bool IsPtApplicable, string? StateForPt);

public sealed record StatutoryConfigDto(
    Guid ConfigId, string ConfigType, string StateCode, string VersionLabel,
    DateTime EffectiveFrom, DateTime? EffectiveTo, decimal EmployeeRatePercent,
    decimal EmployerRatePercent, decimal WageCeiling, string SlabsJson, string? Notes, bool IsActive);

public sealed record PayrollRunDto(
    Guid PayrollRunId, Guid CompanyId, string CompanyName, Guid? BranchId, string BranchName,
    int Year, int Month, PayrollRunStatus Status, int TotalEmployees,
    decimal TotalGross, decimal TotalDeductions, decimal TotalNetPay,
    DateTime ProcessedAtUtc, DateTime? ApprovedAtUtc, DateTime? LockedAtUtc);

public sealed record PayrollDetailDto(
    Guid PayrollDetailId, Guid EmployeeId, string EmployeeCode, string EmployeeName,
    string DepartmentName, string DesignationName,
    decimal WorkingDays, decimal PayableDays, decimal UnpaidDays,
    decimal OvertimeHours, decimal OvertimeAmount, decimal BonusAmount, decimal ArrearsAmount,
    decimal GrossEarnings, decimal PfEmployee, decimal PfEmployer, decimal EsiEmployee, decimal EsiEmployer,
    decimal ProfessionalTax, decimal TdsAmount, decimal LoanDeduction, decimal UnpaidLeaveDeduction,
    decimal TotalDeductions, decimal NetSalary);

public sealed record UpdatePayrollDetailRequestDto(
    Guid PayrollDetailId,
    decimal PayableDays,
    decimal BonusAmount,
    decimal ArrearsAmount,
    decimal PfEmployee,
    decimal EsiEmployee,
    decimal ProfessionalTax,
    decimal TdsAmount,
    decimal LoanDeduction,
    string? Remarks);

public sealed record PayslipDto(
    Guid PayslipId, Guid PayrollDetailId, Guid EmployeeId, string EmployeeCode, string EmployeeName,
    int Year, int Month, string PayslipNumber, decimal GrossSalary, decimal TotalDeductions,
    decimal NetSalary, string AmountInWords, DateTime GeneratedAtUtc);

public sealed record PayslipLineItemDto(string Code, string Name, decimal Amount);

public sealed record PayslipDetailViewDto(
    Guid PayslipId, string PayslipNumber, string CompanyName, string CompanyAddress,
    string EmployeeCode, string EmployeeName, string DepartmentName, string DesignationName,
    int Year, int Month, decimal WorkingDays, decimal PayableDays, decimal UnpaidDays, decimal OvertimeHours,
    decimal GrossSalary, decimal TotalDeductions, decimal NetSalary, string AmountInWords, DateTime GeneratedAtUtc,
    IReadOnlyList<PayslipLineItemDto> Earnings, IReadOnlyList<PayslipLineItemDto> Deductions);

public sealed record EmployeeLoanDto(
    Guid LoanId, Guid EmployeeId, string EmployeeCode, string EmployeeName, LoanType LoanType,
    decimal PrincipalAmount, decimal AnnualInterestRatePercent, int TenureMonths,
    decimal MonthlyEmi, decimal TotalPayable, decimal OutstandingBalance,
    DateTime ApplicationDate, DateTime? DisbursedDate, LoanStatus Status, string? Remarks);

public sealed record CreateLoanRequestDto(
    Guid EmployeeId, LoanType LoanType, decimal PrincipalAmount, decimal AnnualInterestRatePercent, int TenureMonths, string? Remarks);

// Phase 12 - 14: Reports, Notifications & Backup
public sealed record NotificationDto(
    Guid NotificationId, NotificationCategory Category, string Title, string Message, bool IsRead, DateTime CreatedAtUtc);

public sealed record BackupHistoryDto(
    Guid BackupId, string DatabaseName, string BackupFilePath, long FileSizeBytes,
    BackupStatus Status, bool IsVerified, string? Remarks, DateTime CreatedAtUtc);
