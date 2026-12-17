using AttendancePayroll.Domain.Enums;

namespace AttendancePayroll.Domain.Entities;

public class ShiftDefinition
{
    public Guid ShiftId { get; set; }
    public Guid CompanyId { get; set; }
    public string ShiftName { get; set; } = string.Empty;
    public string ShiftCode { get; set; } = string.Empty;
    public ShiftType ShiftType { get; set; } = ShiftType.General;
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }
    public TimeSpan? BreakStart { get; set; }
    public TimeSpan? BreakEnd { get; set; }
    public decimal TotalWorkingHours { get; set; } = 8.0m;
    public decimal HalfDayHours { get; set; } = 4.0m;
    public int GracePeriodMinutes { get; set; } = 15;
    public int LateThresholdMinutes { get; set; } = 15;
    public int EarlyDepartureThresholdMinutes { get; set; } = 15;
    public bool IsOvernightShift { get; set; }
    public bool OvertimeEligible { get; set; } = true;
    public int OvertimeMinimumMinutes { get; set; } = 30;
    public string WeeklyOffDays { get; set; } = "Sunday"; // Comma-separated DayOfWeek names
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? UpdatedAtUtc { get; set; }

    public Company Company { get; set; } = null!;
    public ICollection<ShiftAssignment> Assignments { get; set; } = new List<ShiftAssignment>();
}

public class ShiftAssignment
{
    public Guid ShiftAssignmentId { get; set; }
    public Guid ShiftId { get; set; }
    public Guid? EmployeeId { get; set; }
    public Guid? DepartmentId { get; set; }
    public Guid? BranchId { get; set; }
    public DateTime EffectiveFrom { get; set; }
    public DateTime? EffectiveTo { get; set; }
    public ApprovalStatus ApprovalStatus { get; set; } = ApprovalStatus.Approved;
    public Guid? ApprovedBy { get; set; }
    public string? Remarks { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public Guid? CreatedBy { get; set; }

    public ShiftDefinition Shift { get; set; } = null!;
    public Employee? Employee { get; set; }
    public Department? Department { get; set; }
    public Branch? Branch { get; set; }
}

public class ShiftRotation
{
    public Guid ShiftRotationId { get; set; }
    public string RotationName { get; set; } = string.Empty;
    public Guid CompanyId { get; set; }
    public int CycleDays { get; set; } = 7;
    public string ShiftSequenceJson { get; set; } = "[]"; // Ordered list of ShiftIds
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; }

    public Company Company { get; set; } = null!;
}

public class HolidayCalendar
{
    public Guid HolidayCalendarId { get; set; }
    public Guid CompanyId { get; set; }
    public Guid? BranchId { get; set; }
    public string CalendarName { get; set; } = string.Empty;
    public int Year { get; set; }
    public string WeeklyOffDays { get; set; } = "Sunday";
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; }

    public Company Company { get; set; } = null!;
    public Branch? Branch { get; set; }
    public ICollection<Holiday> Holidays { get; set; } = new List<Holiday>();
}

public class Holiday
{
    public Guid HolidayId { get; set; }
    public Guid HolidayCalendarId { get; set; }
    public string Name { get; set; } = string.Empty;
    public DateTime HolidayDate { get; set; }
    public HolidayType HolidayType { get; set; } = HolidayType.Company;
    public bool IsOptional { get; set; }
    public string? Description { get; set; }

    public HolidayCalendar HolidayCalendar { get; set; } = null!;
}

public class LeaveType
{
    public Guid LeaveTypeId { get; set; }
    public string Code { get; set; } = string.Empty; // CL, SL, EL, PL, LWP, ML, PLT, CO
    public string Name { get; set; } = string.Empty;
    public bool IsPaid { get; set; } = true;
    public bool AllowCarryForward { get; set; }
    public bool AllowEncashment { get; set; }
    public bool IsActive { get; set; } = true;
}

public class LeavePolicy
{
    public Guid LeavePolicyId { get; set; }
    public Guid CompanyId { get; set; }
    public Guid LeaveTypeId { get; set; }
    public decimal AnnualAllocationDays { get; set; }
    public decimal MonthlyAccrualDays { get; set; }
    public decimal MaxCarryForwardDays { get; set; }
    public decimal MaxEncashmentDays { get; set; }
    public bool RequireManagerApproval { get; set; } = true;
    public bool RequireHrApproval { get; set; }
    public int EffectiveYear { get; set; }
    public bool IsActive { get; set; } = true;

    public Company Company { get; set; } = null!;
    public LeaveType LeaveType { get; set; } = null!;
}

public class LeaveBalance
{
    public Guid LeaveBalanceId { get; set; }
    public Guid EmployeeId { get; set; }
    public Guid LeaveTypeId { get; set; }
    public int Year { get; set; }
    public decimal OpeningBalance { get; set; }
    public decimal AccruedDays { get; set; }
    public decimal UsedDays { get; set; }
    public decimal EncashedDays { get; set; }
    public decimal PendingDays { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];

    public decimal AvailableDays => OpeningBalance + AccruedDays - UsedDays - EncashedDays - PendingDays;

    public Employee Employee { get; set; } = null!;
    public LeaveType LeaveType { get; set; } = null!;
}

public class LeaveApplication
{
    public Guid LeaveApplicationId { get; set; }
    public Guid EmployeeId { get; set; }
    public Guid LeaveTypeId { get; set; }
    public DateTime FromDate { get; set; }
    public DateTime ToDate { get; set; }
    public decimal TotalDays { get; set; }
    public bool IsHalfDay { get; set; }
    public string Reason { get; set; } = string.Empty;
    public ApprovalStatus Status { get; set; } = ApprovalStatus.Pending;
    public Guid? ManagerApprovedBy { get; set; }
    public DateTime? ManagerApprovedAtUtc { get; set; }
    public Guid? HrApprovedBy { get; set; }
    public DateTime? HrApprovedAtUtc { get; set; }
    public string? ApproverRemarks { get; set; }
    public DateTime AppliedAtUtc { get; set; }

    public Employee Employee { get; set; } = null!;
    public LeaveType LeaveType { get; set; } = null!;
}

public class LeaveTransaction
{
    public Guid LeaveTransactionId { get; set; }
    public Guid EmployeeId { get; set; }
    public Guid LeaveTypeId { get; set; }
    public Guid? LeaveApplicationId { get; set; }
    public string TransactionType { get; set; } = string.Empty; // Allocation, Accrual, Debit, CreditCancel, Encashment, CarryForward
    public decimal DaysDelta { get; set; }
    public decimal BalanceAfter { get; set; }
    public string Remarks { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
    public Guid? CreatedBy { get; set; }

    public Employee Employee { get; set; } = null!;
    public LeaveType LeaveType { get; set; } = null!;
}
