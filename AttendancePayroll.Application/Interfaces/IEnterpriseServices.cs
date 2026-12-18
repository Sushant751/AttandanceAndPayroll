using AttendancePayroll.Application.DTOs;
using AttendancePayroll.Domain.Entities;
using AttendancePayroll.Domain.Enums;

namespace AttendancePayroll.Application.Interfaces;

// PHASE 2: ORGANIZATION & EMPLOYEE SERVICES
public interface IOrganizationService
{
    Task<IReadOnlyList<CompanyDto>> GetCompaniesAsync(Guid actingUserId, CancellationToken ct = default);
    Task<CompanyDto> SaveCompanyAsync(Guid actingUserId, SaveCompanyRequestDto request, CancellationToken ct = default);
    Task<IReadOnlyList<BranchDto>> GetBranchesAsync(Guid actingUserId, Guid? companyId = null, CancellationToken ct = default);
    Task<BranchDto> SaveBranchAsync(Guid actingUserId, SaveBranchRequestDto request, CancellationToken ct = default);
    Task<IReadOnlyList<DepartmentDto>> GetDepartmentsAsync(Guid actingUserId, Guid? branchId = null, CancellationToken ct = default);
    Task<DepartmentDto> SaveDepartmentAsync(Guid actingUserId, SaveDepartmentRequestDto request, CancellationToken ct = default);
    Task<IReadOnlyList<DesignationDto>> GetDesignationsAsync(Guid actingUserId, Guid? departmentId = null, CancellationToken ct = default);
    Task<DesignationDto> SaveDesignationAsync(Guid actingUserId, SaveDesignationRequestDto request, CancellationToken ct = default);
}

public interface IEmployeeService
{
    Task<PagedResult<EmployeeListItemDto>> GetEmployeesAsync(Guid actingUserId, string? search = null, Guid? branchId = null, Guid? departmentId = null, EmploymentStatus? status = null, int page = 1, int pageSize = 25, CancellationToken ct = default);
    Task<EmployeeProfileDto> GetProfileAsync(Guid actingUserId, Guid employeeId, CancellationToken ct = default);
    Task<EmployeeProfileDto> SaveEmployeeAsync(Guid actingUserId, SaveEmployeeRequestDto request, CancellationToken ct = default);
    Task TransferOrPromoteAsync(Guid actingUserId, EmployeeTransferRequestDto request, bool isPromotion, CancellationToken ct = default);
    Task ChangeStatusAsync(Guid actingUserId, EmployeeStatusChangeRequestDto request, CancellationToken ct = default);
    Task<EmployeeBankAccountDto> AddBankAccountAsync(Guid actingUserId, SaveBankAccountRequestDto request, CancellationToken ct = default);
    Task<EmployeeDocumentDto> UploadDocumentAsync(Guid actingUserId, Guid employeeId, DocumentCategory category, string title, string fileName, byte[] fileBytes, CancellationToken ct = default);
    Task LinkUserAccountAsync(Guid actingUserId, Guid employeeId, Guid userId, CancellationToken ct = default);
    Task DeleteEmployeeAsync(Guid actingUserId, Guid employeeId, CancellationToken ct = default);
}

// PHASE 3 & 4: SHIFTS, HOLIDAYS & LEAVES
public interface IShiftService
{
    Task<IReadOnlyList<ShiftDefinitionDto>> GetShiftsAsync(Guid actingUserId, Guid? companyId = null, CancellationToken ct = default);
    Task<ShiftDefinitionDto> SaveShiftAsync(Guid actingUserId, SaveShiftRequestDto request, CancellationToken ct = default);
    Task<IReadOnlyList<ShiftAssignmentDto>> GetAssignmentsAsync(Guid actingUserId, Guid? employeeId = null, CancellationToken ct = default);
    Task<ShiftAssignmentDto> AssignShiftAsync(Guid actingUserId, AssignShiftRequestDto request, CancellationToken ct = default);
    Task<ShiftDefinition?> ResolveEffectiveShiftAsync(Guid employeeId, DateTime date, CancellationToken ct = default);
}

