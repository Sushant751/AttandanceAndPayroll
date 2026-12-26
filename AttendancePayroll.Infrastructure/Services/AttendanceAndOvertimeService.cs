using AttendancePayroll.Application.DTOs;
using AttendancePayroll.Application.Interfaces;
using AttendancePayroll.Domain.Constants;
using AttendancePayroll.Domain.Entities;
using AttendancePayroll.Domain.Enums;
using AttendancePayroll.Domain.Exceptions;
using AttendancePayroll.Infrastructure.Data;
using AttendancePayroll.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;

namespace AttendancePayroll.Infrastructure.Services;

public sealed class AttendanceAndOvertimeService : IAttendanceService, IOvertimeService
{
    private readonly AttendancePayrollDbContext _db;
    private readonly IShiftService _shiftService;
    private readonly IPermissionService _permissions;
    private readonly INotificationService _notifications;
    private readonly IAuditLogService _audit;

    public AttendanceAndOvertimeService(
        AttendancePayrollDbContext db,
        IShiftService shiftService,
        IPermissionService permissions,
        INotificationService notifications,
        IAuditLogService audit)
    {
        _db = db;
        _shiftService = shiftService;
        _permissions = permissions;
        _notifications = notifications;
        _audit = audit;
    }

    public async Task RecordManualPunchAsync(Guid actingUserId, ManualPunchRequestDto request, CancellationToken ct = default)
    {
        await _permissions.EnsurePermissionAsync(actingUserId, PermissionCodes.AttendanceAdd, ct);

        var emp = await _db.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.EmployeeId == request.EmployeeId && !e.IsDeleted, ct)
            ?? throw new EntityNotFoundException(nameof(Employee), request.EmployeeId);
        await CompanyScopeHelper.EnsureSameCompanyAsync(_db, actingUserId, emp.CompanyId, ct);

        var punchUtc = request.PunchTimeUtc.Kind == DateTimeKind.Utc
            ? request.PunchTimeUtc
            : IndiaTime.ToUtc(request.PunchTimeUtc);

        await _db.AttendancePunches.AddAsync(new AttendancePunch
        {
            PunchId = Guid.NewGuid(),
            EmployeeId = request.EmployeeId,
            PunchTimeUtc = punchUtc,
            Source = PunchSource.ManualEntry,
            DirectionHint = request.DirectionHint,
            Remarks = request.Remarks?.Trim(),
            CreatedAtUtc = DateTime.UtcNow
        }, ct);

        await _db.SaveChangesAsync(ct);

        // Recalculate both current and previous Indian business day (covers overnight shifts)
        var istDay = IndiaTime.FromUtc(punchUtc).Date;
        await CalculateDailyAttendanceAsync(request.EmployeeId, istDay, ct);
        await CalculateDailyAttendanceAsync(request.EmployeeId, istDay.AddDays(-1), ct);

