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

public sealed class ShiftService : IShiftService
{
    private readonly AttendancePayrollDbContext _db;
    private readonly IPermissionService _permissions;
    private readonly IAuditLogService _audit;

    public ShiftService(AttendancePayrollDbContext db, IPermissionService permissions, IAuditLogService audit)
    {
        _db = db;
        _permissions = permissions;
        _audit = audit;
    }

    public async Task<IReadOnlyList<ShiftDefinitionDto>> GetShiftsAsync(Guid actingUserId, Guid? companyId = null, CancellationToken ct = default)
    {
        await _permissions.EnsurePermissionAsync(actingUserId, PermissionCodes.ShiftView, ct);
        var scope = await CompanyScopeHelper.ResolveCompanyIdAsync(_db, actingUserId, ct);
        var q = _db.ShiftDefinitions.AsNoTracking().AsQueryable();
        if (scope.HasValue)
            q = q.Where(s => s.CompanyId == scope.Value);
        else if (companyId.HasValue && companyId.Value != Guid.Empty)
            q = q.Where(s => s.CompanyId == companyId.Value);

        return await q.OrderBy(s => s.ShiftName)
            .Select(s => new ShiftDefinitionDto(
                s.ShiftId, s.CompanyId, s.ShiftName, s.ShiftCode, s.ShiftType,
                s.StartTime, s.EndTime, s.BreakStart, s.BreakEnd,
                s.TotalWorkingHours, s.HalfDayHours, s.GracePeriodMinutes,
                s.LateThresholdMinutes, s.EarlyDepartureThresholdMinutes, s.IsOvernightShift,
                s.OvertimeEligible, s.OvertimeMinimumMinutes, s.WeeklyOffDays, s.IsActive))
            .ToListAsync(ct);
    }

    public async Task<ShiftDefinitionDto> SaveShiftAsync(Guid actingUserId, SaveShiftRequestDto request, CancellationToken ct = default)
    {
        var isNew = !request.ShiftId.HasValue || request.ShiftId.Value == Guid.Empty;
        await _permissions.EnsurePermissionAsync(actingUserId, isNew ? PermissionCodes.ShiftAdd : PermissionCodes.ShiftEdit, ct);

        if (string.IsNullOrWhiteSpace(request.ShiftName) || string.IsNullOrWhiteSpace(request.ShiftCode))
            throw new ValidationException("Shift Name and Shift Code are required.");

        var code = request.ShiftCode.Trim().ToUpperInvariant();
        ShiftDefinition entity;
        if (isNew)
        {
            if (await _db.ShiftDefinitions.AnyAsync(s => s.CompanyId == request.CompanyId && s.ShiftCode == code, ct))
                throw new ValidationException($"Shift code '{code}' already exists.");
            entity = new ShiftDefinition { ShiftId = Guid.NewGuid(), CompanyId = request.CompanyId, CreatedAtUtc = DateTime.UtcNow };
            await _db.ShiftDefinitions.AddAsync(entity, ct);
        }
        else
        {
            entity = await _db.ShiftDefinitions.FirstOrDefaultAsync(s => s.ShiftId == request.ShiftId!.Value, ct)
                ?? throw new EntityNotFoundException(nameof(ShiftDefinition), request.ShiftId!.Value);
            entity.UpdatedAtUtc = DateTime.UtcNow;
        }

        entity.ShiftName = request.ShiftName.Trim();
        entity.ShiftCode = code;
        entity.ShiftType = request.ShiftType;
        entity.StartTime = request.StartTime;
        entity.EndTime = request.EndTime;
        entity.BreakStart = request.BreakStart;
        entity.BreakEnd = request.BreakEnd;
        entity.TotalWorkingHours = request.TotalWorkingHours;
        entity.HalfDayHours = request.HalfDayHours;
        entity.GracePeriodMinutes = request.GracePeriodMinutes;
        entity.LateThresholdMinutes = request.LateThresholdMinutes;
        entity.EarlyDepartureThresholdMinutes = request.EarlyDepartureThresholdMinutes;
        // Automatically detect overnight shift when EndTime <= StartTime
        entity.IsOvernightShift = request.IsOvernightShift || request.EndTime <= request.StartTime;
        entity.OvertimeEligible = request.OvertimeEligible;
        entity.OvertimeMinimumMinutes = request.OvertimeMinimumMinutes;
        entity.WeeklyOffDays = string.IsNullOrWhiteSpace(request.WeeklyOffDays) ? "Sunday" : request.WeeklyOffDays.Trim();
        entity.IsActive = request.IsActive;

        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(actingUserId, null, isNew ? "ShiftCreated" : "ShiftUpdated", ModuleCodes.Shifts,
            nameof(ShiftDefinition), entity.ShiftId.ToString(), null, new { entity.ShiftCode, entity.ShiftName, entity.IsOvernightShift },
            $"{(isNew ? "Created" : "Updated")} shift '{entity.ShiftName}'.", ct);

        return new ShiftDefinitionDto(
            entity.ShiftId, entity.CompanyId, entity.ShiftName, entity.ShiftCode, entity.ShiftType,
            entity.StartTime, entity.EndTime, entity.BreakStart, entity.BreakEnd,
            entity.TotalWorkingHours, entity.HalfDayHours, entity.GracePeriodMinutes,
            entity.LateThresholdMinutes, entity.EarlyDepartureThresholdMinutes, entity.IsOvernightShift,
            entity.OvertimeEligible, entity.OvertimeMinimumMinutes, entity.WeeklyOffDays, entity.IsActive);
    }