public interface IHolidayLeaveService
{
    Task<IReadOnlyList<HolidayCalendarDto>> GetCalendarsAsync(Guid actingUserId, int? year = null, CancellationToken ct = default);
    Task<HolidayCalendarDto> CreateCalendarAsync(Guid actingUserId, Guid companyId, Guid? branchId, string name, int year, string weeklyOffDays, CancellationToken ct = default);
    Task<IReadOnlyList<HolidayDto>> GetHolidaysAsync(Guid actingUserId, Guid calendarId, CancellationToken ct = default);
    Task<HolidayDto> AddHolidayAsync(Guid actingUserId, Guid calendarId, string name, DateTime date, HolidayType type, bool isOptional, string? description, CancellationToken ct = default);
    Task<IReadOnlyList<LeaveTypeDto>> GetLeaveTypesAsync(Guid actingUserId, CancellationToken ct = default);
    Task<IReadOnlyList<LeaveBalanceDto>> GetLeaveBalancesAsync(Guid actingUserId, Guid? employeeId = null, int? year = null, CancellationToken ct = default);
    Task AllocateLeaveBalanceAsync(Guid actingUserId, Guid employeeId, Guid leaveTypeId, int year, decimal days, string remarks, CancellationToken ct = default);
    Task<IReadOnlyList<LeaveApplicationDto>> GetLeaveApplicationsAsync(Guid actingUserId, Guid? employeeId = null, ApprovalStatus? status = null, CancellationToken ct = default);
    Task<LeaveApplicationDto> ApplyLeaveAsync(Guid actingUserId, ApplyLeaveRequestDto request, CancellationToken ct = default);
    Task ReviewLeaveAsync(Guid actingUserId, Guid applicationId, bool approve, string? remarks, CancellationToken ct = default);
    Task CancelLeaveAsync(Guid actingUserId, Guid applicationId, string? remarks, CancellationToken ct = default);
}

// PHASE 5: BIOMETRIC DEVICE ADAPTER & MANAGEMENT
public interface IBiometricDevice
{
    string ManufacturerName { get; }
    bool SupportsProtocol(BiometricConnectionType connectionType);
    Task<bool> ConnectAsync(BiometricDevice device, CancellationToken ct = default);
    Task DisconnectAsync(BiometricDevice device, CancellationToken ct = default);
    Task<BiometricDeviceInfoDto> GetDeviceInfoAsync(BiometricDevice device, CancellationToken ct = default);
    Task<IReadOnlyList<BiometricRawEventDto>> GetAttendanceEventsAsync(BiometricDevice device, DateTime? sinceUtc = null, CancellationToken ct = default);
    Task<IReadOnlyList<BiometricDeviceUserDto>> GetDeviceUsersAsync(BiometricDevice device, CancellationToken ct = default);
    Task<BiometricDeviceStatus> GetConnectionStatusAsync(BiometricDevice device, CancellationToken ct = default);
    Task<IReadOnlyList<BiometricRawEventDto>> SyncEventsAsync(BiometricDevice device, DateTime? sinceUtc = null, CancellationToken ct = default);
}

public interface IBiometricService
{
    Task<IReadOnlyList<BiometricDeviceDto>> GetDevicesAsync(Guid actingUserId, CancellationToken ct = default);
    Task<BiometricDeviceDto> SaveDeviceAsync(Guid actingUserId, SaveBiometricDeviceRequestDto request, CancellationToken ct = default);
    Task DeleteDeviceAsync(Guid actingUserId, Guid deviceId, CancellationToken ct = default);
    Task<(bool Connected, BiometricDeviceInfoDto? Info, string Message)> TestConnectionAsync(Guid actingUserId, Guid deviceId, CancellationToken ct = default);
    Task<BiometricSyncResultDto> SyncDeviceAsync(Guid actingUserId, Guid deviceId, CancellationToken ct = default);
    Task<BiometricSyncResultDto> SyncDeviceSystemAsync(Guid deviceId, CancellationToken ct = default);
    Task<IReadOnlyList<BiometricSyncResultDto>> GetSyncLogsAsync(Guid actingUserId, Guid? deviceId = null, int take = 50, CancellationToken ct = default);
    Task<IReadOnlyList<BiometricDeviceUserDto>> GetDeviceUsersAsync(Guid actingUserId, Guid deviceId, CancellationToken ct = default);
    Task MapDeviceUserToEmployeeAsync(Guid actingUserId, Guid deviceId, string deviceUserId, Guid employeeId, CancellationToken ct = default);
}

