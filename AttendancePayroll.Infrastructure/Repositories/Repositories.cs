using AttendancePayroll.Application.DTOs;
using AttendancePayroll.Application.Interfaces;
using AttendancePayroll.Domain.Constants;
using AttendancePayroll.Domain.Entities;
using AttendancePayroll.Domain.Enums;
using AttendancePayroll.Domain.Exceptions;
using AttendancePayroll.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace AttendancePayroll.Infrastructure.Repositories;

public sealed class UserRepository : IUserRepository
{
    private readonly AttendancePayrollDbContext _db;

    public UserRepository(AttendancePayrollDbContext db) => _db = db;

    public async Task<User?> GetByIdAsync(Guid userId, bool includeRoles = false, bool includePermissions = false, CancellationToken ct = default)
    {
        IQueryable<User> q = _db.Users;
        if (includeRoles)
        {
            q = q.Include(u => u.UserRoles).ThenInclude(ur => ur.Role).ThenInclude(r => r.RolePermissions).ThenInclude(rp => rp.Permission);
        }
        if (includePermissions)
        {
            q = q.Include(u => u.UserPermissions).ThenInclude(up => up.Permission);
        }
        return await q.FirstOrDefaultAsync(u => u.UserId == userId, ct);
    }

    public async Task<User?> GetByUsernameAsync(string username, bool includeRoles = false, bool includePermissions = false, CancellationToken ct = default)
    {
        var normalized = username.Trim().ToUpperInvariant();
        IQueryable<User> q = _db.Users;
        if (includeRoles)
        {
            q = q.Include(u => u.UserRoles).ThenInclude(ur => ur.Role).ThenInclude(r => r.RolePermissions).ThenInclude(rp => rp.Permission);
        }
        if (includePermissions)
        {
            q = q.Include(u => u.UserPermissions).ThenInclude(up => up.Permission);
        }
        return await q.FirstOrDefaultAsync(u => u.NormalizedUsername == normalized, ct);
    }

    public async Task<bool> ExistsByUsernameAsync(string username, Guid? excludeUserId = null, CancellationToken ct = default)
    {
        var normalized = username.Trim().ToUpperInvariant();
        return await _db.Users.AnyAsync(
            u => u.NormalizedUsername == normalized && (!excludeUserId.HasValue || u.UserId != excludeUserId.Value),
            ct);
    }

    public async Task<bool> AnyDeveloperAdminExistsAsync(CancellationToken ct = default)
    {
        return await _db.Users.AnyAsync(
            u => u.IsProtectedSystemAccount || u.UserRoles.Any(ur => ur.RoleId == SystemRoles.DeveloperAdminRoleId),
            ct);
    }

    public async Task<PagedResult<User>> QueryAsync(UserQueryDto query, CancellationToken ct = default)
    {
        IQueryable<User> q = _db.Users
            .AsNoTracking()
            .Include(u => u.UserRoles)
            .ThenInclude(ur => ur.Role);

        if (!string.IsNullOrWhiteSpace(query.SearchTerm))
        {
            var term = query.SearchTerm.Trim().ToLower();
            q = q.Where(u =>
                u.Username.ToLower().Contains(term) ||
                u.FullName.ToLower().Contains(term) ||
                u.Email.ToLower().Contains(term) ||
                (u.Mobile != null && u.Mobile.ToLower().Contains(term)));
        }

        if (query.RoleId.HasValue && query.RoleId.Value != Guid.Empty)
        {
            q = q.Where(u => u.UserRoles.Any(ur => ur.RoleId == query.RoleId.Value));
        }

        if (query.IsActive.HasValue)
        {
            q = q.Where(u => u.IsActive == query.IsActive.Value);
        }

        if (query.IsLocked.HasValue)
        {
            q = q.Where(u => u.IsLocked == query.IsLocked.Value);
        }

        var totalCount = await q.CountAsync(ct);

        q = (query.SortBy?.ToLowerInvariant(), query.SortDescending) switch
        {
            ("username", false) => q.OrderBy(u => u.Username),
            ("username", true) => q.OrderByDescending(u => u.Username),
            ("fullname", false) => q.OrderBy(u => u.FullName),
            ("fullname", true) => q.OrderByDescending(u => u.FullName),
            ("email", false) => q.OrderBy(u => u.Email),
            ("email", true) => q.OrderByDescending(u => u.Email),
            ("lastloginatutc", false) => q.OrderBy(u => u.LastLoginAtUtc),
            ("lastloginatutc", true) => q.OrderByDescending(u => u.LastLoginAtUtc),
            (_, false) => q.OrderBy(u => u.CreatedAtUtc),
            _ => q.OrderByDescending(u => u.CreatedAtUtc)
        };

        var page = Math.Max(1, query.PageNumber);
        var size = Math.Clamp(query.PageSize, 5, 200);
        var items = await q.Skip((page - 1) * size).Take(size).ToListAsync(ct);

        return new PagedResult<User>(items, totalCount, page, size);
    }

