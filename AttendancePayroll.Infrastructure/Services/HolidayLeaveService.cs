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

public sealed class HolidayLeaveService : IHolidayLeaveService
{
    private readonly AttendancePayrollDbContext _db;
    private readonly IPermissionService _permissions;
    private readonly IAuditLogService _audit;
    private readonly INotificationService _notifications;
    private readonly IUnitOfWork _unitOfWork;

    public HolidayLeaveService(
        AttendancePayrollDbContext db,
        IPermissionService permissions,
        IAuditLogService audit,
        INotificationService notifications,
        IUnitOfWork unitOfWork)
    {
        _db = db;
        _permissions = permissions;
        _audit = audit;
        _notifications = notifications;
        _unitOfWork = unitOfWork;
    }

    public async Task<IReadOnlyList<HolidayCalendarDto>> GetCalendarsAsync(Guid actingUserId, int? year = null, CancellationToken ct = default)
    {
        await _permissions.EnsurePermissionAsync(actingUserId, PermissionCodes.HolidayView, ct);
        var scope = await CompanyScopeHelper.ResolveCompanyIdAsync(_db, actingUserId, ct);
        var q = _db.HolidayCalendars.AsNoTracking().Include(c => c.Branch).Include(c => c.Holidays).AsQueryable();
        if (scope.HasValue) q = q.Where(c => c.CompanyId == scope.Value);
        if (year.HasValue) q = q.Where(c => c.Year == year.Value);

        return await q.OrderByDescending(c => c.Year).ThenBy(c => c.CalendarName)
            .Select(c => new HolidayCalendarDto(
                c.HolidayCalendarId, c.CompanyId, c.BranchId,
                c.Branch != null ? c.Branch.BranchName : "All Branches",
                c.CalendarName, c.Year, c.WeeklyOffDays, c.Holidays.Count))
            .ToListAsync(ct);
    }

    public async Task<HolidayCalendarDto> CreateCalendarAsync(Guid actingUserId, Guid companyId, Guid? branchId, string name, int year, string weeklyOffDays, CancellationToken ct = default)
    {
        await _permissions.EnsurePermissionAsync(actingUserId, PermissionCodes.HolidayManage, ct);
        if (string.IsNullOrWhiteSpace(name)) throw new ValidationException("Calendar name is required.");

        var cal = new HolidayCalendar
        {
            HolidayCalendarId = Guid.NewGuid(),
            CompanyId = companyId,
            BranchId = branchId,
            CalendarName = name.Trim(),
            Year = year,
            WeeklyOffDays = string.IsNullOrWhiteSpace(weeklyOffDays) ? "Sunday" : weeklyOffDays.Trim(),
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow
        };
        await _db.HolidayCalendars.AddAsync(cal, ct);
        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(actingUserId, null, "HolidayCalendarCreated", ModuleCodes.Holidays,
            nameof(HolidayCalendar), cal.HolidayCalendarId.ToString(), null, new { cal.CalendarName, cal.Year },
            $"Created holiday calendar '{cal.CalendarName}' ({cal.Year}).", ct);

        return new HolidayCalendarDto(cal.HolidayCalendarId, cal.CompanyId, cal.BranchId, branchId.HasValue ? "Branch" : "All Branches", cal.CalendarName, cal.Year, cal.WeeklyOffDays, 0);
    }

    public async Task<IReadOnlyList<HolidayDto>> GetHolidaysAsync(Guid actingUserId, Guid calendarId, CancellationToken ct = default)
    {
        await _permissions.EnsurePermissionAsync(actingUserId, PermissionCodes.HolidayView, ct);
        return await _db.Holidays.AsNoTracking()
            .Where(h => h.HolidayCalendarId == calendarId)
            .OrderBy(h => h.HolidayDate)
            .Select(h => new HolidayDto(h.HolidayId, h.HolidayCalendarId, h.Name, h.HolidayDate, h.HolidayType, h.IsOptional, h.Description))
            .ToListAsync(ct);
    }