// PHASE 6 & 7: ATTENDANCE & OVERTIME
public interface IAttendanceService
{
    Task RecordManualPunchAsync(Guid actingUserId, ManualPunchRequestDto request, CancellationToken ct = default);
    Task<AttendanceRecordDto> CalculateDailyAttendanceAsync(Guid employeeId, DateTime attendanceDate, CancellationToken ct = default);
    Task<int> ProcessDateRangeAsync(Guid actingUserId, DateTime fromDate, DateTime toDate, Guid? branchId = null, CancellationToken ct = default);
    Task<IReadOnlyList<AttendanceRecordDto>> GetDailyAttendanceAsync(Guid actingUserId, DateTime fromDate, DateTime toDate, Guid? employeeId = null, Guid? branchId = null, CancellationToken ct = default);
    Task<IReadOnlyList<AttendanceRecordDto>> GetCurrentlyInWorkplaceAsync(Guid actingUserId, DateTime date, CancellationToken ct = default);
    Task<AttendanceSummaryDto> GenerateMonthlySummaryAsync(Guid actingUserId, Guid employeeId, int year, int month, CancellationToken ct = default);
    Task<IReadOnlyList<AttendanceSummaryDto>> GetMonthlySummariesAsync(Guid actingUserId, int year, int month, Guid? branchId = null, CancellationToken ct = default);
    Task<AttendanceCorrectionDto> SubmitCorrectionAsync(Guid actingUserId, Guid employeeId, DateTime date, DateTime? reqInUtc, DateTime? reqOutUtc, AttendanceStatus? reqStatus, string reason, CancellationToken ct = default);
    Task ReviewCorrectionAsync(Guid actingUserId, Guid correctionId, bool approve, string? remarks, CancellationToken ct = default);
    Task<IReadOnlyList<AttendanceCorrectionDto>> GetCorrectionsAsync(Guid actingUserId, ApprovalStatus? status = null, CancellationToken ct = default);
    Task<SelfPunchStatusDto> GetMyTodayAttendanceAsync(Guid actingUserId, CancellationToken ct = default);
    Task<AttendanceRecordDto> RecordMySelfPunchAsync(Guid actingUserId, string direction, string? remarks = null, CancellationToken ct = default);
}

public interface IOvertimeService
{
    Task<IReadOnlyList<OvertimeRecordDto>> GetOvertimeRecordsAsync(Guid actingUserId, DateTime? fromDate = null, DateTime? toDate = null, ApprovalStatus? status = null, CancellationToken ct = default);
    Task ReviewOvertimeAsync(Guid actingUserId, Guid overtimeId, bool approve, string? remarks, CancellationToken ct = default);
}

// PHASE 8 - 11: PAYROLL, STATUTORY, LOANS & PAYSLIPS
public interface IPayrollService
{
    Task<IReadOnlyList<EmployeeSalaryAssignmentDto>> GetSalaryAssignmentsAsync(Guid actingUserId, Guid? employeeId = null, CancellationToken ct = default);
    Task<EmployeeSalaryAssignmentDto> SaveSalaryAssignmentAsync(Guid actingUserId, SaveEmployeeSalaryRequestDto request, CancellationToken ct = default);
    Task<IReadOnlyList<StatutoryConfigDto>> GetStatutoryConfigsAsync(Guid actingUserId, CancellationToken ct = default);
    Task<StatutoryConfigDto> SaveStatutoryConfigAsync(Guid actingUserId, StatutoryConfigDto config, CancellationToken ct = default);
    Task<IReadOnlyList<PayrollRunDto>> GetPayrollRunsAsync(Guid actingUserId, int? year = null, CancellationToken ct = default);
    Task<IReadOnlyList<string>> GetExistingUnlockedPayrollEmployeesAsync(Guid actingUserId, Guid companyId, int year, int month, Guid? employeeId = null, CancellationToken ct = default);
    Task<PayrollRunDto> ProcessMonthlyPayrollAsync(Guid actingUserId, Guid companyId, Guid? branchId, int year, int month, Guid? employeeId = null, bool replaceExistingUnlocked = false, CancellationToken ct = default);
    Task<IReadOnlyList<PayrollDetailDto>> GetPayrollDetailsAsync(Guid actingUserId, Guid payrollRunId, CancellationToken ct = default);
    Task<PayrollDetailDto> UpdatePayrollDetailAsync(Guid actingUserId, UpdatePayrollDetailRequestDto request, CancellationToken ct = default);
    Task ApprovePayrollAsync(Guid actingUserId, Guid payrollRunId, CancellationToken ct = default);
    Task LockPayrollAsync(Guid actingUserId, Guid payrollRunId, CancellationToken ct = default);
    Task ReopenPayrollAsync(Guid actingUserId, Guid payrollRunId, string reason, CancellationToken ct = default);
}