        await _audit.LogAsync(actingUserId, null, "ManualPunchRecorded", ModuleCodes.Attendance,
            nameof(AttendancePunch), request.EmployeeId.ToString(), null,
            new { emp.EmployeeCode, PunchTimeUtc = punchUtc, request.DirectionHint },
            $"Recorded manual punch for '{emp.FullName}' at {IndiaTime.FromUtc(punchUtc):dd-MM-yyyy hh:mm tt} IST.", ct);
    }

    /// <summary>
    /// Core Attendance Calculation Engine.
    /// Correctly handles overnight/cross-midnight shifts, multiple punches, debounce, grace periods,
    /// late/early thresholds, breaks, holiday calendars, weekly offs, approved leaves, missing punches, and overtime.
    /// </summary>
    public async Task<AttendanceRecordDto> CalculateDailyAttendanceAsync(Guid employeeId, DateTime attendanceDate, CancellationToken ct = default)
    {
        var day = attendanceDate.Date;
        var emp = await _db.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.EmployeeId == employeeId && !e.IsDeleted, ct)
            ?? throw new EntityNotFoundException(nameof(Employee), employeeId);

        var shift = await _shiftService.ResolveEffectiveShiftAsync(employeeId, day, ct);
        var policy = await _db.AttendancePolicies.AsNoTracking()
            .FirstOrDefaultAsync(p => p.CompanyId == emp.CompanyId && p.IsActive, ct);

        var minGapMinutes = policy?.MinPunchGapMinutes ?? 2;
        var fullDayHours = shift?.TotalWorkingHours ?? policy?.MinHoursForFullDay ?? 8.0m;
        var halfDayHours = shift?.HalfDayHours ?? policy?.MinHoursForHalfDay ?? 4.0m;

        // Determine shift punch capture window in Indian Standard Time (IST, UTC+05:30),
        // then convert to UTC for querying stored punches (handles overnight cross-midnight shifts accurately!)
        DateTime scheduledStartIst;
        DateTime scheduledEndIst;
        DateTime windowStartUtc;
        DateTime windowEndUtc;

        if (shift is not null)
        {
            scheduledStartIst = day.Add(shift.StartTime);
            scheduledEndIst = shift.IsOvernightShift || shift.EndTime <= shift.StartTime
                ? day.AddDays(1).Add(shift.EndTime)
                : day.Add(shift.EndTime);

            windowStartUtc = IndiaTime.ToUtc(scheduledStartIst.AddHours(-4));
            windowEndUtc = IndiaTime.ToUtc(scheduledEndIst.AddHours(6));
        }
        else
        {
            scheduledStartIst = day.AddHours(9);
            scheduledEndIst = day.AddHours(18);
            windowStartUtc = IndiaTime.ToUtc(day);
            windowEndUtc = IndiaTime.ToUtc(day.AddDays(1).AddTicks(-1));
        }

        // Fetch punches in window and debounce duplicate accidental scans
        var rawPunches = await _db.AttendancePunches.AsNoTracking()
            .Where(p => p.EmployeeId == employeeId && p.PunchTimeUtc >= windowStartUtc && p.PunchTimeUtc <= windowEndUtc)
            .OrderBy(p => p.PunchTimeUtc)
            .ToListAsync(ct);

        var punches = new List<AttendancePunch>();
        foreach (var p in rawPunches)
        {
            // Only debounce duplicate accidental biometric scans within MinPunchGapMinutes;
            // never drop explicit manual punches (e.g. self-service Punch IN -> Punch OUT).
            var isDuplicateBiometricScan = punches.Count > 0 &&
                p.Source == PunchSource.BiometricDevice &&
                punches[^1].Source == PunchSource.BiometricDevice &&
                (p.PunchTimeUtc - punches[^1].PunchTimeUtc).TotalMinutes < minGapMinutes;

            if (!isDuplicateBiometricScan)
                punches.Add(p);
        }

        // Check Holiday Calendar (branch-specific first, then company-wide)
        var calendar = await _db.HolidayCalendars.AsNoTracking()
            .Include(c => c.Holidays)
            .Where(c => c.CompanyId == emp.CompanyId && c.Year == day.Year && c.IsActive &&
                        (c.BranchId == emp.BranchId || c.BranchId == null))
            .OrderByDescending(c => c.BranchId.HasValue)
            .FirstOrDefaultAsync(ct);

        var isHoliday = calendar?.Holidays.Any(h => !h.IsOptional && h.HolidayDate.Date == day) == true;
        var weeklyOffCsv = shift?.WeeklyOffDays ?? calendar?.WeeklyOffDays ?? "Sunday";
        var weeklyOffSet = weeklyOffCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var isWeeklyOff = weeklyOffSet.Contains(day.DayOfWeek.ToString());

        // Check Approved Leave
        var approvedLeave = await _db.LeaveApplications.AsNoTracking()
            .Include(a => a.LeaveType)
            .FirstOrDefaultAsync(a =>
                a.EmployeeId == employeeId &&
                a.Status == ApprovalStatus.Approved &&
                a.FromDate <= day && a.ToDate >= day, ct);

        // Compute metrics
        DateTime? firstIn = punches.Count > 0 ? punches[0].PunchTimeUtc : null;
        DateTime? lastOut = punches.Count >= 2 ? punches[^1].PunchTimeUtc : null;
        decimal totalWorked = 0m;
        decimal breakHours = 0m;
        decimal netWorked = 0m;
        int lateMins = 0;
        int earlyMins = 0;
        decimal overtimeHours = 0m;
        bool isMissingPunch = false;
        bool isCurrentlyIn = false;
        AttendanceStatus status;

        if (punches.Count == 0)
        {
            if (approvedLeave is not null)
                status = AttendanceStatus.Leave;
            else if (isHoliday)
                status = AttendanceStatus.Holiday;
            else if (isWeeklyOff)
                status = AttendanceStatus.WeeklyOff;
            else
                status = AttendanceStatus.Absent;
        }
        else if (punches.Count == 1)
        {
            isMissingPunch = true;
            status = AttendanceStatus.MissingPunch;
            // Only mark as currently inside workplace if today's IST punch is within active shift window
            isCurrentlyIn = day == IndiaTime.Today && DateTime.UtcNow <= windowEndUtc;
        }
        else
        {
            totalWorked = Math.Round((decimal)(lastOut!.Value - firstIn!.Value).TotalHours, 2, MidpointRounding.AwayFromZero);

            if (shift?.BreakStart is not null && shift.BreakEnd is not null && (policy?.DeductBreakDuration ?? true))
            {
                var breakSpan = shift.BreakEnd.Value - shift.BreakStart.Value;
                if (breakSpan.TotalMinutes > 0 && totalWorked > (decimal)breakSpan.TotalHours + 1m)
                    breakHours = Math.Round((decimal)breakSpan.TotalHours, 2, MidpointRounding.AwayFromZero);
            }

            netWorked = Math.Max(0m, totalWorked - breakHours);

            if (shift is not null && shift.ShiftType != ShiftType.Flexible)
            {
                var firstInIst = IndiaTime.FromUtc(firstIn.Value);
                var lastOutIst = IndiaTime.FromUtc(lastOut.Value);

                var lateDelta = (int)(firstInIst - scheduledStartIst).TotalMinutes;
                if (lateDelta > shift.GracePeriodMinutes && lateDelta >= shift.LateThresholdMinutes)
                    lateMins = lateDelta;

                var earlyDelta = (int)(scheduledEndIst - lastOutIst).TotalMinutes;
                if (earlyDelta >= shift.EarlyDepartureThresholdMinutes)
                    earlyMins = earlyDelta;
            }

            // Overtime eligibility
            var otEligible = shift?.OvertimeEligible ?? true;
            var otMinMinutes = shift?.OvertimeMinimumMinutes ?? 30;
            if (otEligible)
            {
                decimal otCandidate = (isHoliday || isWeeklyOff)
                    ? netWorked
                    : Math.Max(0m, netWorked - fullDayHours);

                if (otCandidate * 60m >= otMinMinutes)
                    overtimeHours = Math.Round(otCandidate, 2, MidpointRounding.AwayFromZero);
            }

            isCurrentlyIn = day == IndiaTime.Today && punches.Count % 2 == 1 && DateTime.UtcNow <= windowEndUtc;

            if (netWorked >= fullDayHours - 0.5m)
                status = AttendanceStatus.Present;
            else if (netWorked >= halfDayHours)
                status = AttendanceStatus.HalfDay;
            else
                status = AttendanceStatus.Absent;
        }

        // Upsert AttendanceRecord
        var record = await _db.AttendanceRecords.FirstOrDefaultAsync(r => r.EmployeeId == employeeId && r.AttendanceDate == day, ct);
        if (record is null)
        {
            record = new AttendanceRecord
            {
                AttendanceRecordId = Guid.NewGuid(),
                EmployeeId = employeeId,
                AttendanceDate = day
            };
            await _db.AttendanceRecords.AddAsync(record, ct);
        }

        record.ShiftId = shift?.ShiftId;
        record.FirstInUtc = firstIn;
        record.LastOutUtc = lastOut;
        record.PunchCount = punches.Count;
        record.TotalWorkedHours = totalWorked;
        record.BreakHours = breakHours;
        record.NetWorkedHours = netWorked;
        record.LateMinutes = lateMins;
        record.EarlyDepartureMinutes = earlyMins;
        record.OvertimeHours = overtimeHours;
        record.Status = status;
        record.IsMissingPunch = isMissingPunch;
        record.IsCurrentlyInWorkplace = isCurrentlyIn;
        record.CalculatedAtUtc = DateTime.UtcNow;

        // Auto-create/update OvertimeRecord if overtime accrued
        if (overtimeHours > 0m)
        {
            var otType = isHoliday ? OvertimeType.Holiday : (shift?.IsOvernightShift == true ? OvertimeType.Shift : OvertimeType.Daily);
            var multiplier = isHoliday
                ? (policy?.HolidayOvertimeRateMultiplier ?? 2.0m)
                : (policy?.DailyOvertimeRateMultiplier ?? 1.5m);

            var existingOt = await _db.OvertimeRecords.FirstOrDefaultAsync(o => o.EmployeeId == employeeId && o.OvertimeDate == day, ct);
            if (existingOt is null)
            {
                await _db.OvertimeRecords.AddAsync(new OvertimeRecord
                {
                    OvertimeId = Guid.NewGuid(),
                    EmployeeId = employeeId,
                    OvertimeDate = day,
                    OvertimeType = otType,
                    Hours = overtimeHours,
                    RateMultiplier = multiplier,
                    ApprovalStatus = ApprovalStatus.Pending,
                    CreatedAtUtc = DateTime.UtcNow
                }, ct);
            }
            else if (existingOt.ApprovalStatus == ApprovalStatus.Pending)
            {
                existingOt.Hours = overtimeHours;
                existingOt.OvertimeType = otType;
                existingOt.RateMultiplier = multiplier;
            }
        }

        await _db.SaveChangesAsync(ct);

        return new AttendanceRecordDto(
            record.AttendanceRecordId, emp.EmployeeId, emp.EmployeeCode, emp.FullName,
            record.AttendanceDate, shift?.ShiftName ?? "Default",
            record.FirstInUtc, record.LastOutUtc, record.PunchCount,
            record.TotalWorkedHours, record.BreakHours, record.NetWorkedHours,
            record.LateMinutes, record.EarlyDepartureMinutes, record.OvertimeHours,
            record.Status, record.IsMissingPunch, record.IsCurrentlyInWorkplace, record.Remarks);
    }

    public async Task<int> ProcessDateRangeAsync(Guid actingUserId, DateTime fromDate, DateTime toDate, Guid? branchId = null, CancellationToken ct = default)
    {
        await _permissions.EnsurePermissionAsync(actingUserId, PermissionCodes.AttendanceEdit, ct);
        var scope = await CompanyScopeHelper.ResolveCompanyIdAsync(_db, actingUserId, ct);
        var q = _db.Employees.AsNoTracking().Where(e => !e.IsDeleted && e.EmploymentStatus == EmploymentStatus.Active);
        if (scope.HasValue) q = q.Where(e => e.CompanyId == scope.Value);
        if (branchId.HasValue && branchId.Value != Guid.Empty) q = q.Where(e => e.BranchId == branchId.Value);

        var empIds = await q.Select(e => e.EmployeeId).ToListAsync(ct);
        var count = 0;
        for (var dt = fromDate.Date; dt <= toDate.Date; dt = dt.AddDays(1))
        {
            foreach (var empId in empIds)
            {
                await CalculateDailyAttendanceAsync(empId, dt, ct);
                count++;
            }
        }
        return count;
    }

    public async Task<IReadOnlyList<AttendanceRecordDto>> GetDailyAttendanceAsync(Guid actingUserId, DateTime fromDate, DateTime toDate, Guid? employeeId = null, Guid? branchId = null, CancellationToken ct = default)
    {
        await _permissions.EnsurePermissionAsync(actingUserId, PermissionCodes.AttendanceView, ct);

        // Staff privacy isolation: users without EMPLOYEE.VIEW or ATTENDANCE.EDIT can only view their own linked employee's attendance
        var canViewAll = await _permissions.HasPermissionAsync(actingUserId, PermissionCodes.EmployeeView)
            || await _permissions.HasPermissionAsync(actingUserId, PermissionCodes.AttendanceEdit);
        if (!canViewAll)
        {
            var myEmpId = await _db.Employees.AsNoTracking()
                .Where(e => e.UserId == actingUserId && !e.IsDeleted)
                .Select(e => (Guid?)e.EmployeeId)
                .FirstOrDefaultAsync(ct);
            if (!myEmpId.HasValue) return Array.Empty<AttendanceRecordDto>();
            employeeId = myEmpId.Value;
        }

        var scope = await CompanyScopeHelper.ResolveCompanyIdAsync(_db, actingUserId, ct);
        var q = _db.AttendanceRecords.AsNoTracking()
            .Include(r => r.Employee)
            .Include(r => r.Shift)
            .Where(r => r.AttendanceDate >= fromDate.Date && r.AttendanceDate <= toDate.Date);

        if (scope.HasValue) q = q.Where(r => r.Employee.CompanyId == scope.Value);
        if (employeeId.HasValue && employeeId.Value != Guid.Empty) q = q.Where(r => r.EmployeeId == employeeId.Value);
        if (branchId.HasValue && branchId.Value != Guid.Empty) q = q.Where(r => r.Employee.BranchId == branchId.Value);

        var rows = await q.OrderByDescending(r => r.AttendanceDate).ThenBy(r => r.Employee.EmployeeCode).Take(500).ToListAsync(ct);
        return rows.Select(r => new AttendanceRecordDto(
            r.AttendanceRecordId, r.EmployeeId, r.Employee.EmployeeCode, r.Employee.FullName,
            r.AttendanceDate, r.Shift?.ShiftName ?? "Default",
            r.FirstInUtc, r.LastOutUtc, r.PunchCount,
            r.TotalWorkedHours, r.BreakHours, r.NetWorkedHours,
            r.LateMinutes, r.EarlyDepartureMinutes, r.OvertimeHours,
            r.Status, r.IsMissingPunch, r.IsCurrentlyInWorkplace, r.Remarks)).ToList();
    }

    public async Task<IReadOnlyList<AttendanceRecordDto>> GetCurrentlyInWorkplaceAsync(Guid actingUserId, DateTime date, CancellationToken ct = default)
    {
        await _permissions.EnsurePermissionAsync(actingUserId, PermissionCodes.AttendanceView, ct);
        var rows = await _db.AttendanceRecords.AsNoTracking()
            .Include(r => r.Employee).Include(r => r.Shift)
            .Where(r => r.AttendanceDate == date.Date && r.IsCurrentlyInWorkplace)
            .OrderBy(r => r.Employee.EmployeeCode)
            .ToListAsync(ct);

        return rows.Select(r => new AttendanceRecordDto(
            r.AttendanceRecordId, r.EmployeeId, r.Employee.EmployeeCode, r.Employee.FullName,
            r.AttendanceDate, r.Shift?.ShiftName ?? "Default",
            r.FirstInUtc, r.LastOutUtc, r.PunchCount,
            r.TotalWorkedHours, r.BreakHours, r.NetWorkedHours,
            r.LateMinutes, r.EarlyDepartureMinutes, r.OvertimeHours,
            r.Status, r.IsMissingPunch, r.IsCurrentlyInWorkplace, r.Remarks)).ToList();
    }

    public async Task<AttendanceSummaryDto> GenerateMonthlySummaryAsync(Guid actingUserId, Guid employeeId, int year, int month, CancellationToken ct = default)
    {
        var canView = await _permissions.HasPermissionAsync(actingUserId, PermissionCodes.AttendanceView)
            || await _permissions.HasPermissionAsync(actingUserId, PermissionCodes.PayrollProcess);
        if (!canView) throw new UnauthorizedOperationException("Access denied.", PermissionCodes.AttendanceView);

        var emp = await _db.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.EmployeeId == employeeId, ct)
            ?? throw new EntityNotFoundException(nameof(Employee), employeeId);

        var totalDays = DateTime.DaysInMonth(year, month);
        var start = new DateTime(year, month, 1);
        var end = new DateTime(year, month, totalDays);

        var records = await _db.AttendanceRecords.AsNoTracking()
            .Where(r => r.EmployeeId == employeeId && r.AttendanceDate >= start && r.AttendanceDate <= end)
            .ToListAsync(ct);

        var approvedLeaves = await _db.LeaveApplications.AsNoTracking()
            .Include(a => a.LeaveType)
            .Where(a => a.EmployeeId == employeeId && a.Status == ApprovalStatus.Approved &&
                        a.FromDate <= end && a.ToDate >= start)
            .ToListAsync(ct);

        decimal present = records.Count(r => r.Status is AttendanceStatus.Present or AttendanceStatus.WorkFromHome or AttendanceStatus.OnDuty);
        decimal halfDays = records.Count(r => r.Status == AttendanceStatus.HalfDay);
        decimal holidays = records.Count(r => r.Status == AttendanceStatus.Holiday);
        decimal weeklyOffs = records.Count(r => r.Status == AttendanceStatus.WeeklyOff);
        decimal absent = records.Count(r => r.Status == AttendanceStatus.Absent);

        decimal paidLeave = approvedLeaves.Where(l => l.LeaveType.IsPaid).Sum(l => l.TotalDays);
        decimal unpaidLeave = approvedLeaves.Where(l => !l.LeaveType.IsPaid).Sum(l => l.TotalDays);

        decimal payableDays = Math.Min(totalDays, present + (halfDays * 0.5m) + paidLeave + holidays + weeklyOffs);
        decimal totalOt = await _db.OvertimeRecords.AsNoTracking()
            .Where(o => o.EmployeeId == employeeId && o.OvertimeDate >= start && o.OvertimeDate <= end && o.ApprovalStatus == ApprovalStatus.Approved)
            .SumAsync(o => o.Hours, ct);

        var summary = await _db.AttendanceSummaries.FirstOrDefaultAsync(s => s.EmployeeId == employeeId && s.Year == year && s.Month == month, ct);
        if (summary is null)
        {
            summary = new AttendanceSummary { SummaryId = Guid.NewGuid(), EmployeeId = employeeId, Year = year, Month = month };
            await _db.AttendanceSummaries.AddAsync(summary, ct);
        }

        summary.TotalDaysInMonth = totalDays;
        summary.PresentDays = present;
        summary.HalfDays = halfDays;
        summary.AbsentDays = absent;
        summary.PaidLeaveDays = paidLeave;
        summary.UnpaidLeaveDays = unpaidLeave;
        summary.HolidayDays = holidays;
        summary.WeeklyOffDays = weeklyOffs;
        summary.PayableDays = payableDays;
        summary.TotalOvertimeHours = totalOt;
        summary.LateCount = records.Count(r => r.LateMinutes > 0);
        summary.MissingPunchCount = records.Count(r => r.IsMissingPunch);
        summary.GeneratedAtUtc = DateTime.UtcNow;

        await _db.SaveChangesAsync(ct);

        return new AttendanceSummaryDto(
            emp.EmployeeId, emp.EmployeeCode, emp.FullName, year, month, totalDays,
            present, halfDays, absent, paidLeave, unpaidLeave, holidays, weeklyOffs,
            payableDays, totalOt, summary.LateCount, summary.MissingPunchCount);
    }

    public async Task<IReadOnlyList<AttendanceSummaryDto>> GetMonthlySummariesAsync(Guid actingUserId, int year, int month, Guid? branchId = null, CancellationToken ct = default)
    {
        await _permissions.EnsurePermissionAsync(actingUserId, PermissionCodes.AttendanceView, ct);
        var q = _db.AttendanceSummaries.AsNoTracking().Include(s => s.Employee).Where(s => s.Year == year && s.Month == month);
        if (branchId.HasValue && branchId.Value != Guid.Empty) q = q.Where(s => s.Employee.BranchId == branchId.Value);

        var rows = await q.OrderBy(s => s.Employee.EmployeeCode).ToListAsync(ct);
        return rows.Select(s => new AttendanceSummaryDto(
            s.EmployeeId, s.Employee.EmployeeCode, s.Employee.FullName, s.Year, s.Month, s.TotalDaysInMonth,
            s.PresentDays, s.HalfDays, s.AbsentDays, s.PaidLeaveDays, s.UnpaidLeaveDays, s.HolidayDays, s.WeeklyOffDays,
            s.PayableDays, s.TotalOvertimeHours, s.LateCount, s.MissingPunchCount)).ToList();
    }

    public async Task<AttendanceCorrectionDto> SubmitCorrectionAsync(Guid actingUserId, Guid employeeId, DateTime date, DateTime? reqInUtc, DateTime? reqOutUtc, AttendanceStatus? reqStatus, string reason, CancellationToken ct = default)
    {
        await _permissions.EnsurePermissionAsync(actingUserId, PermissionCodes.AttendanceAdd, ct);
        if (string.IsNullOrWhiteSpace(reason)) throw new ValidationException("Correction reason is required.");

        var emp = await _db.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.EmployeeId == employeeId, ct)
            ?? throw new EntityNotFoundException(nameof(Employee), employeeId);

        var corr = new AttendanceCorrection
        {
            CorrectionId = Guid.NewGuid(),
            EmployeeId = employeeId,
            AttendanceDate = date.Date,
            RequestedInUtc = reqInUtc,
            RequestedOutUtc = reqOutUtc,
            RequestedStatus = reqStatus,
            Reason = reason.Trim(),
            ApprovalStatus = ApprovalStatus.Pending,
            RequestedAtUtc = DateTime.UtcNow
        };
        await _db.AttendanceCorrections.AddAsync(corr, ct);
        await _db.SaveChangesAsync(ct);

        return new AttendanceCorrectionDto(corr.CorrectionId, corr.EmployeeId, emp.FullName, corr.AttendanceDate,
            corr.RequestedInUtc, corr.RequestedOutUtc, corr.RequestedStatus, corr.Reason, corr.ApprovalStatus, corr.ApproverRemarks, corr.RequestedAtUtc);
    }

    public async Task ReviewCorrectionAsync(Guid actingUserId, Guid correctionId, bool approve, string? remarks, CancellationToken ct = default)
    {
        await _permissions.EnsurePermissionAsync(actingUserId, PermissionCodes.AttendanceApprove, ct);

        var corr = await _db.AttendanceCorrections.Include(c => c.Employee).FirstOrDefaultAsync(c => c.CorrectionId == correctionId, ct)
            ?? throw new EntityNotFoundException(nameof(AttendanceCorrection), correctionId);

        corr.ApprovalStatus = approve ? ApprovalStatus.Approved : ApprovalStatus.Rejected;
        corr.ApprovedBy = actingUserId;
        corr.ApprovedAtUtc = DateTime.UtcNow;
        corr.ApproverRemarks = remarks?.Trim();

        if (approve)
        {
            if (corr.RequestedInUtc.HasValue)
            {
                await _db.AttendancePunches.AddAsync(new AttendancePunch
                {
                    PunchId = Guid.NewGuid(),
                    EmployeeId = corr.EmployeeId,
                    PunchTimeUtc = corr.RequestedInUtc.Value,
                    Source = PunchSource.ApprovedCorrection,
                    DirectionHint = "IN",
                    Remarks = $"Approved correction: {corr.Reason}",
                    CreatedAtUtc = DateTime.UtcNow
                }, ct);
            }
            if (corr.RequestedOutUtc.HasValue)
            {
                await _db.AttendancePunches.AddAsync(new AttendancePunch
                {
                    PunchId = Guid.NewGuid(),
                    EmployeeId = corr.EmployeeId,
                    PunchTimeUtc = corr.RequestedOutUtc.Value,
                    Source = PunchSource.ApprovedCorrection,
                    DirectionHint = "OUT",
                    Remarks = $"Approved correction: {corr.Reason}",
                    CreatedAtUtc = DateTime.UtcNow
                }, ct);
            }
        }

        await _db.SaveChangesAsync(ct);

        if (approve)
        {
            await CalculateDailyAttendanceAsync(corr.EmployeeId, corr.AttendanceDate, ct);
        }

        await _audit.LogAsync(actingUserId, null, approve ? "AttendanceCorrectionApproved" : "AttendanceCorrectionRejected", ModuleCodes.Attendance,
            nameof(AttendanceCorrection), corr.CorrectionId.ToString(), null, new { corr.ApprovalStatus, corr.AttendanceDate },
            $"{(approve ? "Approved" : "Rejected")} attendance correction for '{corr.Employee.FullName}'.", ct);
    }

    public async Task<IReadOnlyList<AttendanceCorrectionDto>> GetCorrectionsAsync(Guid actingUserId, ApprovalStatus? status = null, CancellationToken ct = default)
    {
        await _permissions.EnsurePermissionAsync(actingUserId, PermissionCodes.AttendanceView, ct);
        var q = _db.AttendanceCorrections.AsNoTracking().Include(c => c.Employee).AsQueryable();
        if (status.HasValue) q = q.Where(c => c.ApprovalStatus == status.Value);

        var rows = await q.OrderByDescending(c => c.RequestedAtUtc).Take(200).ToListAsync(ct);
        return rows.Select(c => new AttendanceCorrectionDto(
            c.CorrectionId, c.EmployeeId, c.Employee.FullName, c.AttendanceDate,
            c.RequestedInUtc, c.RequestedOutUtc, c.RequestedStatus, c.Reason,
            c.ApprovalStatus, c.ApproverRemarks, c.RequestedAtUtc)).ToList();
    }

    public async Task<SelfPunchStatusDto> GetMyTodayAttendanceAsync(Guid actingUserId, CancellationToken ct = default)
    {
        var emp = await _db.Employees.AsNoTracking()
            .FirstOrDefaultAsync(e => e.UserId == actingUserId && !e.IsDeleted, ct);

        if (emp is null)
            return new SelfPunchStatusDto(false, null, null, null, null, null, 0, 0m, "Not Linked", false);

        var todayIst = IndiaTime.Today;
        var rec = await _db.AttendanceRecords.AsNoTracking()
            .FirstOrDefaultAsync(r => r.EmployeeId == emp.EmployeeId && r.AttendanceDate == todayIst, ct);

        if (rec is null)
            return new SelfPunchStatusDto(true, emp.EmployeeId, emp.EmployeeCode, emp.FullName, null, null, 0, 0m, "Not Punched Yet", false);

        return new SelfPunchStatusDto(
            true, emp.EmployeeId, emp.EmployeeCode, emp.FullName,
            rec.FirstInUtc, rec.LastOutUtc, rec.PunchCount, rec.NetWorkedHours,
            rec.Status.ToString(), rec.IsCurrentlyInWorkplace);
    }

    public async Task<AttendanceRecordDto> RecordMySelfPunchAsync(Guid actingUserId, string direction, string? remarks = null, CancellationToken ct = default)
    {
        var emp = await _db.Employees.AsNoTracking()
            .FirstOrDefaultAsync(e => e.UserId == actingUserId && !e.IsDeleted, ct)
            ?? throw new DomainException("Your login account is not linked to an Employee profile. Ask an administrator to link your account in Employees.");

        var normalizedDir = string.Equals(direction, "OUT", StringComparison.OrdinalIgnoreCase) ? "OUT" : "IN";
        var nowUtc = DateTime.UtcNow;
        var istDay = IndiaTime.FromUtc(nowUtc).Date;

        await _db.AttendancePunches.AddAsync(new AttendancePunch
        {
            PunchId = Guid.NewGuid(),
            EmployeeId = emp.EmployeeId,
            PunchTimeUtc = nowUtc,
            Source = PunchSource.ManualEntry,
            DirectionHint = normalizedDir,
            Remarks = string.IsNullOrWhiteSpace(remarks) ? $"Self Punch {normalizedDir}" : remarks.Trim(),
            CreatedAtUtc = nowUtc
        }, ct);

        await _db.SaveChangesAsync(ct);

        var record = await CalculateDailyAttendanceAsync(emp.EmployeeId, istDay, ct);

        await _audit.LogAsync(actingUserId, null, $"SelfPunch{normalizedDir}", ModuleCodes.Attendance,
            nameof(AttendancePunch), emp.EmployeeId.ToString(), null,
            new { emp.EmployeeCode, Direction = normalizedDir, PunchTimeUtc = nowUtc },
            $"Employee '{emp.FullName}' recorded manual self Punch {normalizedDir} at {IndiaTime.FromUtc(nowUtc):dd-MM-yyyy hh:mm tt} IST.", ct);

        return record;
    }

    // PHASE 7: OVERTIME
    public async Task<IReadOnlyList<OvertimeRecordDto>> GetOvertimeRecordsAsync(Guid actingUserId, DateTime? fromDate = null, DateTime? toDate = null, ApprovalStatus? status = null, CancellationToken ct = default)
    {
        await _permissions.EnsurePermissionAsync(actingUserId, PermissionCodes.OvertimeView, ct);
        var scope = await CompanyScopeHelper.ResolveCompanyIdAsync(_db, actingUserId, ct);
        var q = _db.OvertimeRecords.AsNoTracking().Include(o => o.Employee).AsQueryable();
        if (scope.HasValue) q = q.Where(o => o.Employee.CompanyId == scope.Value);
        if (fromDate.HasValue) q = q.Where(o => o.OvertimeDate >= fromDate.Value.Date);
        if (toDate.HasValue) q = q.Where(o => o.OvertimeDate <= toDate.Value.Date);
        if (status.HasValue) q = q.Where(o => o.ApprovalStatus == status.Value);

        var rows = await q.OrderByDescending(o => o.OvertimeDate).Take(200).ToListAsync(ct);
        return rows.Select(o => new OvertimeRecordDto(
            o.OvertimeId, o.EmployeeId, o.Employee.EmployeeCode, o.Employee.FullName,
            o.OvertimeDate, o.OvertimeType, o.Hours, o.RateMultiplier, o.CalculatedAmount,
            o.ApprovalStatus, o.Remarks)).ToList();
    }

    public async Task ReviewOvertimeAsync(Guid actingUserId, Guid overtimeId, bool approve, string? remarks, CancellationToken ct = default)
    {
        await _permissions.EnsurePermissionAsync(actingUserId, PermissionCodes.OvertimeApprove, ct);

        var ot = await _db.OvertimeRecords.Include(o => o.Employee).FirstOrDefaultAsync(o => o.OvertimeId == overtimeId, ct)
            ?? throw new EntityNotFoundException(nameof(OvertimeRecord), overtimeId);

        ot.ApprovalStatus = approve ? ApprovalStatus.Approved : ApprovalStatus.Rejected;
        ot.ApprovedBy = actingUserId;
        ot.ApprovedAtUtc = DateTime.UtcNow;
        ot.Remarks = remarks?.Trim();
        await _db.SaveChangesAsync(ct);

        await _notifications.CreateAsync(ot.Employee.UserId, NotificationCategory.Overtime,
            approve ? "Overtime Approved" : "Overtime Rejected",
            $"Overtime of {ot.Hours:0.##} hrs on {ot.OvertimeDate:yyyy-MM-dd} was {(approve ? "approved" : "rejected")}.", ct);

        await _audit.LogAsync(actingUserId, null, approve ? "OvertimeApproved" : "OvertimeRejected", ModuleCodes.Overtime,
            nameof(OvertimeRecord), ot.OvertimeId.ToString(), null, new { ot.Hours, ot.ApprovalStatus },
            $"{(approve ? "Approved" : "Rejected")} {ot.Hours:0.##}h overtime for '{ot.Employee.FullName}'.", ct);
    }
}
