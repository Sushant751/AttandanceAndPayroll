using AttendancePayroll.Application.DTOs;
using AttendancePayroll.Application.Interfaces;
using AttendancePayroll.Application.Validators;
using AttendancePayroll.Domain.Constants;
using AttendancePayroll.Domain.Entities;
using AttendancePayroll.Domain.Exceptions;

namespace AttendancePayroll.Application.Services;

public sealed class RoleService : IRoleService
{
    private readonly IRoleRepository _roleRepository;
    private readonly IPermissionRepository _permissionRepository;
    private readonly IUserRepository _userRepository;
    private readonly IPermissionService _permissionService;
    private readonly IAuditLogService _auditLogService;
    private readonly IUnitOfWork _unitOfWork;

    public RoleService(
        IRoleRepository roleRepository,
        IPermissionRepository permissionRepository,
        IUserRepository userRepository,
        IPermissionService permissionService,
        IAuditLogService auditLogService,
        IUnitOfWork unitOfWork)
    {
        _roleRepository = roleRepository;
        _permissionRepository = permissionRepository;
        _userRepository = userRepository;
        _permissionService = permissionService;
        _auditLogService = auditLogService;
        _unitOfWork = unitOfWork;
    }

    public async Task<IReadOnlyList<RoleListItemDto>> GetRolesAsync(Guid actingUserId, string? searchTerm = null, bool activeOnly = false, CancellationToken ct = default)
    {
        var canViewRoles = await _permissionService.HasPermissionAsync(actingUserId, PermissionCodes.RoleView);
        var canViewUsers = await _permissionService.HasPermissionAsync(actingUserId, PermissionCodes.UserView);
        var canViewPerms = await _permissionService.HasPermissionAsync(actingUserId, PermissionCodes.PermissionView);

        if (!canViewRoles && !canViewUsers && !canViewPerms)
            throw new UnauthorizedOperationException("Access denied. Missing permission to view roles.", PermissionCodes.RoleView);

        var roles = await _roleRepository.GetAllAsync(searchTerm, activeOnly, ct);
        return roles.Select(r => new RoleListItemDto(
            r.RoleId,
            r.Name,
            r.Description,
            r.IsSystemRole,
            r.IsProtected,
            r.IsActive,
            r.UserRoles.Count,
            r.RolePermissions.Count,
            r.CreatedAtUtc)).ToList();
    }

    public async Task<RoleDetailDto> GetRoleByIdAsync(Guid actingUserId, Guid roleId, CancellationToken ct = default)
    {
        await _permissionService.EnsurePermissionAsync(actingUserId, PermissionCodes.RoleView, ct);

        var role = await _roleRepository.GetByIdAsync(roleId, includePermissions: true, includeUsers: true, ct: ct)
            ?? throw new EntityNotFoundException(nameof(Role), roleId);

        return MapToDetail(role);
    }