    public async Task<IReadOnlyList<User>> GetAllBriefAsync(CancellationToken ct = default)
    {
        return await _db.Users
            .AsNoTracking()
            .Include(u => u.UserRoles)
            .ThenInclude(ur => ur.Role)
            .OrderBy(u => u.Username)
            .ToListAsync(ct);
    }

    public async Task<(int Total, int Active, int Inactive, int Locked)> GetCountsAsync(CancellationToken ct = default)
    {
        var total = await _db.Users.CountAsync(ct);
        var active = await _db.Users.CountAsync(u => u.IsActive, ct);
        var inactive = total - active;
        var locked = await _db.Users.CountAsync(u => u.IsLocked, ct);
        return (total, active, inactive, locked);
    }

    public async Task AddAsync(User user, CancellationToken ct = default) =>
        await _db.Users.AddAsync(user, ct);

    public void Update(User user) => _db.Users.Update(user);

    public async Task ReplaceUserRolesAsync(Guid userId, IEnumerable<Guid> roleIds, Guid? assignedBy, CancellationToken ct = default)
    {
        var existing = await _db.UserRoles.Where(ur => ur.UserId == userId).ToListAsync(ct);
        _db.UserRoles.RemoveRange(existing);

        var now = DateTime.UtcNow;
        foreach (var rid in roleIds.Distinct())
        {
            await _db.UserRoles.AddAsync(new UserRole
            {
                UserId = userId,
                RoleId = rid,
                AssignedAtUtc = now,
                AssignedBy = assignedBy
            }, ct);
        }
    }

    public async Task UpsertUserPermissionOverridesAsync(Guid userId, IEnumerable<UserPermission> overrides, CancellationToken ct = default)
    {
        var existing = await _db.UserPermissions.Where(up => up.UserId == userId).ToListAsync(ct);
        var existingByPerm = existing.ToDictionary(up => up.PermissionId);

        foreach (var item in overrides)
        {
            if (item.OverrideState == PermissionOverrideState.Inherit)
            {
                if (existingByPerm.TryGetValue(item.PermissionId, out var toRemove))
                {
                    _db.UserPermissions.Remove(toRemove);
                }
            }
            else
            {
                if (existingByPerm.TryGetValue(item.PermissionId, out var current))
                {
                    current.OverrideState = item.OverrideState;
                    current.UpdatedAtUtc = item.UpdatedAtUtc;
                    current.UpdatedBy = item.UpdatedBy;
                    _db.UserPermissions.Update(current);
                }
                else
                {
                    await _db.UserPermissions.AddAsync(item, ct);
                }
            }
        }
    }
}

public sealed class RoleRepository : IRoleRepository
{
    private readonly AttendancePayrollDbContext _db;

    public RoleRepository(AttendancePayrollDbContext db) => _db = db;

    public async Task<Role?> GetByIdAsync(Guid roleId, bool includePermissions = false, bool includeUsers = false, CancellationToken ct = default)
    {
        IQueryable<Role> q = _db.Roles;
        if (includePermissions)
            q = q.Include(r => r.RolePermissions).ThenInclude(rp => rp.Permission);
        if (includeUsers)
            q = q.Include(r => r.UserRoles).ThenInclude(ur => ur.User);
        return await q.FirstOrDefaultAsync(r => r.RoleId == roleId, ct);
    }

