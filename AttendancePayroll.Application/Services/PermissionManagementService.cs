using AttendancePayroll.Application.DTOs;
using AttendancePayroll.Application.Interfaces;
using AttendancePayroll.Domain.Constants;
using AttendancePayroll.Domain.Entities;
using AttendancePayroll.Domain.Enums;
using AttendancePayroll.Domain.Exceptions;

namespace AttendancePayroll.Application.Services;

public sealed class PermissionManagementService : IPermissionManagementService
{
    private readonly IPermissionRepository _permissionRepository;
    private readonly IUserRepository _userRepository;
    private readonly IPermissionService _permissionService;
    private readonly IAuditLogService _auditLogService;
    private readonly IUnitOfWork _unitOfWork;

    public PermissionManagementService(
        IPermissionRepository permissionRepository,
        IUserRepository userRepository,
        IPermissionService permissionService,
        IAuditLogService auditLogService,
        IUnitOfWork unitOfWork)
    {
        _permissionRepository = permissionRepository;
        _userRepository = userRepository;
        _permissionService = permissionService;
        _auditLogService = auditLogService;
        _unitOfWork = unitOfWork;
    }

    public async Task<IReadOnlyList<PermissionDto>> GetAllPermissionsAsync(Guid actingUserId, CancellationToken ct = default)
    {
        var canViewPerms = await _permissionService.HasPermissionAsync(actingUserId, PermissionCodes.PermissionView);
        var canViewRoles = await _permissionService.HasPermissionAsync(actingUserId, PermissionCodes.RoleView);
        if (!canViewPerms && !canViewRoles)
            throw new UnauthorizedOperationException("Access denied. Missing permission to view permissions.", PermissionCodes.PermissionView);

        var perms = await _permissionRepository.GetAllAsync(ct);
        return perms.Select(p => new PermissionDto(
            p.PermissionId,
            p.Code,
            p.Name,
            p.ModuleCode,
            p.ModuleName,
            p.ActionType,
            p.Description,
            p.IsModuleImplemented,
            p.DisplayOrder)).ToList();
    }

    public async Task<IReadOnlyList<Guid>> GetRolePermissionIdsAsync(Guid actingUserId, Guid roleId, CancellationToken ct = default)
    {
        var canViewPerms = await _permissionService.HasPermissionAsync(actingUserId, PermissionCodes.PermissionView);
        var canViewRoles = await _permissionService.HasPermissionAsync(actingUserId, PermissionCodes.RoleView);
        if (!canViewPerms && !canViewRoles)
            throw new UnauthorizedOperationException("Access denied.", PermissionCodes.PermissionView);

        return await _permissionRepository.GetRolePermissionIdsAsync(roleId, ct);
    }

    public async Task<IReadOnlyList<UserPermissionOverrideItemDto>> GetUserPermissionOverridesAsync(Guid actingUserId, Guid targetUserId, CancellationToken ct = default)
    {
        await _permissionService.EnsurePermissionAsync(actingUserId, PermissionCodes.PermissionView, ct);

        var target = await _userRepository.GetByIdAsync(targetUserId, includeRoles: true, includePermissions: true, ct: ct)
            ?? throw new EntityNotFoundException(nameof(User), targetUserId);

        var allPermissions = await _permissionRepository.GetAllAsync(ct);

        var isTargetDevAdmin = target.IsProtectedSystemAccount ||
            target.UserRoles.Any(ur => ur.Role is not null && ur.Role.IsActive &&
                (ur.RoleId == SystemRoles.DeveloperAdminRoleId ||
                 string.Equals(ur.Role.Name, SystemRoles.DeveloperAdmin, StringComparison.OrdinalIgnoreCase)));

        var roleGrantedIds = target.UserRoles
            .Where(ur => ur.Role is not null && ur.Role.IsActive)
            .SelectMany(ur => ur.Role.RolePermissions)
            .Select(rp => rp.PermissionId)
            .ToHashSet();

        var overrideLookup = target.UserPermissions
            .ToDictionary(up => up.PermissionId, up => up.OverrideState);

        var result = new List<UserPermissionOverrideItemDto>(allPermissions.Count);
        foreach (var perm in allPermissions)
        {
            var roleGranted = isTargetDevAdmin || roleGrantedIds.Contains(perm.PermissionId);
            var overrideState = overrideLookup.TryGetValue(perm.PermissionId, out var state)
                ? state
                : PermissionOverrideState.Inherit;

            bool effective;
            if (isTargetDevAdmin)
            {
                effective = true;
            }
            else if (overrideState == PermissionOverrideState.Deny)
            {
                effective = false;
            }
            else if (overrideState == PermissionOverrideState.Allow)
            {
                effective = true;
            }
            else
            {
                effective = roleGranted;
            }

            result.Add(new UserPermissionOverrideItemDto(
                perm.PermissionId,
                perm.Code,
                perm.Name,
                perm.ModuleCode,
                perm.ModuleName,
                perm.ActionType,
                perm.IsModuleImplemented,
                roleGranted,
                overrideState,
                effective));
        }

        return result;
    }

