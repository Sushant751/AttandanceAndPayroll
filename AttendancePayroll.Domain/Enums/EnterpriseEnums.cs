namespace AttendancePayroll.Domain.Enums;

public enum Gender { Male = 0, Female = 1, Other = 2, PreferNotToSay = 3 }
public enum MaritalStatus { Single = 0, Married = 1, Divorced = 2, Widowed = 3 }
public enum EmploymentType { FullTime = 0, PartTime = 1, Contract = 2, Intern = 3, Consultant = 4 }
public enum EmploymentStatus { Active = 0, Probation = 1, OnNotice = 2, Resigned = 3, Terminated = 4, Suspended = 5, Rejoined = 6 }

public enum EmployeeHistoryEventType
{
    Joined = 0,
    Confirmed = 1,
    Transferred = 2,
    Promoted = 3,
    StatusChanged = 4,
    Resigned = 5,
    Terminated = 6,
    Rejoined = 7
}

public enum DocumentCategory
{
    Photograph = 0,
    Resume = 1,
    AppointmentLetter = 2,
    IdentityDocument = 3,
    EducationDocument = 4,
    Other = 5
}

public enum ShiftType
{
    General = 0,
    Morning = 1,
    Evening = 2,
    Night = 3,
    Rotational = 4,
    Flexible = 5,
    Split = 6
}

public enum HolidayType
{
    National = 0,
    State = 1,
    Company = 2,
    BranchSpecific = 3,
    Optional = 4
}

public enum ApprovalStatus
{
    Pending = 0,
    ManagerApproved = 1,
    Approved = 2,
    Rejected = 3,
    Cancelled = 4
}

public enum BiometricConnectionType
{
    LanTcpIp = 0,
    WiFiTcpIp = 1,
    UsbSerial = 2,
    Simulated = 3
}

public enum BiometricDeviceStatus
{
    Offline = 0,
    Online = 1,
    Syncing = 2,
    Error = 3,
    Disabled = 4
}

public enum PunchSource
{
    BiometricDevice = 0,
    ManualEntry = 1,
    ApprovedCorrection = 2,
    Imported = 3
}

public enum AttendanceStatus
{
    Present = 0,
    Absent = 1,
    HalfDay = 2,
    Leave = 3,
    Holiday = 4,
    WeeklyOff = 5,
    WorkFromHome = 6,
    OnDuty = 7,
    MissingPunch = 8
}

public enum OvertimeType
{
    Daily = 0,
    Weekly = 1,
    Holiday = 2,
    Shift = 3
}

public enum SalaryComponentType
{
    Earning = 0,
    Deduction = 1
}

public enum SalaryCalculationMethod
{
    FixedAmount = 0,
    PercentageOfBasic = 1,
    PercentageOfGross = 2,
    Formula = 3
}

public enum PayrollRunStatus
{
    Draft = 0,
    PreviewGenerated = 1,
    SubmittedForApproval = 2,
    Approved = 3,
    Locked = 4,
    Reopened = 5
}

public enum LoanType
{
    PersonalLoan = 0,
    SalaryAdvance = 1,
    EmergencyLoan = 2,
    FestivalAdvance = 3
}

public enum LoanStatus
{
    Pending = 0,
    Approved = 1,
    Disbursed = 2,
    Active = 3,
    Settled = 4,
    Closed = 5,
    Rejected = 6
}

public enum NotificationCategory
{
    General = 0,
    Leave = 1,
    Attendance = 2,
    Overtime = 3,
    Payroll = 4,
    Payslip = 5,
    Biometric = 6,
    Security = 7
}

public enum BackupStatus
{
    Completed = 0,
    Failed = 1,
    Verified = 2,
    Restored = 3
}