    public async Task<Role?> GetByNameAsync(string name, CancellationToken ct = default)
    {
        var norm = name.Trim().ToUpperInvariant();
        return await _db.Roles.FirstOrDefaultAsync(r => r.NormalizedName == norm, ct);
    }

    public async Task<bool> ExistsByNameAsync(string name, Guid? excludeRoleId = null, CancellationToken ct = default)
    {
        var norm = name.Trim().ToUpperInvariant();
        return await _db.Roles.AnyAsync(
            r => r.NormalizedName == norm && (!excludeRoleId.HasValue || r.RoleId != excludeRoleId.Value),
            ct);
    }

    public async Task<IReadOnlyList<Role>> GetAllAsync(string? searchTerm = null, bool activeOnly = false, CancellationToken ct = default)
    {
        IQueryable<Role> q = _db.Roles
            .AsNoTracking()
            .Include(r => r.UserRoles)
            .Include(r => r.RolePermissions);

        if (activeOnly)
            q = q.Where(r => r.IsActive);

        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            var term = searchTerm.Trim().ToLower();
            q = q.Where(r => r.Name.ToLower().Contains(term) || (r.Description != null && r.Description.ToLower().Contains(term)));
        }

        return await q.OrderByDescending(r => r.IsSystemRole).ThenBy(r => r.Name).ToListAsync(ct);
    }

    public Task<int> GetTotalCountAsync(CancellationToken ct = default) => _db.Roles.CountAsync(ct);

    public async Task<IReadOnlyList<Guid>> GetUserIdsInRoleAsync(Guid roleId, CancellationToken ct = default)
    {
        return await _db.UserRoles
            .Where(ur => ur.RoleId == roleId)
            .Select(ur => ur.UserId)
            .Distinct()
            .ToListAsync(ct);
    }

    public Task<int> GetActiveUserCountInRoleAsync(Guid roleId, CancellationToken ct = default)
    {
        return _db.UserRoles.CountAsync(ur => ur.RoleId == roleId && ur.User.IsActive, ct);
    }

    public async Task AddAsync(Role role, CancellationToken ct = default) => await _db.Roles.AddAsync(role, ct);
    public void Update(Role role) => _db.Roles.Update(role);
    public void Remove(Role role) => _db.Roles.Remove(role);

    public async Task ReplaceRolePermissionsAsync(Guid roleId, IEnumerable<Guid> permissionIds, Guid? assignedBy, CancellationToken ct = default)
    {
        var existing = await _db.RolePermissions.Where(rp => rp.RoleId == roleId).ToListAsync(ct);
        _db.RolePermissions.RemoveRange(existing);

        var now = DateTime.UtcNow;
        foreach (var pid in permissionIds.Distinct())
        {
            await _db.RolePermissions.AddAsync(new RolePermission
            {
                RoleId = roleId,
                PermissionId = pid,
                AssignedAtUtc = now,
                AssignedBy = assignedBy
            }, ct);
        }
    }
}

public sealed class PermissionRepository : IPermissionRepository
{
    private readonly AttendancePayrollDbContext _db;

    public PermissionRepository(AttendancePayrollDbContext db) => _db = db;

    public async Task<IReadOnlyList<Permission>> GetAllAsync(CancellationToken ct = default) =>
        await _db.Permissions.AsNoTracking().OrderBy(p => p.DisplayOrder).ThenBy(p => p.Code).ToListAsync(ct);

    public async Task<IReadOnlyList<Permission>> GetByIdsAsync(IEnumerable<Guid> permissionIds, CancellationToken ct = default)
    {
        var idSet = permissionIds.Distinct().ToList();
        return await _db.Permissions.AsNoTracking().Where(p => idSet.Contains(p.PermissionId)).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Guid>> GetRolePermissionIdsAsync(Guid roleId, CancellationToken ct = default) =>
        await _db.RolePermissions.AsNoTracking().Where(rp => rp.RoleId == roleId).Select(rp => rp.PermissionId).ToListAsync(ct);

    public async Task<IReadOnlyList<UserPermission>> GetUserPermissionOverridesAsync(Guid userId, CancellationToken ct = default) =>
        await _db.UserPermissions.AsNoTracking().Where(up => up.UserId == userId).ToListAsync(ct);
}

public sealed class LoginHistoryRepository : ILoginHistoryRepository
{
    private readonly AttendancePayrollDbContext _db;

