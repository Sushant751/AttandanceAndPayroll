using AttendancePayroll.Domain.Enums;

namespace AttendancePayroll.Application.DTOs;

public sealed record PermissionDto(
    Guid PermissionId,
    string Code,
    string Name,
    string ModuleCode,
    string ModuleName,
    string ActionType,
    string? Description,
    bool IsModuleImplemented,
    int DisplayOrder);

public sealed record UserPermissionOverrideItemDto(
    Guid PermissionId,
    string Code,
    string Name,
    string ModuleCode,
    string ModuleName,
    string ActionType,
    bool IsModuleImplemented,
    bool RoleGranted,
    PermissionOverrideState OverrideState,
    bool EffectiveAllowed);

public sealed record UserPermissionOverrideChangeDto(
    Guid PermissionId,
    PermissionOverrideState OverrideState);

public sealed record UpdateUserPermissionOverridesRequestDto(
    Guid TargetUserId,
    IReadOnlyList<UserPermissionOverrideChangeDto> Overrides);
