namespace AttendancePayroll.Application.DTOs;

public sealed record RoleListItemDto(
    Guid RoleId,
    string Name,
    string? Description,
    bool IsSystemRole,
    bool IsProtected,
    bool IsActive,
    int TotalUsers,
    int TotalPermissions,
    DateTime CreatedAtUtc);

public sealed record RoleDetailDto(
    Guid RoleId,
    string Name,
    string? Description,
    bool IsSystemRole,
    bool IsProtected,
    bool IsActive,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc,
    IReadOnlyList<Guid> PermissionIds,
    IReadOnlyList<RoleUserSummaryDto> AssignedUsers);

public sealed record RoleUserSummaryDto(
    Guid UserId,
    string Username,
    string FullName,
    string Email,
    bool IsActive,
    bool IsLocked);

public sealed record CreateRoleRequestDto(
    string Name,
    string? Description,
    bool IsActive,
    IReadOnlyList<Guid>? PermissionIds = null);

public sealed record UpdateRoleRequestDto(
    Guid RoleId,
    string Name,
    string? Description,
    bool IsActive);