    public LoginHistoryRepository(AttendancePayrollDbContext db) => _db = db;

    public async Task AddAsync(LoginHistory entry, CancellationToken ct = default) =>
        await _db.LoginHistory.AddAsync(entry, ct);

    public Task<LoginHistory?> GetByIdAsync(Guid loginHistoryId, CancellationToken ct = default) =>
        _db.LoginHistory.FirstOrDefaultAsync(lh => lh.LoginHistoryId == loginHistoryId, ct);

    public async Task<PagedResult<LoginHistory>> QueryAsync(LoginHistoryFilterDto filter, CancellationToken ct = default)
    {
        IQueryable<LoginHistory> q = _db.LoginHistory.AsNoTracking().Include(lh => lh.User);

        if (filter.UserId.HasValue && filter.UserId.Value != Guid.Empty)
            q = q.Where(lh => lh.UserId == filter.UserId.Value);

        if (!string.IsNullOrWhiteSpace(filter.UsernameSearch))
        {
            var term = filter.UsernameSearch.Trim().ToLower();
            q = q.Where(lh => lh.AttemptedUsername.ToLower().Contains(term) || (lh.User != null && lh.User.Username.ToLower().Contains(term)));
        }

        if (filter.FromUtc.HasValue)
            q = q.Where(lh => lh.LoginTimeUtc >= filter.FromUtc.Value);

        if (filter.ToUtc.HasValue)
            q = q.Where(lh => lh.LoginTimeUtc <= filter.ToUtc.Value);

        if (filter.SuccessOnly.HasValue)
            q = q.Where(lh => lh.Success == filter.SuccessOnly.Value);

        var total = await q.CountAsync(ct);
        var page = Math.Max(1, filter.PageNumber);
        var size = Math.Clamp(filter.PageSize, 5, 200);

        var items = await q
            .OrderByDescending(lh => lh.LoginTimeUtc)
            .Skip((page - 1) * size)
            .Take(size)
            .ToListAsync(ct);

        return new PagedResult<LoginHistory>(items, total, page, size);
    }

    public async Task<IReadOnlyList<LoginHistory>> GetRecentAsync(int count, CancellationToken ct = default) =>
        await _db.LoginHistory.AsNoTracking()
            .Include(lh => lh.User)
            .OrderByDescending(lh => lh.LoginTimeUtc)
            .Take(count)
            .ToListAsync(ct);

    public Task<int> GetSuccessfulLoginsCountSinceAsync(DateTime sinceUtc, CancellationToken ct = default) =>
        _db.LoginHistory.CountAsync(lh => lh.Success && lh.LoginTimeUtc >= sinceUtc, ct);
}

public sealed class AuditLogRepository : IAuditLogRepository
{
    private readonly AttendancePayrollDbContext _db;

    public AuditLogRepository(AttendancePayrollDbContext db) => _db = db;

    public async Task AddAsync(AuditLog entry, CancellationToken ct = default) =>
        await _db.AuditLogs.AddAsync(entry, ct);

    public async Task<PagedResult<AuditLog>> QueryAsync(AuditLogFilterDto filter, CancellationToken ct = default)
    {
        var q = BuildFilteredQuery(filter);
        var total = await q.CountAsync(ct);
        var page = Math.Max(1, filter.PageNumber);
        var size = Math.Clamp(filter.PageSize, 5, 200);

        var items = await q
            .OrderByDescending(a => a.CreatedAtUtc)
            .Skip((page - 1) * size)
            .Take(size)
            .ToListAsync(ct);

        return new PagedResult<AuditLog>(items, total, page, size);
    }