    public async Task UpdateUserPermissionOverridesAsync(Guid actingUserId, UpdateUserPermissionOverridesRequestDto request, CancellationToken ct = default)
    {
        await _permissionService.EnsurePermissionAsync(actingUserId, PermissionCodes.PermissionOverride, ct);

        var target = await _userRepository.GetByIdAsync(request.TargetUserId, includeRoles: true, includePermissions: true, ct: ct)
            ?? throw new EntityNotFoundException(nameof(User), request.TargetUserId);

        var targetIsDevAdmin = target.IsProtectedSystemAccount ||
            target.UserRoles.Any(ur => ur.RoleId == SystemRoles.DeveloperAdminRoleId);

        if (targetIsDevAdmin)
            throw new UnauthorizedOperationException("Permission overrides cannot be applied to a protected Developer Admin account.");

        var actingIsDevAdmin = await _permissionService.IsDeveloperAdminAsync(actingUserId, ct);
        var actingPermissions = actingIsDevAdmin
            ? null
            : (await _permissionService.GetUserPermissionsAsync(actingUserId)).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var allPerms = (await _permissionRepository.GetAllAsync(ct)).ToDictionary(p => p.PermissionId);

        if (!actingIsDevAdmin)
        {
            foreach (var change in request.Overrides)
            {
                if (change.OverrideState == PermissionOverrideState.Allow &&
                    allPerms.TryGetValue(change.PermissionId, out var perm) &&
                    !actingPermissions!.Contains(perm.Code))
                {
                    throw new UnauthorizedOperationException(
                        $"Privilege escalation blocked: you cannot grant override '{perm.Code}' because you do not possess it.",
                        perm.Code);
                }
            }
        }

        var oldOverrides = target.UserPermissions
            .Where(up => up.OverrideState != PermissionOverrideState.Inherit && allPerms.ContainsKey(up.PermissionId))
            .ToDictionary(up => allPerms[up.PermissionId].Code, up => up.OverrideState.ToString());

        var now = DateTime.UtcNow;
        var entities = request.Overrides
            .Select(o => new UserPermission
            {
                UserId = target.UserId,
                PermissionId = o.PermissionId,
                OverrideState = o.OverrideState,
                UpdatedAtUtc = now,
                UpdatedBy = actingUserId
            })
            .ToList();

        await _userRepository.UpsertUserPermissionOverridesAsync(target.UserId, entities, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        await _permissionService.RefreshPermissionsAsync(target.UserId);

        var newOverrides = entities
            .Where(e => e.OverrideState != PermissionOverrideState.Inherit && allPerms.ContainsKey(e.PermissionId))
            .ToDictionary(e => allPerms[e.PermissionId].Code, e => e.OverrideState.ToString());

        var actingUser = await _userRepository.GetByIdAsync(actingUserId, ct: ct);
        await _auditLogService.LogAsync(
            actingUserId,
            actingUser?.Username,
            "PermissionOverrideUpdated",
            ModuleCodes.Permissions,
            nameof(User),
            target.UserId.ToString(),
            oldOverrides,
            newOverrides,
            $"Updated user-level permission overrides for '{target.Username}'.",
            ct);
    }
}