public interface ILoanService
{
    Task<IReadOnlyList<EmployeeLoanDto>> GetLoansAsync(Guid actingUserId, Guid? employeeId = null, CancellationToken ct = default);
    Task<EmployeeLoanDto> CreateLoanAsync(Guid actingUserId, CreateLoanRequestDto request, CancellationToken ct = default);
    Task ApproveAndDisburseLoanAsync(Guid actingUserId, Guid loanId, CancellationToken ct = default);
    Task EarlySettleLoanAsync(Guid actingUserId, Guid loanId, string? remarks, CancellationToken ct = default);
}

public interface IPayslipService
{
    Task<IReadOnlyList<PayslipDto>> GeneratePayslipsForRunAsync(Guid actingUserId, Guid payrollRunId, CancellationToken ct = default);
    Task<PayslipDto> GeneratePayslipForEmployeeAsync(Guid actingUserId, Guid payrollDetailId, CancellationToken ct = default);
    Task<IReadOnlyList<PayslipDto>> GetPayslipsAsync(Guid actingUserId, Guid? employeeId = null, int? year = null, int? month = null, CancellationToken ct = default);
    Task<PayslipDetailViewDto> GetPayslipDetailAsync(Guid actingUserId, Guid payslipId, CancellationToken ct = default);
    Task ExportPayslipPdfAsync(Guid actingUserId, Guid payslipId, string filePath, CancellationToken ct = default);
    Task DeletePayslipAsync(Guid actingUserId, Guid payslipId, string remark, CancellationToken ct = default);
}

// PHASE 12 - 14: REPORTS, NOTIFICATIONS & BACKUP
public interface IReportingService
{
    Task ExportTableToExcelAsync(Guid actingUserId, string sheetName, IReadOnlyList<string> headers, IReadOnlyList<string[]> rows, string filePath, CancellationToken ct = default);
    Task ExportTableToPdfAsync(Guid actingUserId, string reportTitle, string subtitle, IReadOnlyList<string> headers, IReadOnlyList<string[]> rows, string filePath, CancellationToken ct = default);
}

public interface INotificationService
{
    Task CreateAsync(Guid? targetUserId, NotificationCategory category, string title, string message, CancellationToken ct = default);
    Task<IReadOnlyList<NotificationDto>> GetNotificationsAsync(Guid actingUserId, bool unreadOnly = false, int take = 50, CancellationToken ct = default);
    Task MarkAsReadAsync(Guid actingUserId, Guid notificationId, CancellationToken ct = default);
    Task MarkAllAsReadAsync(Guid actingUserId, CancellationToken ct = default);
}

public interface IEmailNotificationChannel
{
    Task SendEmailAsync(string toEmail, string subject, string body, CancellationToken ct = default);
}

public interface ISmsNotificationChannel
{
    Task SendSmsAsync(string phoneNumber, string message, CancellationToken ct = default);
}

public interface IBackupRestoreService
{
    Task<IReadOnlyList<BackupHistoryDto>> GetBackupHistoryAsync(Guid actingUserId, CancellationToken ct = default);
    Task<BackupHistoryDto> CreateBackupAsync(Guid actingUserId, string? targetDirectory = null, string? remarks = null, CancellationToken ct = default);
    Task RestoreBackupAsync(Guid actingUserId, string backupFilePath, bool confirmedExplicitly, CancellationToken ct = default);
}