    public async Task<IReadOnlyList<AuditLog>> QueryAllForExportAsync(AuditLogFilterDto filter, CancellationToken ct = default)
    {
        return await BuildFilteredQuery(filter)
            .OrderByDescending(a => a.CreatedAtUtc)
            .Take(10_000)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<AuditLog>> GetRecentAsync(int count, string? moduleFilter = null, CancellationToken ct = default)
    {
        IQueryable<AuditLog> q = _db.AuditLogs.AsNoTracking().Include(a => a.User);
        if (!string.IsNullOrWhiteSpace(moduleFilter))
            q = q.Where(a => a.Module == moduleFilter);
        return await q.OrderByDescending(a => a.CreatedAtUtc).Take(count).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<string>> GetDistinctModulesAsync(CancellationToken ct = default) =>
        await _db.AuditLogs.AsNoTracking().Select(a => a.Module).Distinct().OrderBy(m => m).ToListAsync(ct);

    public async Task<IReadOnlyList<string>> GetDistinctActionsAsync(CancellationToken ct = default) =>
        await _db.AuditLogs.AsNoTracking().Select(a => a.Action).Distinct().OrderBy(a => a).ToListAsync(ct);

    private IQueryable<AuditLog> BuildFilteredQuery(AuditLogFilterDto filter)
    {
        IQueryable<AuditLog> q = _db.AuditLogs.AsNoTracking().Include(a => a.User);

        if (filter.FromUtc.HasValue)
            q = q.Where(a => a.CreatedAtUtc >= filter.FromUtc.Value);

        if (filter.ToUtc.HasValue)
            q = q.Where(a => a.CreatedAtUtc <= filter.ToUtc.Value);

        if (filter.UserId.HasValue && filter.UserId.Value != Guid.Empty)
            q = q.Where(a => a.UserId == filter.UserId.Value);

        if (!string.IsNullOrWhiteSpace(filter.Module))
            q = q.Where(a => a.Module == filter.Module);

        if (!string.IsNullOrWhiteSpace(filter.Action))
            q = q.Where(a => a.Action == filter.Action);

        if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
        {
            var term = filter.SearchTerm.Trim().ToLower();
            q = q.Where(a =>
                a.Description.ToLower().Contains(term) ||
                a.Action.ToLower().Contains(term) ||
                a.Module.ToLower().Contains(term) ||
                a.EntityName.ToLower().Contains(term) ||
                (a.Username != null && a.Username.ToLower().Contains(term)));
        }

        return q;
    }
}

public sealed class SystemSettingRepository : ISystemSettingRepository
{
    private readonly AttendancePayrollDbContext _db;

    public SystemSettingRepository(AttendancePayrollDbContext db) => _db = db;

    public async Task<IReadOnlyList<SystemSetting>> GetAllAsync(CancellationToken ct = default) =>
        await _db.SystemSettings.AsNoTracking().OrderBy(s => s.Category).ThenBy(s => s.DisplayName).ToListAsync(ct);

    public Task<SystemSetting?> GetByKeyAsync(string key, CancellationToken ct = default) =>
        _db.SystemSettings.FirstOrDefaultAsync(s => s.SettingKey == key, ct);

    public void Update(SystemSetting setting) => _db.SystemSettings.Update(setting);
}

public sealed class EfUnitOfWork : IUnitOfWork
{
    private readonly AttendancePayrollDbContext _db;

    public EfUnitOfWork(AttendancePayrollDbContext db) => _db = db;

    public async Task<int> SaveChangesAsync(CancellationToken ct = default)
    {
        try
        {
            return await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            throw new ConcurrencyException($"The record was modified by another operation. Please refresh and try again. ({ex.Message})");
        }
    }

    public async Task ExecuteInTransactionAsync(Func<CancellationToken, Task> action, CancellationToken ct = default)
    {
        if (_db.Database.CurrentTransaction is not null || !_db.Database.IsRelational())
        {
            await action(ct);
            return;
        }

        var strategy = _db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await _db.Database.BeginTransactionAsync(ct);
            try
            {
                await action(ct);
                await tx.CommitAsync(ct);
            }
            catch
            {
                await tx.RollbackAsync(ct);
                throw;
            }
        });
    }

    public async Task<T> ExecuteInTransactionAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken ct = default)
    {
        if (_db.Database.CurrentTransaction is not null || !_db.Database.IsRelational())
        {
            return await action(ct);
        }

        var strategy = _db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await _db.Database.BeginTransactionAsync(ct);
            try
            {
                var result = await action(ct);
                await tx.CommitAsync(ct);
                return result;
            }
            catch
            {
                await tx.RollbackAsync(ct);
                throw;
            }
        });
    }
}
