using AttendancePayroll.Domain.Enums;

namespace AttendancePayroll.Application.DTOs;

public sealed record ShiftDefinitionDto(
    Guid ShiftId, Guid CompanyId, string ShiftName, string ShiftCode, ShiftType ShiftType,
    TimeSpan StartTime, TimeSpan EndTime, TimeSpan? BreakStart, TimeSpan? BreakEnd,
    decimal TotalWorkingHours, decimal HalfDayHours, int GracePeriodMinutes,
    int LateThresholdMinutes, int EarlyDepartureThresholdMinutes, bool IsOvernightShift,
    bool OvertimeEligible, int OvertimeMinimumMinutes, string WeeklyOffDays, bool IsActive);

public sealed record SaveShiftRequestDto(
    Guid? ShiftId, Guid CompanyId, string ShiftName, string ShiftCode, ShiftType ShiftType,
    TimeSpan StartTime, TimeSpan EndTime, TimeSpan? BreakStart, TimeSpan? BreakEnd,
    decimal TotalWorkingHours, decimal HalfDayHours, int GracePeriodMinutes,
    int LateThresholdMinutes, int EarlyDepartureThresholdMinutes, bool IsOvernightShift,
    bool OvertimeEligible, int OvertimeMinimumMinutes, string WeeklyOffDays, bool IsActive);

public sealed record ShiftAssignmentDto(
    Guid ShiftAssignmentId, Guid ShiftId, string ShiftName, Guid? EmployeeId, string? EmployeeName,
    Guid? DepartmentId, string? DepartmentName, Guid? BranchId, string? BranchName,
    DateTime EffectiveFrom, DateTime? EffectiveTo, ApprovalStatus ApprovalStatus, string? Remarks);

public sealed record AssignShiftRequestDto(
    Guid ShiftId, Guid? EmployeeId, Guid? DepartmentId, Guid? BranchId,
    DateTime EffectiveFrom, DateTime? EffectiveTo, string? Remarks);

public sealed record HolidayCalendarDto(
    Guid HolidayCalendarId, Guid CompanyId, Guid? BranchId, string BranchName, string CalendarName, int Year, string WeeklyOffDays, int HolidayCount);

public sealed record HolidayDto(
    Guid HolidayId, Guid HolidayCalendarId, string Name, DateTime HolidayDate, HolidayType HolidayType, bool IsOptional, string? Description);

public sealed record LeaveTypeDto(
    Guid LeaveTypeId, string Code, string Name, bool IsPaid, bool AllowCarryForward, bool AllowEncashment);

public sealed record LeaveBalanceDto(
    Guid LeaveBalanceId, Guid EmployeeId, string EmployeeName, Guid LeaveTypeId, string LeaveTypeCode, string LeaveTypeName,
    int Year, decimal OpeningBalance, decimal AccruedDays, decimal UsedDays, decimal PendingDays, decimal AvailableDays);

public sealed record LeaveApplicationDto(
    Guid LeaveApplicationId, Guid EmployeeId, string EmployeeName, Guid LeaveTypeId, string LeaveTypeName,
    DateTime FromDate, DateTime ToDate, decimal TotalDays, bool IsHalfDay, string Reason,
    ApprovalStatus Status, string? ApproverRemarks, DateTime AppliedAtUtc);

public sealed record ApplyLeaveRequestDto(
    Guid EmployeeId, Guid LeaveTypeId, DateTime FromDate, DateTime ToDate, bool IsHalfDay, string Reason);
