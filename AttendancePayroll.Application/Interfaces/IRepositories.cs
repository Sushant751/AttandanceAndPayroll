using AttendancePayroll.Application.DTOs;
using AttendancePayroll.Domain.Entities;

namespace AttendancePayroll.Application.Interfaces;

public interface IUserRepository
{
    Task<User?> GetByIdAsync(Guid userId, bool includeRoles = false, bool includePermissions = false, CancellationToken ct = default);
    Task<User?> GetByUsernameAsync(string username, bool includeRoles = false, bool includePermissions = false, CancellationToken ct = default);
    Task<bool> ExistsByUsernameAsync(string username, Guid? excludeUserId = null, CancellationToken ct = default);
    Task<bool> AnyDeveloperAdminExistsAsync(CancellationToken ct = default);
    Task<PagedResult<User>> QueryAsync(UserQueryDto query, CancellationToken ct = default);
    Task<IReadOnlyList<User>> GetAllBriefAsync(CancellationToken ct = default);
    Task<(int Total, int Active, int Inactive, int Locked)> GetCountsAsync(CancellationToken ct = default);
    Task AddAsync(User user, CancellationToken ct = default);
    void Update(User user);
    Task ReplaceUserRolesAsync(Guid userId, IEnumerable<Guid> roleIds, Guid? assignedBy, CancellationToken ct = default);
    Task UpsertUserPermissionOverridesAsync(Guid userId, IEnumerable<UserPermission> overrides, CancellationToken ct = default);
}

public interface IRoleRepository
{
    Task<Role?> GetByIdAsync(Guid roleId, bool includePermissions = false, bool includeUsers = false, CancellationToken ct = default);
    Task<Role?> GetByNameAsync(string name, CancellationToken ct = default);
    Task<bool> ExistsByNameAsync(string name, Guid? excludeRoleId = null, CancellationToken ct = default);
    Task<IReadOnlyList<Role>> GetAllAsync(string? searchTerm = null, bool activeOnly = false, CancellationToken ct = default);
    Task<int> GetTotalCountAsync(CancellationToken ct = default);
    Task<IReadOnlyList<Guid>> GetUserIdsInRoleAsync(Guid roleId, CancellationToken ct = default);
    Task<int> GetActiveUserCountInRoleAsync(Guid roleId, CancellationToken ct = default);
    Task AddAsync(Role role, CancellationToken ct = default);
    void Update(Role role);
    void Remove(Role role);
    Task ReplaceRolePermissionsAsync(Guid roleId, IEnumerable<Guid> permissionIds, Guid? assignedBy, CancellationToken ct = default);
}

public interface IPermissionRepository
{
    Task<IReadOnlyList<Permission>> GetAllAsync(CancellationToken ct = default);
    Task<IReadOnlyList<Permission>> GetByIdsAsync(IEnumerable<Guid> permissionIds, CancellationToken ct = default);
    Task<IReadOnlyList<Guid>> GetRolePermissionIdsAsync(Guid roleId, CancellationToken ct = default);
    Task<IReadOnlyList<UserPermission>> GetUserPermissionOverridesAsync(Guid userId, CancellationToken ct = default);
}

public interface ILoginHistoryRepository
{
    Task AddAsync(LoginHistory entry, CancellationToken ct = default);
    Task<LoginHistory?> GetByIdAsync(Guid loginHistoryId, CancellationToken ct = default);
    Task<PagedResult<LoginHistory>> QueryAsync(LoginHistoryFilterDto filter, CancellationToken ct = default);
    Task<IReadOnlyList<LoginHistory>> GetRecentAsync(int count, CancellationToken ct = default);
    Task<int> GetSuccessfulLoginsCountSinceAsync(DateTime sinceUtc, CancellationToken ct = default);
}

public interface IAuditLogRepository
{
    Task AddAsync(AuditLog entry, CancellationToken ct = default);
    Task<PagedResult<AuditLog>> QueryAsync(AuditLogFilterDto filter, CancellationToken ct = default);
    Task<IReadOnlyList<AuditLog>> QueryAllForExportAsync(AuditLogFilterDto filter, CancellationToken ct = default);
    Task<IReadOnlyList<AuditLog>> GetRecentAsync(int count, string? moduleFilter = null, CancellationToken ct = default);
    Task<IReadOnlyList<string>> GetDistinctModulesAsync(CancellationToken ct = default);
    Task<IReadOnlyList<string>> GetDistinctActionsAsync(CancellationToken ct = default);
}

public interface ISystemSettingRepository
{
    Task<IReadOnlyList<SystemSetting>> GetAllAsync(CancellationToken ct = default);
    Task<SystemSetting?> GetByKeyAsync(string key, CancellationToken ct = default);
    void Update(SystemSetting setting);
}

public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken ct = default);
    Task ExecuteInTransactionAsync(Func<CancellationToken, Task> action, CancellationToken ct = default);
    Task<T> ExecuteInTransactionAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken ct = default);
}