    public async Task<IReadOnlyList<ShiftAssignmentDto>> GetAssignmentsAsync(Guid actingUserId, Guid? employeeId = null, CancellationToken ct = default)
    {
        await _permissions.EnsurePermissionAsync(actingUserId, PermissionCodes.ShiftView, ct);
        var q = _db.ShiftAssignments.AsNoTracking()
            .Include(a => a.Shift)
            .Include(a => a.Employee)
            .Include(a => a.Department)
            .Include(a => a.Branch)
            .AsQueryable();

        if (employeeId.HasValue && employeeId.Value != Guid.Empty)
            q = q.Where(a => a.EmployeeId == employeeId.Value);

        var rows = await q.OrderByDescending(a => a.EffectiveFrom).Take(200).ToListAsync(ct);
        return rows.Select(a => new ShiftAssignmentDto(
            a.ShiftAssignmentId, a.ShiftId, a.Shift.ShiftName,
            a.EmployeeId, a.Employee?.FullName,
            a.DepartmentId, a.Department?.DepartmentName,
            a.BranchId, a.Branch?.BranchName,
            a.EffectiveFrom, a.EffectiveTo, a.ApprovalStatus, a.Remarks)).ToList();
    }

    public async Task<ShiftAssignmentDto> AssignShiftAsync(Guid actingUserId, AssignShiftRequestDto request, CancellationToken ct = default)
    {
        await _permissions.EnsurePermissionAsync(actingUserId, PermissionCodes.ShiftAssign, ct);

        if (!request.EmployeeId.HasValue && !request.DepartmentId.HasValue && !request.BranchId.HasValue)
            throw new ValidationException("Select an Employee, Department, or Branch for shift assignment.");

        var shift = await _db.ShiftDefinitions.FirstOrDefaultAsync(s => s.ShiftId == request.ShiftId, ct)
            ?? throw new EntityNotFoundException(nameof(ShiftDefinition), request.ShiftId);

        var assignment = new ShiftAssignment
        {
            ShiftAssignmentId = Guid.NewGuid(),
            ShiftId = request.ShiftId,
            EmployeeId = request.EmployeeId,
            DepartmentId = request.DepartmentId,
            BranchId = request.BranchId,
            EffectiveFrom = request.EffectiveFrom.Date,
            EffectiveTo = request.EffectiveTo?.Date,
            ApprovalStatus = ApprovalStatus.Approved,
            ApprovedBy = actingUserId,
            Remarks = request.Remarks?.Trim(),
            CreatedAtUtc = DateTime.UtcNow,
            CreatedBy = actingUserId
        };

        await _db.ShiftAssignments.AddAsync(assignment, ct);
        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(actingUserId, null, "ShiftAssigned", ModuleCodes.Shifts,
            nameof(ShiftAssignment), assignment.ShiftAssignmentId.ToString(), null,
            new { shift.ShiftName, assignment.EmployeeId, assignment.DepartmentId, assignment.BranchId, assignment.EffectiveFrom },
            $"Assigned shift '{shift.ShiftName}' effective {assignment.EffectiveFrom:yyyy-MM-dd}.", ct);

        return new ShiftAssignmentDto(assignment.ShiftAssignmentId, shift.ShiftId, shift.ShiftName,
            assignment.EmployeeId, null, assignment.DepartmentId, null, assignment.BranchId, null,
            assignment.EffectiveFrom, assignment.EffectiveTo, assignment.ApprovalStatus, assignment.Remarks);
    }

    /// <summary>
    /// Resolves effective shift by precedence: Employee-specific -> Department-specific -> Branch-specific -> Company default.
    /// </summary>
    public async Task<ShiftDefinition?> ResolveEffectiveShiftAsync(Guid employeeId, DateTime date, CancellationToken ct = default)
    {
        var day = date.Date;
        var emp = await _db.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.EmployeeId == employeeId, ct);
        if (emp is null) return null;

        // 1. Employee-level assignment
        var empShift = await _db.ShiftAssignments.AsNoTracking()
            .Include(a => a.Shift)
            .Where(a => a.EmployeeId == employeeId && a.ApprovalStatus == ApprovalStatus.Approved &&
                        a.EffectiveFrom <= day && (a.EffectiveTo == null || a.EffectiveTo >= day))
            .OrderByDescending(a => a.EffectiveFrom)
            .Select(a => a.Shift)
            .FirstOrDefaultAsync(ct);
        if (empShift is not null) return empShift;

        // 2. Department-level assignment
        var deptShift = await _db.ShiftAssignments.AsNoTracking()
            .Include(a => a.Shift)
            .Where(a => a.DepartmentId == emp.DepartmentId && a.EmployeeId == null && a.ApprovalStatus == ApprovalStatus.Approved &&
                        a.EffectiveFrom <= day && (a.EffectiveTo == null || a.EffectiveTo >= day))
            .OrderByDescending(a => a.EffectiveFrom)
            .Select(a => a.Shift)
            .FirstOrDefaultAsync(ct);
        if (deptShift is not null) return deptShift;

        // 3. Branch-level assignment
        var branchShift = await _db.ShiftAssignments.AsNoTracking()
            .Include(a => a.Shift)
            .Where(a => a.BranchId == emp.BranchId && a.DepartmentId == null && a.EmployeeId == null && a.ApprovalStatus == ApprovalStatus.Approved &&
                        a.EffectiveFrom <= day && (a.EffectiveTo == null || a.EffectiveTo >= day))
            .OrderByDescending(a => a.EffectiveFrom)
            .Select(a => a.Shift)
            .FirstOrDefaultAsync(ct);
        if (branchShift is not null) return branchShift;

        // 4. First active shift for the employee's company
        return await _db.ShiftDefinitions.AsNoTracking()
            .Where(s => s.CompanyId == emp.CompanyId && s.IsActive)
            .OrderBy(s => s.ShiftCode)
            .FirstOrDefaultAsync(ct);
    }
}
