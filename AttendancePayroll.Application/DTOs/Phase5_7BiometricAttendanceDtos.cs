using AttendancePayroll.Domain.Enums;

namespace AttendancePayroll.Application.DTOs;

// Phase 5: Biometric
public sealed record BiometricDeviceDto(
    Guid DeviceId, string DeviceName, string Manufacturer, string Model, string SerialNumber,
    string IpAddress, int Port, BiometricConnectionType ConnectionType, Guid BranchId, string BranchName,
    string? Location, BiometricDeviceStatus Status, DateTime? LastSyncAtUtc, int SyncIntervalMinutes, bool IsEnabled);

public sealed record SaveBiometricDeviceRequestDto(
    Guid? DeviceId, string DeviceName, string Manufacturer, string Model, string SerialNumber,
    string IpAddress, int Port, BiometricConnectionType ConnectionType, string? CredentialPlaintext,
    Guid BranchId, string? Location, int SyncIntervalMinutes, bool IsEnabled);

public sealed record BiometricDeviceInfoDto(
    string Manufacturer, string Model, string SerialNumber, string FirmwareVersion,
    int UserCount, int LogCapacity, bool IsSimulated, string Notes);

public sealed record BiometricRawEventDto(
    string DeviceUserId, DateTime PunchTimeUtc, string VerifyMode, string? RawDirection);

public sealed record BiometricDeviceUserDto(
    string DeviceUserId, string? UserName, Guid? MappedEmployeeId, string? MappedEmployeeName);

public sealed record BiometricSyncResultDto(
    Guid SyncLogId, Guid DeviceId, string DeviceName, bool Succeeded, int EventsFetched,
    int EventsProcessed, int DuplicatesSkipped, int UnmappedUsersCount, string? ErrorMessage, DateTime CompletedAtUtc);

// Phase 6 & 7: Attendance & Overtime
public sealed record AttendanceRecordDto(
    Guid AttendanceRecordId, Guid EmployeeId, string EmployeeCode, string EmployeeName,
    DateTime AttendanceDate, string ShiftName, DateTime? FirstInUtc, DateTime? LastOutUtc,
    int PunchCount, decimal TotalWorkedHours, decimal BreakHours, decimal NetWorkedHours,
    int LateMinutes, int EarlyDepartureMinutes, decimal OvertimeHours,
    AttendanceStatus Status, bool IsMissingPunch, bool IsCurrentlyInWorkplace, string? Remarks);

public sealed record ManualPunchRequestDto(
    Guid EmployeeId, DateTime PunchTimeUtc, string? DirectionHint, string? Remarks);

public sealed record AttendanceCorrectionDto(
    Guid CorrectionId, Guid EmployeeId, string EmployeeName, DateTime AttendanceDate,
    DateTime? RequestedInUtc, DateTime? RequestedOutUtc, AttendanceStatus? RequestedStatus,
    string Reason, ApprovalStatus ApprovalStatus, string? ApproverRemarks, DateTime RequestedAtUtc);

public sealed record AttendanceSummaryDto(
    Guid EmployeeId, string EmployeeCode, string EmployeeName, int Year, int Month,
    int TotalDaysInMonth, decimal PresentDays, decimal HalfDays, decimal AbsentDays,
    decimal PaidLeaveDays, decimal UnpaidLeaveDays, decimal HolidayDays, decimal WeeklyOffDays,
    decimal PayableDays, decimal TotalOvertimeHours, int LateCount, int MissingPunchCount);

public sealed record OvertimeRecordDto(
    Guid OvertimeId, Guid EmployeeId, string EmployeeCode, string EmployeeName,
    DateTime OvertimeDate, OvertimeType OvertimeType, decimal Hours, decimal RateMultiplier,
    decimal CalculatedAmount, ApprovalStatus ApprovalStatus, string? Remarks);

public sealed record SelfPunchStatusDto(
    bool IsLinkedToEmployee,
    Guid? EmployeeId,
    string? EmployeeCode,
    string? EmployeeName,
    DateTime? FirstInUtc,
    DateTime? LastOutUtc,
    int PunchCount,
    decimal NetWorkedHours,
    string TodayStatus,
    bool IsCurrentlyInWorkplace);