    public async Task<HolidayDto> AddHolidayAsync(Guid actingUserId, Guid calendarId, string name, DateTime date, HolidayType type, bool isOptional, string? description, CancellationToken ct = default)
    {
        await _permissions.EnsurePermissionAsync(actingUserId, PermissionCodes.HolidayManage, ct);
        if (string.IsNullOrWhiteSpace(name)) throw new ValidationException("Holiday name is required.");

        var h = new Holiday
        {
            HolidayId = Guid.NewGuid(),
            HolidayCalendarId = calendarId,
            Name = name.Trim(),
            HolidayDate = date.Date,
            HolidayType = type,
            IsOptional = isOptional,
            Description = description?.Trim()
        };
        await _db.Holidays.AddAsync(h, ct);
        await _db.SaveChangesAsync(ct);

        return new HolidayDto(h.HolidayId, h.HolidayCalendarId, h.Name, h.HolidayDate, h.HolidayType, h.IsOptional, h.Description);
    }

    public async Task<IReadOnlyList<LeaveTypeDto>> GetLeaveTypesAsync(Guid actingUserId, CancellationToken ct = default)
    {
        await _permissions.EnsurePermissionAsync(actingUserId, PermissionCodes.LeaveView, ct);
        return await _db.LeaveTypes.AsNoTracking()
            .Where(l => l.IsActive)
            .OrderBy(l => l.Name)
            .Select(l => new LeaveTypeDto(l.LeaveTypeId, l.Code, l.Name, l.IsPaid, l.AllowCarryForward, l.AllowEncashment))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<LeaveBalanceDto>> GetLeaveBalancesAsync(Guid actingUserId, Guid? employeeId = null, int? year = null, CancellationToken ct = default)
    {
        await _permissions.EnsurePermissionAsync(actingUserId, PermissionCodes.LeaveView, ct);

        var canViewAll = await _permissions.HasPermissionAsync(actingUserId, PermissionCodes.LeaveApprove)
            || await _permissions.HasPermissionAsync(actingUserId, PermissionCodes.LeaveEdit);
        if (!canViewAll)
        {
            var myEmpId = await _db.Employees.AsNoTracking()
                .Where(e => e.UserId == actingUserId && !e.IsDeleted)
                .Select(e => (Guid?)e.EmployeeId).FirstOrDefaultAsync(ct);
            if (!myEmpId.HasValue) return Array.Empty<LeaveBalanceDto>();
            employeeId = myEmpId.Value;
        }

        var q = _db.LeaveBalances.AsNoTracking().Include(b => b.Employee).Include(b => b.LeaveType).AsQueryable();
        if (employeeId.HasValue && employeeId.Value != Guid.Empty) q = q.Where(b => b.EmployeeId == employeeId.Value);
        if (year.HasValue) q = q.Where(b => b.Year == year.Value);

        var rows = await q.OrderBy(b => b.Employee.EmployeeCode).ThenBy(b => b.LeaveType.Code).ToListAsync(ct);
        return rows.Select(b => new LeaveBalanceDto(
            b.LeaveBalanceId, b.EmployeeId, b.Employee.FullName, b.LeaveTypeId, b.LeaveType.Code, b.LeaveType.Name,
            b.Year, b.OpeningBalance, b.AccruedDays, b.UsedDays, b.PendingDays, b.AvailableDays)).ToList();
    }

    public async Task AllocateLeaveBalanceAsync(Guid actingUserId, Guid employeeId, Guid leaveTypeId, int year, decimal days, string remarks, CancellationToken ct = default)
    {
        await _permissions.EnsurePermissionAsync(actingUserId, PermissionCodes.LeaveEdit, ct);
        if (days < 0) throw new ValidationException("Allocation days cannot be negative.");

        await _unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var bal = await _db.LeaveBalances.FirstOrDefaultAsync(
                b => b.EmployeeId == employeeId && b.LeaveTypeId == leaveTypeId && b.Year == year, token);

            if (bal is null)
            {
                bal = new LeaveBalance
                {
                    LeaveBalanceId = Guid.NewGuid(),
                    EmployeeId = employeeId,
                    LeaveTypeId = leaveTypeId,
                    Year = year,
                    OpeningBalance = days,
                    UpdatedAtUtc = DateTime.UtcNow
                };
                await _db.LeaveBalances.AddAsync(bal, token);
            }
            else
            {
                bal.AccruedDays += days;
                bal.UpdatedAtUtc = DateTime.UtcNow;
            }

            await _db.LeaveTransactions.AddAsync(new LeaveTransaction
            {
                LeaveTransactionId = Guid.NewGuid(),
                EmployeeId = employeeId,
                LeaveTypeId = leaveTypeId,
                TransactionType = "Allocation",
                DaysDelta = days,
                BalanceAfter = bal.AvailableDays,
                Remarks = string.IsNullOrWhiteSpace(remarks) ? $"Allocated {days} days for {year}." : remarks.Trim(),
                CreatedAtUtc = DateTime.UtcNow,
                CreatedBy = actingUserId
            }, token);

            await _unitOfWork.SaveChangesAsync(token);
        }, ct);
    }

    public async Task<IReadOnlyList<LeaveApplicationDto>> GetLeaveApplicationsAsync(Guid actingUserId, Guid? employeeId = null, ApprovalStatus? status = null, CancellationToken ct = default)
    {
        await _permissions.EnsurePermissionAsync(actingUserId, PermissionCodes.LeaveView, ct);

        var canViewAll = await _permissions.HasPermissionAsync(actingUserId, PermissionCodes.LeaveApprove)
            || await _permissions.HasPermissionAsync(actingUserId, PermissionCodes.LeaveEdit);
        if (!canViewAll)
        {
            var myEmpId = await _db.Employees.AsNoTracking()
                .Where(e => e.UserId == actingUserId && !e.IsDeleted)
                .Select(e => (Guid?)e.EmployeeId).FirstOrDefaultAsync(ct);
            if (!myEmpId.HasValue) return Array.Empty<LeaveApplicationDto>();
            employeeId = myEmpId.Value;
        }

        var scope = await CompanyScopeHelper.ResolveCompanyIdAsync(_db, actingUserId, ct);
        var q = _db.LeaveApplications.AsNoTracking().Include(a => a.Employee).Include(a => a.LeaveType).AsQueryable();
        if (scope.HasValue) q = q.Where(a => a.Employee.CompanyId == scope.Value);
        if (employeeId.HasValue && employeeId.Value != Guid.Empty) q = q.Where(a => a.EmployeeId == employeeId.Value);
        if (status.HasValue) q = q.Where(a => a.Status == status.Value);

        var rows = await q.OrderByDescending(a => a.AppliedAtUtc).Take(200).ToListAsync(ct);
        return rows.Select(a => new LeaveApplicationDto(
            a.LeaveApplicationId, a.EmployeeId, a.Employee.FullName, a.LeaveTypeId, a.LeaveType.Name,
            a.FromDate, a.ToDate, a.TotalDays, a.IsHalfDay, a.Reason, a.Status, a.ApproverRemarks, a.AppliedAtUtc)).ToList();
    }

    public async Task<LeaveApplicationDto> ApplyLeaveAsync(Guid actingUserId, ApplyLeaveRequestDto request, CancellationToken ct = default)
    {
        await _permissions.EnsurePermissionAsync(actingUserId, PermissionCodes.LeaveAdd, ct);

        // Staff users without LEAVE.EDIT / LEAVE.APPROVE can only submit leave for their own linked Employee record
        var canApplyForOthers = await _permissions.HasPermissionAsync(actingUserId, PermissionCodes.LeaveEdit)
            || await _permissions.HasPermissionAsync(actingUserId, PermissionCodes.LeaveApprove);
        if (!canApplyForOthers)
        {
            var myEmpId = await _db.Employees.AsNoTracking()
                .Where(e => e.UserId == actingUserId && !e.IsDeleted)
                .Select(e => (Guid?)e.EmployeeId).FirstOrDefaultAsync(ct)
                ?? throw new DomainException("Your login is not linked to an Employee profile.");

            if (request.EmployeeId != myEmpId)
                throw new UnauthorizedOperationException("You can only submit leave applications for yourself.");
        }

        if (request.ToDate.Date < request.FromDate.Date)
            throw new ValidationException("Leave end date cannot be earlier than start date.");
        if (string.IsNullOrWhiteSpace(request.Reason))
            throw new ValidationException("Reason for leave is required.");

        var totalDays = request.IsHalfDay
            ? 0.5m
            : (decimal)((request.ToDate.Date - request.FromDate.Date).TotalDays + 1);

        var leaveType = await _db.LeaveTypes.FirstOrDefaultAsync(l => l.LeaveTypeId == request.LeaveTypeId, ct)
            ?? throw new EntityNotFoundException(nameof(LeaveType), request.LeaveTypeId);

        var emp = await _db.Employees.FirstOrDefaultAsync(e => e.EmployeeId == request.EmployeeId && !e.IsDeleted, ct)
            ?? throw new EntityNotFoundException(nameof(Employee), request.EmployeeId);

        return await _unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            // Prevent overlapping approved/pending leave requests
            var overlap = await _db.LeaveApplications.AnyAsync(a =>
                a.EmployeeId == request.EmployeeId &&
                (a.Status == ApprovalStatus.Pending || a.Status == ApprovalStatus.Approved) &&
                a.FromDate <= request.ToDate.Date && a.ToDate >= request.FromDate.Date, token);

            if (overlap)
                throw new DomainException("An overlapping pending or approved leave request already exists for these dates.");

            // Concurrency-safe balance reservation for paid leaves
            if (leaveType.IsPaid)
            {
                var bal = await _db.LeaveBalances.FirstOrDefaultAsync(
                    b => b.EmployeeId == request.EmployeeId && b.LeaveTypeId == request.LeaveTypeId && b.Year == request.FromDate.Year, token)
                    ?? throw new DomainException($"No {leaveType.Name} balance allocated for {request.FromDate.Year}.");

                if (bal.AvailableDays < totalDays)
                    throw new DomainException($"Insufficient {leaveType.Name} balance. Available: {bal.AvailableDays:0.##}, Requested: {totalDays:0.##}.");

                bal.PendingDays += totalDays;
                bal.UpdatedAtUtc = DateTime.UtcNow;
            }

            var app = new LeaveApplication
            {
                LeaveApplicationId = Guid.NewGuid(),
                EmployeeId = request.EmployeeId,
                LeaveTypeId = request.LeaveTypeId,
                FromDate = request.FromDate.Date,
                ToDate = request.ToDate.Date,
                TotalDays = totalDays,
                IsHalfDay = request.IsHalfDay,
                Reason = request.Reason.Trim(),
                Status = ApprovalStatus.Pending,
                AppliedAtUtc = DateTime.UtcNow
            };

            await _db.LeaveApplications.AddAsync(app, token);
            await _unitOfWork.SaveChangesAsync(token);

            await _audit.LogAsync(actingUserId, null, "LeaveApplied", ModuleCodes.Leave,
                nameof(LeaveApplication), app.LeaveApplicationId.ToString(), null,
                new { emp.EmployeeCode, leaveType.Code, app.FromDate, app.ToDate, app.TotalDays },
                $"Leave application submitted for '{emp.FullName}' ({leaveType.Name}, {totalDays} day(s)).", token);

            return new LeaveApplicationDto(app.LeaveApplicationId, app.EmployeeId, emp.FullName, app.LeaveTypeId, leaveType.Name,
                app.FromDate, app.ToDate, app.TotalDays, app.IsHalfDay, app.Reason, app.Status, app.ApproverRemarks, app.AppliedAtUtc);
        }, ct);
    }

    public async Task ReviewLeaveAsync(Guid actingUserId, Guid applicationId, bool approve, string? remarks, CancellationToken ct = default)
    {
        await _permissions.EnsurePermissionAsync(actingUserId, PermissionCodes.LeaveApprove, ct);

        await _unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var app = await _db.LeaveApplications
                .Include(a => a.LeaveType)
                .Include(a => a.Employee)
                .FirstOrDefaultAsync(a => a.LeaveApplicationId == applicationId, token)
                ?? throw new EntityNotFoundException(nameof(LeaveApplication), applicationId);

            if (app.Status != ApprovalStatus.Pending && app.Status != ApprovalStatus.ManagerApproved)
                throw new DomainException($"Leave application is already '{app.Status}'.");

            if (app.LeaveType.IsPaid)
            {
                var bal = await _db.LeaveBalances.FirstOrDefaultAsync(
                    b => b.EmployeeId == app.EmployeeId && b.LeaveTypeId == app.LeaveTypeId && b.Year == app.FromDate.Year, token);

                if (bal is not null)
                {
                    bal.PendingDays = Math.Max(0, bal.PendingDays - app.TotalDays);
                    if (approve)
                    {
                        bal.UsedDays += app.TotalDays;
                        await _db.LeaveTransactions.AddAsync(new LeaveTransaction
                        {
                            LeaveTransactionId = Guid.NewGuid(),
                            EmployeeId = app.EmployeeId,
                            LeaveTypeId = app.LeaveTypeId,
                            LeaveApplicationId = app.LeaveApplicationId,
                            TransactionType = "Debit",
                            DaysDelta = -app.TotalDays,
                            BalanceAfter = bal.AvailableDays,
                            Remarks = $"Approved leave {app.FromDate:yyyy-MM-dd} to {app.ToDate:yyyy-MM-dd}.",
                            CreatedAtUtc = DateTime.UtcNow,
                            CreatedBy = actingUserId
                        }, token);
                    }
                    bal.UpdatedAtUtc = DateTime.UtcNow;
                }
            }

            app.Status = approve ? ApprovalStatus.Approved : ApprovalStatus.Rejected;
            app.ManagerApprovedBy = actingUserId;
            app.ManagerApprovedAtUtc = DateTime.UtcNow;
            app.ApproverRemarks = remarks?.Trim();

            await _unitOfWork.SaveChangesAsync(token);

            await _notifications.CreateAsync(app.Employee.UserId, NotificationCategory.Leave,
                approve ? "Leave Approved" : "Leave Rejected",
                $"Your {app.LeaveType.Name} request ({app.FromDate:yyyy-MM-dd} to {app.ToDate:yyyy-MM-dd}) was {(approve ? "approved" : "rejected")}.",
                token);

            await _audit.LogAsync(actingUserId, null, approve ? "LeaveApproved" : "LeaveRejected", ModuleCodes.Leave,
                nameof(LeaveApplication), app.LeaveApplicationId.ToString(), null, new { app.Status, app.ApproverRemarks },
                $"{(approve ? "Approved" : "Rejected")} leave application for '{app.Employee.FullName}'.", token);
        }, ct);
    }

    public async Task CancelLeaveAsync(Guid actingUserId, Guid applicationId, string? remarks, CancellationToken ct = default)
    {
        await _permissions.EnsurePermissionAsync(actingUserId, PermissionCodes.LeaveAdd, ct);

        await _unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var app = await _db.LeaveApplications.Include(a => a.LeaveType)
                .FirstOrDefaultAsync(a => a.LeaveApplicationId == applicationId, token)
                ?? throw new EntityNotFoundException(nameof(LeaveApplication), applicationId);

            if (app.Status == ApprovalStatus.Cancelled || app.Status == ApprovalStatus.Rejected)
                throw new DomainException("Leave application cannot be cancelled in its current state.");

            if (app.LeaveType.IsPaid)
            {
                var bal = await _db.LeaveBalances.FirstOrDefaultAsync(
                    b => b.EmployeeId == app.EmployeeId && b.LeaveTypeId == app.LeaveTypeId && b.Year == app.FromDate.Year, token);
                if (bal is not null)
                {
                    if (app.Status == ApprovalStatus.Pending)
                        bal.PendingDays = Math.Max(0, bal.PendingDays - app.TotalDays);
                    else if (app.Status == ApprovalStatus.Approved)
                    {
                        bal.UsedDays = Math.Max(0, bal.UsedDays - app.TotalDays);
                        await _db.LeaveTransactions.AddAsync(new LeaveTransaction
                        {
                            LeaveTransactionId = Guid.NewGuid(),
                            EmployeeId = app.EmployeeId,
                            LeaveTypeId = app.LeaveTypeId,
                            LeaveApplicationId = app.LeaveApplicationId,
                            TransactionType = "CreditCancel",
                            DaysDelta = app.TotalDays,
                            BalanceAfter = bal.AvailableDays,
                            Remarks = remarks ?? "Cancelled approved leave.",
                            CreatedAtUtc = DateTime.UtcNow,
                            CreatedBy = actingUserId
                        }, token);
                    }
                    bal.UpdatedAtUtc = DateTime.UtcNow;
                }
            }

            app.Status = ApprovalStatus.Cancelled;
            app.ApproverRemarks = remarks?.Trim();
            await _unitOfWork.SaveChangesAsync(token);
        }, ct);
    }
}
