using AttendancePayroll.Domain.Constants;
using AttendancePayroll.Domain.Exceptions;
using AttendancePayroll.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace AttendancePayroll.Infrastructure.Security;

/// <summary>
/// Multi-tenant company isolation helper:
/// - Developer Admin (Super Admin) => returns null (unrestricted access across all organizations).
/// - Company Admin / HR / Payroll Manager / Staff => strictly scoped to their linked Employee's CompanyId.
/// </summary>
public static class CompanyScopeHelper
{
    public static async Task<Guid?> ResolveCompanyIdAsync(AttendancePayrollDbContext db, Guid actingUserId, CancellationToken ct = default)
    {
        var isSuperAdmin = await db.UserRoles.AsNoTracking()
            .AnyAsync(ur => ur.UserId == actingUserId && ur.RoleId == SystemRoles.DeveloperAdminRoleId, ct);

        if (isSuperAdmin)
            return null;

        var companyId = await db.Employees.AsNoTracking()
            .Where(e => e.UserId == actingUserId && !e.IsDeleted)
            .Select(e => (Guid?)e.CompanyId)
            .FirstOrDefaultAsync(ct);

        // Return Guid.Empty if non-SuperAdmin is not linked to any company (matches zero records cleanly)
        return companyId ?? Guid.Empty;
    }

    public static async Task EnsureSameCompanyAsync(AttendancePayrollDbContext db, Guid actingUserId, Guid targetCompanyId, CancellationToken ct = default)
    {
        var scope = await ResolveCompanyIdAsync(db, actingUserId, ct);
        if (scope.HasValue && scope.Value != targetCompanyId)
            throw new UnauthorizedOperationException("Access denied. You can only access or modify records belonging to your own organization.");
    }

    public static async Task EnsureSuperAdminAsync(AttendancePayrollDbContext db, Guid actingUserId, string actionDescription, CancellationToken ct = default)
    {
        var scope = await ResolveCompanyIdAsync(db, actingUserId, ct);
        if (scope.HasValue)
            throw new UnauthorizedOperationException($"Access denied. Only Super Admin (Developer Admin) can {actionDescription}.");
    }
}