    public async Task<RoleDetailDto> CreateRoleAsync(Guid actingUserId, CreateRoleRequestDto request, CancellationToken ct = default)
    {
        await _permissionService.EnsurePermissionAsync(actingUserId, PermissionCodes.RoleAdd, ct);

        var errors = InputValidators.ValidateRoleName(request.Name);
        if (errors.Count > 0)
            throw new ValidationException(errors);

        var trimmedName = request.Name.Trim();
        if (await _roleRepository.ExistsByNameAsync(trimmedName, ct: ct))
            throw new ValidationException($"Role '{trimmedName}' already exists.");

        var permissionIds = request.PermissionIds?.Distinct().ToList() ?? [];
        if (permissionIds.Count > 0)
        {
            await EnsureActingUserCanGrantPermissionsAsync(actingUserId, permissionIds, ct);
        }

        var actingUser = await _userRepository.GetByIdAsync(actingUserId, ct: ct);

        return await _unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var role = new Role
            {
                RoleId = Guid.NewGuid(),
                Name = trimmedName,
                NormalizedName = trimmedName.ToUpperInvariant(),
                Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
                IsSystemRole = false,
                IsProtected = false,
                IsActive = request.IsActive,
                CreatedAtUtc = DateTime.UtcNow,
                CreatedBy = actingUserId
            };

            await _roleRepository.AddAsync(role, token);
            await _unitOfWork.SaveChangesAsync(token);

            if (permissionIds.Count > 0)
            {
                await _roleRepository.ReplaceRolePermissionsAsync(role.RoleId, permissionIds, actingUserId, token);
                await _unitOfWork.SaveChangesAsync(token);
            }

            await _auditLogService.LogAsync(
                actingUserId,
                actingUser?.Username,
                "RoleCreated",
                ModuleCodes.Roles,
                nameof(Role),
                role.RoleId.ToString(),
                null,
                new { role.Name, role.Description, role.IsActive, PermissionCount = permissionIds.Count },
                $"Created custom role '{role.Name}'.",
                token);

            var created = await _roleRepository.GetByIdAsync(role.RoleId, includePermissions: true, includeUsers: true, ct: token)
                ?? role;
            return MapToDetail(created);
        }, ct);
    }

    public async Task<RoleDetailDto> UpdateRoleAsync(Guid actingUserId, UpdateRoleRequestDto request, CancellationToken ct = default)
    {
        await _permissionService.EnsurePermissionAsync(actingUserId, PermissionCodes.RoleEdit, ct);

        var role = await _roleRepository.GetByIdAsync(request.RoleId, includePermissions: true, includeUsers: true, ct: ct)
            ?? throw new EntityNotFoundException(nameof(Role), request.RoleId);

        var actingIsDevAdmin = await _permissionService.IsDeveloperAdminAsync(actingUserId, ct);

        if (role.IsProtected || role.IsSystemRole)
        {
            if (!actingIsDevAdmin)
                throw new UnauthorizedOperationException($"Protected system role '{role.Name}' cannot be modified by non-Developer Admin users.");

            if (!string.Equals(role.Name, request.Name.Trim(), StringComparison.OrdinalIgnoreCase))
                throw new DomainException($"Protected system role '{role.Name}' cannot be renamed.");

            if (role.RoleId == SystemRoles.DeveloperAdminRoleId && !request.IsActive)
                throw new DomainException("The Developer Admin role cannot be deactivated.");
        }

        var errors = InputValidators.ValidateRoleName(request.Name);
        if (errors.Count > 0)
            throw new ValidationException(errors);

        var trimmedName = request.Name.Trim();
        if (await _roleRepository.ExistsByNameAsync(trimmedName, excludeRoleId: role.RoleId, ct: ct))
            throw new ValidationException($"Role '{trimmedName}' already exists.");

        var oldValues = new { role.Name, role.Description, role.IsActive };

        role.Name = trimmedName;
        role.NormalizedName = trimmedName.ToUpperInvariant();
        role.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        role.IsActive = request.IsActive;
        role.UpdatedAtUtc = DateTime.UtcNow;
        role.UpdatedBy = actingUserId;

        _roleRepository.Update(role);
        await _unitOfWork.SaveChangesAsync(ct);

        await RefreshRoleUsersCacheAsync(role.RoleId, ct);

        var actingUser = await _userRepository.GetByIdAsync(actingUserId, ct: ct);
        await _auditLogService.LogAsync(
            actingUserId, actingUser?.Username, "RoleUpdated", ModuleCodes.Roles, nameof(Role), role.RoleId.ToString(),
            oldValues, new { role.Name, role.Description, role.IsActive },
            $"Updated role '{role.Name}'.", ct);

        return MapToDetail(role);
    }

    public async Task ActivateRoleAsync(Guid actingUserId, Guid roleId, CancellationToken ct = default)
    {
        await _permissionService.EnsurePermissionAsync(actingUserId, PermissionCodes.RoleActivate, ct);

        var role = await _roleRepository.GetByIdAsync(roleId, ct: ct)
            ?? throw new EntityNotFoundException(nameof(Role), roleId);

        if ((role.IsProtected || role.IsSystemRole) && !await _permissionService.IsDeveloperAdminAsync(actingUserId, ct))
            throw new UnauthorizedOperationException($"Protected system role '{role.Name}' cannot be modified.");

        role.IsActive = true;
        role.UpdatedAtUtc = DateTime.UtcNow;
        role.UpdatedBy = actingUserId;
        _roleRepository.Update(role);
        await _unitOfWork.SaveChangesAsync(ct);

        await RefreshRoleUsersCacheAsync(role.RoleId, ct);

        var actingUser = await _userRepository.GetByIdAsync(actingUserId, ct: ct);
        await _auditLogService.LogAsync(
            actingUserId, actingUser?.Username, "RoleActivated", ModuleCodes.Roles, nameof(Role), role.RoleId.ToString(),
            new { IsActive = false }, new { IsActive = true },
            $"Activated role '{role.Name}'.", ct);
    }

    public async Task DeactivateRoleAsync(Guid actingUserId, Guid roleId, CancellationToken ct = default)
    {
        await _permissionService.EnsurePermissionAsync(actingUserId, PermissionCodes.RoleDeactivate, ct);

        var role = await _roleRepository.GetByIdAsync(roleId, ct: ct)
            ?? throw new EntityNotFoundException(nameof(Role), roleId);

        if (role.RoleId == SystemRoles.DeveloperAdminRoleId || role.IsProtected || role.IsSystemRole)
            throw new UnauthorizedOperationException($"Protected system role '{role.Name}' cannot be deactivated.");

        role.IsActive = false;
        role.UpdatedAtUtc = DateTime.UtcNow;
        role.UpdatedBy = actingUserId;
        _roleRepository.Update(role);
        await _unitOfWork.SaveChangesAsync(ct);

        await RefreshRoleUsersCacheAsync(role.RoleId, ct);

        var actingUser = await _userRepository.GetByIdAsync(actingUserId, ct: ct);
        await _auditLogService.LogAsync(
            actingUserId, actingUser?.Username, "RoleDeactivated", ModuleCodes.Roles, nameof(Role), role.RoleId.ToString(),
            new { IsActive = true }, new { IsActive = false },
            $"Deactivated role '{role.Name}'.", ct);
    }

    public async Task DeleteRoleAsync(Guid actingUserId, Guid roleId, CancellationToken ct = default)
    {
        await _permissionService.EnsurePermissionAsync(actingUserId, PermissionCodes.RoleDelete, ct);

        var role = await _roleRepository.GetByIdAsync(roleId, includeUsers: true, ct: ct)
            ?? throw new EntityNotFoundException(nameof(Role), roleId);

        if (role.IsProtected || role.IsSystemRole || SystemRoles.IsProtectedRoleName(role.Name))
            throw new UnauthorizedOperationException($"Protected system role '{role.Name}' cannot be deleted.");

        var activeUsersCount = await _roleRepository.GetActiveUserCountInRoleAsync(roleId, ct);
        if (activeUsersCount > 0)
            throw new DomainException($"Cannot delete role '{role.Name}' because it is assigned to {activeUsersCount} active user(s). Reassign those users first.");

        var totalUsersCount = role.UserRoles.Count;
        if (totalUsersCount > 0)
            throw new DomainException($"Cannot delete role '{role.Name}' because it still has {totalUsersCount} user assignment(s). Remove role assignments first.");

        var roleName = role.Name;
        _roleRepository.Remove(role);
        await _unitOfWork.SaveChangesAsync(ct);

        var actingUser = await _userRepository.GetByIdAsync(actingUserId, ct: ct);
        await _auditLogService.LogAsync(
            actingUserId, actingUser?.Username, "RoleDeleted", ModuleCodes.Roles, nameof(Role), roleId.ToString(),
            new { Name = roleName }, null,
            $"Deleted custom role '{roleName}'.", ct);
    }

    public async Task AssignPermissionsAsync(Guid actingUserId, Guid roleId, IReadOnlyList<Guid> permissionIds, CancellationToken ct = default)
    {
        await _permissionService.EnsurePermissionAsync(actingUserId, PermissionCodes.PermissionAssign, ct);

        var role = await _roleRepository.GetByIdAsync(roleId, includePermissions: true, ct: ct)
            ?? throw new EntityNotFoundException(nameof(Role), roleId);

        if (role.RoleId == SystemRoles.DeveloperAdminRoleId)
            throw new UnauthorizedOperationException("Permissions for the protected Developer Admin role are system-managed and cannot be altered.");

        var actingIsDevAdmin = await _permissionService.IsDeveloperAdminAsync(actingUserId, ct);
        if (role.IsProtected && !actingIsDevAdmin)
            throw new UnauthorizedOperationException($"Only a Developer Admin can modify permissions for protected role '{role.Name}'.");

        var distinctIds = permissionIds.Distinct().ToList();
        await EnsureActingUserCanGrantPermissionsAsync(actingUserId, distinctIds, ct);

        var oldCodes = role.RolePermissions
            .Where(rp => rp.Permission is not null)
            .Select(rp => rp.Permission.Code)
            .OrderBy(c => c)
            .ToList();

        var newPermissions = await _permissionRepository.GetByIdsAsync(distinctIds, ct);
        var newCodes = newPermissions.Select(p => p.Code).OrderBy(c => c).ToList();

        await _roleRepository.ReplaceRolePermissionsAsync(roleId, distinctIds, actingUserId, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        await RefreshRoleUsersCacheAsync(roleId, ct);

        var actingUser = await _userRepository.GetByIdAsync(actingUserId, ct: ct);
        await _auditLogService.LogAsync(
            actingUserId, actingUser?.Username, "RolePermissionsAssigned", ModuleCodes.Permissions, nameof(Role), roleId.ToString(),
            new { Role = role.Name, Permissions = oldCodes },
            new { Role = role.Name, Permissions = newCodes },
            $"Updated permissions for role '{role.Name}' ({newCodes.Count} permissions).", ct);
    }

    public async Task CopyPermissionsAsync(Guid actingUserId, Guid sourceRoleId, Guid targetRoleId, CancellationToken ct = default)
    {
        await _permissionService.EnsurePermissionAsync(actingUserId, PermissionCodes.PermissionAssign, ct);

        if (sourceRoleId == targetRoleId)
            throw new ValidationException("Source and target roles must be different.");

        var sourcePermIds = await _permissionRepository.GetRolePermissionIdsAsync(sourceRoleId, ct);
        await AssignPermissionsAsync(actingUserId, targetRoleId, sourcePermIds, ct);
    }

    public async Task<IReadOnlyList<RoleUserSummaryDto>> GetRoleUsersAsync(Guid actingUserId, Guid roleId, CancellationToken ct = default)
    {
        await _permissionService.EnsurePermissionAsync(actingUserId, PermissionCodes.RoleView, ct);

        var role = await _roleRepository.GetByIdAsync(roleId, includeUsers: true, ct: ct)
            ?? throw new EntityNotFoundException(nameof(Role), roleId);

        return role.UserRoles
            .Where(ur => ur.User is not null)
            .Select(ur => new RoleUserSummaryDto(
                ur.User.UserId,
                ur.User.Username,
                ur.User.FullName,
                ur.User.Email,
                ur.User.IsActive,
                ur.User.IsLocked))
            .OrderBy(u => u.Username)
            .ToList();
    }

    private async Task EnsureActingUserCanGrantPermissionsAsync(Guid actingUserId, IReadOnlyList<Guid> permissionIds, CancellationToken ct)
    {
        if (await _permissionService.IsDeveloperAdminAsync(actingUserId, ct))
            return;

        var actingPermissions = (await _permissionService.GetUserPermissionsAsync(actingUserId))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var requestedPermissions = await _permissionRepository.GetByIdsAsync(permissionIds, ct);
        foreach (var perm in requestedPermissions)
        {
            if (!actingPermissions.Contains(perm.Code))
            {
                throw new UnauthorizedOperationException(
                    $"Privilege escalation blocked: you cannot grant permission '{perm.Code}' because you do not possess it.",
                    perm.Code);
            }
        }
    }

    private async Task RefreshRoleUsersCacheAsync(Guid roleId, CancellationToken ct)
    {
        var userIds = await _roleRepository.GetUserIdsInRoleAsync(roleId, ct);
        foreach (var uid in userIds)
        {
            await _permissionService.RefreshPermissionsAsync(uid);
        }
    }

    private static RoleDetailDto MapToDetail(Role r) =>
        new(
            r.RoleId,
            r.Name,
            r.Description,
            r.IsSystemRole,
            r.IsProtected,
            r.IsActive,
            r.CreatedAtUtc,
            r.UpdatedAtUtc,
            r.RolePermissions.Select(rp => rp.PermissionId).ToList(),
            r.UserRoles
                .Where(ur => ur.User is not null)
                .Select(ur => new RoleUserSummaryDto(
                    ur.User.UserId,
                    ur.User.Username,
                    ur.User.FullName,
                    ur.User.Email,
                    ur.User.IsActive,
                    ur.User.IsLocked))
                .ToList());
}
