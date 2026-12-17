using AttendancePayroll.Application.DTOs;

namespace AttendancePayroll.Application.Interfaces;

public interface IPermissionService
{
    Task<bool> HasPermissionAsync(Guid userId, string permissionCode);
    Task<IReadOnlyCollection<string>> GetUserPermissionsAsync(Guid userId);
    Task<bool> CanAccessModuleAsync(Guid userId, string moduleCode);
    Task RefreshPermissionsAsync(Guid userId);
    Task<bool> IsDeveloperAdminAsync(Guid userId, CancellationToken ct = default);
    Task EnsurePermissionAsync(Guid userId, string permissionCode, CancellationToken ct = default);
    void InvalidateAllCaches();
}

public interface IAuthService
{
    Task<bool> RequiresFirstRunSetupAsync(CancellationToken ct = default);
    Task<UserDetailDto> CompleteFirstRunSetupAsync(FirstRunSetupRequestDto request, CancellationToken ct = default);
    Task<LoginResultDto> LoginAsync(LoginRequestDto request, CancellationToken ct = default);
    Task LogoutAsync(CancellationToken ct = default);
    Task ChangePasswordAsync(Guid userId, ChangePasswordRequestDto request, CancellationToken ct = default);
    Task<int> GetSessionTimeoutMinutesAsync(CancellationToken ct = default);
}

public interface IUserService
{
    Task<PagedResult<UserListItemDto>> GetUsersAsync(Guid actingUserId, UserQueryDto query, CancellationToken ct = default);
    Task<IReadOnlyList<UserListItemDto>> GetAllUsersBriefAsync(Guid actingUserId, CancellationToken ct = default);
    Task<UserDetailDto> GetUserByIdAsync(Guid actingUserId, Guid targetUserId, CancellationToken ct = default);
    Task<UserDetailDto> CreateUserAsync(Guid actingUserId, CreateUserRequestDto request, CancellationToken ct = default);
    Task<UserDetailDto> UpdateUserAsync(Guid actingUserId, UpdateUserRequestDto request, CancellationToken ct = default);
    Task ActivateUserAsync(Guid actingUserId, Guid targetUserId, CancellationToken ct = default);
    Task DeactivateUserAsync(Guid actingUserId, Guid targetUserId, CancellationToken ct = default);
    Task LockUserAsync(Guid actingUserId, Guid targetUserId, CancellationToken ct = default);
    Task UnlockUserAsync(Guid actingUserId, Guid targetUserId, CancellationToken ct = default);
    Task ResetPasswordAsync(Guid actingUserId, ResetPasswordRequestDto request, CancellationToken ct = default);
    Task AssignRolesAsync(Guid actingUserId, Guid targetUserId, IReadOnlyList<Guid> roleIds, CancellationToken ct = default);
    Task<PagedResult<LoginHistoryDto>> GetUserLoginHistoryAsync(Guid actingUserId, Guid targetUserId, int pageNumber = 1, int pageSize = 25, CancellationToken ct = default);
    Task<PagedResult<AuditLogDto>> GetUserAuditHistoryAsync(Guid actingUserId, Guid targetUserId, int pageNumber = 1, int pageSize = 25, CancellationToken ct = default);
}

public interface IRoleService
{
    Task<IReadOnlyList<RoleListItemDto>> GetRolesAsync(Guid actingUserId, string? searchTerm = null, bool activeOnly = false, CancellationToken ct = default);
    Task<RoleDetailDto> GetRoleByIdAsync(Guid actingUserId, Guid roleId, CancellationToken ct = default);
    Task<RoleDetailDto> CreateRoleAsync(Guid actingUserId, CreateRoleRequestDto request, CancellationToken ct = default);
    Task<RoleDetailDto> UpdateRoleAsync(Guid actingUserId, UpdateRoleRequestDto request, CancellationToken ct = default);
    Task ActivateRoleAsync(Guid actingUserId, Guid roleId, CancellationToken ct = default);
    Task DeactivateRoleAsync(Guid actingUserId, Guid roleId, CancellationToken ct = default);
    Task DeleteRoleAsync(Guid actingUserId, Guid roleId, CancellationToken ct = default);
    Task AssignPermissionsAsync(Guid actingUserId, Guid roleId, IReadOnlyList<Guid> permissionIds, CancellationToken ct = default);
    Task CopyPermissionsAsync(Guid actingUserId, Guid sourceRoleId, Guid targetRoleId, CancellationToken ct = default);
    Task<IReadOnlyList<RoleUserSummaryDto>> GetRoleUsersAsync(Guid actingUserId, Guid roleId, CancellationToken ct = default);
}

public interface IPermissionManagementService
{
    Task<IReadOnlyList<PermissionDto>> GetAllPermissionsAsync(Guid actingUserId, CancellationToken ct = default);
    Task<IReadOnlyList<Guid>> GetRolePermissionIdsAsync(Guid actingUserId, Guid roleId, CancellationToken ct = default);
    Task<IReadOnlyList<UserPermissionOverrideItemDto>> GetUserPermissionOverridesAsync(Guid actingUserId, Guid targetUserId, CancellationToken ct = default);
    Task UpdateUserPermissionOverridesAsync(Guid actingUserId, UpdateUserPermissionOverridesRequestDto request, CancellationToken ct = default);
}

public interface IDashboardService
{
    Task<DashboardSummaryDto> GetSummaryAsync(Guid actingUserId, CancellationToken ct = default);
}

public interface IAuditLogService
{
    Task LogAsync(
        Guid? userId,
        string? username,
        string action,
        string module,
        string entityName,
        string? entityId,
        object? oldValues,
        object? newValues,
        string description,
        CancellationToken ct = default);

    Task<PagedResult<AuditLogDto>> GetAuditLogsAsync(Guid actingUserId, AuditLogFilterDto filter, CancellationToken ct = default);
    Task<IReadOnlyList<string>> GetDistinctModulesAsync(Guid actingUserId, CancellationToken ct = default);
    Task<IReadOnlyList<string>> GetDistinctActionsAsync(Guid actingUserId, CancellationToken ct = default);
    Task ExportToExcelAsync(Guid actingUserId, AuditLogFilterDto filter, string filePath, CancellationToken ct = default);
}

public interface ILoginHistoryService
{
    Task<PagedResult<LoginHistoryDto>> GetLoginHistoryAsync(Guid actingUserId, LoginHistoryFilterDto filter, CancellationToken ct = default);
}

public interface ISettingsService
{
    Task<IReadOnlyList<SystemSettingDto>> GetAllSettingsAsync(Guid actingUserId, CancellationToken ct = default);
    Task<string?> GetSettingValueAsync(string key, CancellationToken ct = default);
    Task<int> GetIntSettingAsync(string key, int defaultValue, CancellationToken ct = default);
    Task<bool> GetBoolSettingAsync(string key, bool defaultValue, CancellationToken ct = default);
    Task<PasswordPolicyDto> GetPasswordPolicyAsync(CancellationToken ct = default);
    Task UpdateSettingsAsync(Guid actingUserId, IReadOnlyList<UpdateSettingItemDto> updates, CancellationToken ct = default);
    Task<DatabaseStatusDto> GetDatabaseStatusAsync(CancellationToken ct = default);
}
