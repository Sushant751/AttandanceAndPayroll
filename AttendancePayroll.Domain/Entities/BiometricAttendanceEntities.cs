using AttendancePayroll.Domain.Enums;

namespace AttendancePayroll.Domain.Entities;

public class BiometricDevice
{
    public Guid DeviceId { get; set; }
    public string DeviceName { get; set; } = string.Empty;
    public string Manufacturer { get; set; } = "ZKTeco"; // ZKTeco, Hikvision, Simulated
    public string Model { get; set; } = string.Empty;
    public string SerialNumber { get; set; } = string.Empty;
    public string IpAddress { get; set; } = string.Empty;
    public int Port { get; set; } = 4370;
    public BiometricConnectionType ConnectionType { get; set; } = BiometricConnectionType.LanTcpIp;
    public string? CredentialEncrypted { get; set; } // Never exposed in plain logs
    public Guid BranchId { get; set; }
    public string? Location { get; set; }
    public BiometricDeviceStatus Status { get; set; } = BiometricDeviceStatus.Offline;
    public DateTime? LastSyncAtUtc { get; set; }
    public int SyncIntervalMinutes { get; set; } = 5;
    public bool IsEnabled { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? UpdatedAtUtc { get; set; }

    public Branch Branch { get; set; } = null!;
    public ICollection<BiometricDeviceUser> DeviceUsers { get; set; } = new List<BiometricDeviceUser>();
    public ICollection<BiometricSyncLog> SyncLogs { get; set; } = new List<BiometricSyncLog>();
}

public class BiometricDeviceUser
{
    public Guid DeviceUserRecordId { get; set; }
    public Guid DeviceId { get; set; }
    public string DeviceUserId { get; set; } = string.Empty;
    public string? DeviceUserName { get; set; }
    public Guid? MappedEmployeeId { get; set; }
    public DateTime LastSeenAtUtc { get; set; }

    public BiometricDevice Device { get; set; } = null!;
    public Employee? MappedEmployee { get; set; }
}

public class BiometricAttendanceLog
{
    public Guid RawLogId { get; set; }
    public Guid DeviceId { get; set; }
    public string DeviceUserId { get; set; } = string.Empty;
    public Guid? EmployeeId { get; set; }
    public DateTime PunchTimeUtc { get; set; }
    public string VerifyMode { get; set; } = "Fingerprint";
    public string? RawDirection { get; set; } // IN / OUT / AUTO
    public string IdempotencyKey { get; set; } = string.Empty; // Unique: DeviceId + DeviceUserId + PunchTimeUtc
    public bool IsProcessed { get; set; }
    public bool IsDuplicate { get; set; }
    public string? ProcessingError { get; set; }
    public DateTime ReceivedAtUtc { get; set; }

    public BiometricDevice Device { get; set; } = null!;
    public Employee? Employee { get; set; }
}

public class BiometricSyncLog
{
    public Guid SyncLogId { get; set; }
    public Guid DeviceId { get; set; }
    public DateTime StartedAtUtc { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
    public bool Succeeded { get; set; }
    public int EventsFetched { get; set; }
    public int EventsProcessed { get; set; }
    public int DuplicatesSkipped { get; set; }
    public int UnmappedUsersCount { get; set; }
    public string? ErrorMessage { get; set; }

    public BiometricDevice Device { get; set; } = null!;
}

public class AttendancePolicy
{
    public Guid AttendancePolicyId { get; set; }
    public Guid CompanyId { get; set; }
    public string PolicyName { get; set; } = "Standard Attendance Policy";
    public int MinPunchGapMinutes { get; set; } = 2; // Debounce accidental double-scans
    public decimal MinHoursForFullDay { get; set; } = 7.5m;
    public decimal MinHoursForHalfDay { get; set; } = 4.0m;
    public bool DeductBreakDuration { get; set; } = true;
    public bool AllowManualEntry { get; set; } = true;
    public decimal DailyOvertimeRateMultiplier { get; set; } = 1.5m;
    public decimal HolidayOvertimeRateMultiplier { get; set; } = 2.0m;
    public bool IsActive { get; set; } = true;

    public Company Company { get; set; } = null!;
}

public class AttendancePunch
{
    public Guid PunchId { get; set; }
    public Guid EmployeeId { get; set; }
    public DateTime PunchTimeUtc { get; set; }
    public PunchSource Source { get; set; } = PunchSource.BiometricDevice;
    public Guid? DeviceId { get; set; }
    public Guid? RawBiometricLogId { get; set; }
    public string? DirectionHint { get; set; }
    public string? Remarks { get; set; }
    public DateTime CreatedAtUtc { get; set; }

    public Employee Employee { get; set; } = null!;
}

public class AttendanceRecord
{
    public Guid AttendanceRecordId { get; set; }
    public Guid EmployeeId { get; set; }
    public DateTime AttendanceDate { get; set; } // Shift business date (handles overnight shifts)
    public Guid? ShiftId { get; set; }
    public DateTime? FirstInUtc { get; set; }
    public DateTime? LastOutUtc { get; set; }
    public int PunchCount { get; set; }
    public decimal TotalWorkedHours { get; set; }
    public decimal BreakHours { get; set; }
    public decimal NetWorkedHours { get; set; }
    public int LateMinutes { get; set; }
    public int EarlyDepartureMinutes { get; set; }
    public decimal OvertimeHours { get; set; }
    public AttendanceStatus Status { get; set; } = AttendanceStatus.Absent;
    public bool IsMissingPunch { get; set; }
    public bool IsCurrentlyInWorkplace { get; set; }
    public string? Remarks { get; set; }
    public DateTime CalculatedAtUtc { get; set; }

    public Employee Employee { get; set; } = null!;
    public ShiftDefinition? Shift { get; set; }
}

public class AttendanceCorrection
{
    public Guid CorrectionId { get; set; }
    public Guid EmployeeId { get; set; }
    public DateTime AttendanceDate { get; set; }
    public DateTime? RequestedInUtc { get; set; }
    public DateTime? RequestedOutUtc { get; set; }
    public AttendanceStatus? RequestedStatus { get; set; }
    public string Reason { get; set; } = string.Empty;
    public ApprovalStatus ApprovalStatus { get; set; } = ApprovalStatus.Pending;
    public Guid? ApprovedBy { get; set; }
    public DateTime? ApprovedAtUtc { get; set; }
    public string? ApproverRemarks { get; set; }
    public DateTime RequestedAtUtc { get; set; }

    public Employee Employee { get; set; } = null!;
}

public class AttendanceSummary
{
    public Guid SummaryId { get; set; }
    public Guid EmployeeId { get; set; }
    public int Year { get; set; }
    public int Month { get; set; }
    public int TotalDaysInMonth { get; set; }
    public decimal PresentDays { get; set; }
    public decimal HalfDays { get; set; }
    public decimal AbsentDays { get; set; }
    public decimal PaidLeaveDays { get; set; }
    public decimal UnpaidLeaveDays { get; set; }
    public decimal HolidayDays { get; set; }
    public decimal WeeklyOffDays { get; set; }
    public decimal PayableDays { get; set; }
    public decimal TotalOvertimeHours { get; set; }
    public int LateCount { get; set; }
    public int MissingPunchCount { get; set; }
    public DateTime GeneratedAtUtc { get; set; }

    public Employee Employee { get; set; } = null!;
}

public class OvertimeRecord
{
    public Guid OvertimeId { get; set; }
    public Guid EmployeeId { get; set; }
    public DateTime OvertimeDate { get; set; }
    public OvertimeType OvertimeType { get; set; } = OvertimeType.Daily;
    public decimal Hours { get; set; }
    public decimal RateMultiplier { get; set; } = 1.5m;
    public decimal CalculatedAmount { get; set; }
    public ApprovalStatus ApprovalStatus { get; set; } = ApprovalStatus.Pending;
    public Guid? ApprovedBy { get; set; }
    public DateTime? ApprovedAtUtc { get; set; }
    public string? Remarks { get; set; }
    public DateTime CreatedAtUtc { get; set; }

    public Employee Employee { get; set; } = null!;
}
