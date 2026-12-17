using AttendancePayroll.Application.DTOs;
using AttendancePayroll.Application.Interfaces;
using AttendancePayroll.Application.Validators;
using AttendancePayroll.Domain.Constants;
using AttendancePayroll.Domain.Entities;
using AttendancePayroll.Domain.Exceptions;

namespace AttendancePayroll.Application.Services;

public sealed class UserService : IUserService
{
    private readonly IUserRepository _userRepository;
    private readonly IRoleRepository _roleRepository;
    private readonly ILoginHistoryRepository _loginHistoryRepository;
    private readonly IAuditLogRepository _auditLogRepository;
    private readonly IPermissionService _permissionService;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ISettingsService _settingsService;
    private readonly IAuditLogService _auditLogService;
    private readonly IUnitOfWork _unitOfWork;

    public UserService(
        IUserRepository userRepository,
        IRoleRepository roleRepository,
        ILoginHistoryRepository loginHistoryRepository,
        IAuditLogRepository auditLogRepository,
        IPermissionService permissionService,
        IPasswordHasher passwordHasher,
        ISettingsService settingsService,
        IAuditLogService auditLogService,
        IUnitOfWork unitOfWork)
    {
        _userRepository = userRepository;
        _roleRepository = roleRepository;
        _loginHistoryRepository = loginHistoryRepository;
        _auditLogRepository = auditLogRepository;
        _permissionService = permissionService;
        _passwordHasher = passwordHasher;
        _settingsService = settingsService;
        _auditLogService = auditLogService;
        _unitOfWork = unitOfWork;
    }

    public async Task<PagedResult<UserListItemDto>> GetUsersAsync(Guid actingUserId, UserQueryDto query, CancellationToken ct = default)
    {
        await _permissionService.EnsurePermissionAsync(actingUserId, PermissionCodes.UserView, ct);

        var paged = await _userRepository.QueryAsync(query, ct);
        var items = paged.Items.Select(MapToListItem).ToList();
        return new PagedResult<UserListItemDto>(items, paged.TotalCount, paged.PageNumber, paged.PageSize);
    }

    public async Task<IReadOnlyList<UserListItemDto>> GetAllUsersBriefAsync(Guid actingUserId, CancellationToken ct = default)
    {
        var canViewUsers = await _permissionService.HasPermissionAsync(actingUserId, PermissionCodes.UserView);
        var canViewOverrides = await _permissionService.HasPermissionAsync(actingUserId, PermissionCodes.PermissionView);
        var canViewAudit = await _permissionService.HasPermissionAsync(actingUserId, PermissionCodes.AuditView);
        var canViewLogins = await _permissionService.HasPermissionAsync(actingUserId, PermissionCodes.LoginHistoryView);

        if (!canViewUsers && !canViewOverrides && !canViewAudit && !canViewLogins)
            throw new UnauthorizedOperationException("Access denied. Missing permission to list users.", PermissionCodes.UserView);

        var users = await _userRepository.GetAllBriefAsync(ct);
        return users.Select(MapToListItem).ToList();
    }

    public async Task<UserDetailDto> GetUserByIdAsync(Guid actingUserId, Guid targetUserId, CancellationToken ct = default)
    {
        await _permissionService.EnsurePermissionAsync(actingUserId, PermissionCodes.UserView, ct);

        var user = await _userRepository.GetByIdAsync(targetUserId, includeRoles: true, ct: ct)
            ?? throw new EntityNotFoundException(nameof(User), targetUserId);

        return MapToDetail(user);
    }

    public async Task<UserDetailDto> CreateUserAsync(Guid actingUserId, CreateUserRequestDto request, CancellationToken ct = default)
    {
        await _permissionService.EnsurePermissionAsync(actingUserId, PermissionCodes.UserAdd, ct);

        var policy = await _settingsService.GetPasswordPolicyAsync(ct);
        var errors = new List<string>();
        errors.AddRange(InputValidators.ValidateUsername(request.Username));
        errors.AddRange(InputValidators.ValidateFullName(request.FullName));
        errors.AddRange(InputValidators.ValidateEmail(request.Email));
        errors.AddRange(InputValidators.ValidateMobile(request.Mobile));
        errors.AddRange(InputValidators.ValidatePassword(request.Password, policy));

        if (request.RoleIds is null || request.RoleIds.Count == 0)
            errors.Add("At least one role must be assigned to the user.");

        if (errors.Count > 0)
            throw new ValidationException(errors);

        var trimmedUsername = request.Username.Trim();
        if (await _userRepository.ExistsByUsernameAsync(trimmedUsername, ct: ct))
            throw new ValidationException($"Username '{trimmedUsername}' already exists.");

        var distinctRoleIds = request.RoleIds!.Distinct().ToList();
        await ValidateRoleAssignmentAuthorityAsync(actingUserId, distinctRoleIds, ct);

        var actingUser = await _userRepository.GetByIdAsync(actingUserId, ct: ct);

        return await _unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var now = DateTime.UtcNow;
            var user = new User
            {
                UserId = Guid.NewGuid(),
                Username = trimmedUsername,
                NormalizedUsername = trimmedUsername.ToUpperInvariant(),
                FullName = request.FullName.Trim(),
                Email = request.Email.Trim(),
                Mobile = string.IsNullOrWhiteSpace(request.Mobile) ? null : request.Mobile.Trim(),
                PasswordHash = _passwordHasher.HashPassword(request.Password),
                IsActive = request.IsActive,
                IsLocked = false,
                IsProtectedSystemAccount = false,
                FailedLoginAttempts = 0,
                CreatedAtUtc = now,
                CreatedBy = actingUserId
            };

            await _userRepository.AddAsync(user, token);
            await _unitOfWork.SaveChangesAsync(token);

            await _userRepository.ReplaceUserRolesAsync(user.UserId, distinctRoleIds, actingUserId, token);
            await _unitOfWork.SaveChangesAsync(token);

            var created = await _userRepository.GetByIdAsync(user.UserId, includeRoles: true, ct: token)
                ?? user;

            await _auditLogService.LogAsync(
                actingUserId,
                actingUser?.Username,
                "UserCreated",
                ModuleCodes.Users,
                nameof(User),
                user.UserId.ToString(),
                null,
                new
                {
                    user.Username,
                    user.FullName,
                    user.Email,
                    user.Mobile,
                    user.IsActive,
                    Roles = created.UserRoles.Select(ur => ur.Role?.Name).ToList()
                },
                $"Created user '{user.Username}'.",
                token);

            return MapToDetail(created);
        }, ct);
    }

    public async Task<UserDetailDto> UpdateUserAsync(Guid actingUserId, UpdateUserRequestDto request, CancellationToken ct = default)
    {
        await _permissionService.EnsurePermissionAsync(actingUserId, PermissionCodes.UserEdit, ct);

        var target = await _userRepository.GetByIdAsync(request.UserId, includeRoles: true, ct: ct)
            ?? throw new EntityNotFoundException(nameof(User), request.UserId);

        await EnsureCanModifyTargetUserAsync(actingUserId, target, ct);

        var errors = new List<string>();
        errors.AddRange(InputValidators.ValidateFullName(request.FullName));
        errors.AddRange(InputValidators.ValidateEmail(request.Email));
        errors.AddRange(InputValidators.ValidateMobile(request.Mobile));

        if (request.RoleIds is null || request.RoleIds.Count == 0)
            errors.Add("At least one role must be assigned.");

        if (errors.Count > 0)
            throw new ValidationException(errors);

        if (target.IsProtectedSystemAccount)
        {
            if (!request.IsActive)
                throw new DomainException("The protected Developer Admin account cannot be deactivated.");

            if (!request.RoleIds!.Contains(SystemRoles.DeveloperAdminRoleId))
                throw new DomainException("The Developer Admin role cannot be removed from the protected Developer Admin account.");
        }

        var distinctRoleIds = request.RoleIds!.Distinct().ToList();
        var currentRoleIds = target.UserRoles.Select(ur => ur.RoleId).OrderBy(x => x).ToList();
        var rolesChanged = !currentRoleIds.SequenceEqual(distinctRoleIds.OrderBy(x => x));

        if (rolesChanged)
        {
            await ValidateRoleAssignmentAuthorityAsync(actingUserId, distinctRoleIds, ct);
        }

        var actingUser = await _userRepository.GetByIdAsync(actingUserId, ct: ct);

        var oldSnapshot = new
        {
            target.FullName,
            target.Email,
            target.Mobile,
            target.IsActive,
            Roles = target.UserRoles.Select(ur => ur.Role?.Name).ToList()
        };

        target.FullName = request.FullName.Trim();
        target.Email = request.Email.Trim();
        target.Mobile = string.IsNullOrWhiteSpace(request.Mobile) ? null : request.Mobile.Trim();
        target.IsActive = request.IsActive;
        target.UpdatedAtUtc = DateTime.UtcNow;
        target.UpdatedBy = actingUserId;

        await _unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            _userRepository.Update(target);
            if (rolesChanged)
            {
                await _userRepository.ReplaceUserRolesAsync(target.UserId, distinctRoleIds, actingUserId, token);
            }
            await _unitOfWork.SaveChangesAsync(token);
        }, ct);

        await _permissionService.RefreshPermissionsAsync(target.UserId);

        var updated = await _userRepository.GetByIdAsync(target.UserId, includeRoles: true, ct: ct) ?? target;

        await _auditLogService.LogAsync(
            actingUserId,
            actingUser?.Username,
            "UserUpdated",
            ModuleCodes.Users,
            nameof(User),
            target.UserId.ToString(),
            oldSnapshot,
            new
            {
                updated.FullName,
                updated.Email,
                updated.Mobile,
                updated.IsActive,
                Roles = updated.UserRoles.Select(ur => ur.Role?.Name).ToList()
            },
            $"Updated user '{updated.Username}'.",
            ct);

        return MapToDetail(updated);
    }

    public async Task ActivateUserAsync(Guid actingUserId, Guid targetUserId, CancellationToken ct = default)
    {
        await _permissionService.EnsurePermissionAsync(actingUserId, PermissionCodes.UserActivate, ct);

        var target = await _userRepository.GetByIdAsync(targetUserId, includeRoles: true, ct: ct)
            ?? throw new EntityNotFoundException(nameof(User), targetUserId);

        await EnsureCanModifyTargetUserAsync(actingUserId, target, ct);

        target.IsActive = true;
        target.UpdatedAtUtc = DateTime.UtcNow;
        target.UpdatedBy = actingUserId;
        _userRepository.Update(target);
        await _unitOfWork.SaveChangesAsync(ct);

        await _permissionService.RefreshPermissionsAsync(target.UserId);

        var actingUser = await _userRepository.GetByIdAsync(actingUserId, ct: ct);
        await _auditLogService.LogAsync(
            actingUserId, actingUser?.Username, "UserActivated", ModuleCodes.Users, nameof(User), target.UserId.ToString(),
            new { IsActive = false }, new { IsActive = true },
            $"Activated user '{target.Username}'.", ct);
    }

    public async Task DeactivateUserAsync(Guid actingUserId, Guid targetUserId, CancellationToken ct = default)
    {
        await _permissionService.EnsurePermissionAsync(actingUserId, PermissionCodes.UserDeactivate, ct);

        var target = await _userRepository.GetByIdAsync(targetUserId, includeRoles: true, ct: ct)
            ?? throw new EntityNotFoundException(nameof(User), targetUserId);

        if (target.IsProtectedSystemAccount)
            throw new DomainException("The protected Developer Admin account cannot be deactivated.");

        if (actingUserId == targetUserId)
            throw new DomainException("You cannot deactivate your own account.");

        await EnsureCanModifyTargetUserAsync(actingUserId, target, ct);

        target.IsActive = false;
        target.UpdatedAtUtc = DateTime.UtcNow;
        target.UpdatedBy = actingUserId;
        _userRepository.Update(target);
        await _unitOfWork.SaveChangesAsync(ct);

        await _permissionService.RefreshPermissionsAsync(target.UserId);

        var actingUser = await _userRepository.GetByIdAsync(actingUserId, ct: ct);
        await _auditLogService.LogAsync(
            actingUserId, actingUser?.Username, "UserDeactivated", ModuleCodes.Users, nameof(User), target.UserId.ToString(),
            new { IsActive = true }, new { IsActive = false },
            $"Deactivated user '{target.Username}'.", ct);
    }

    public async Task LockUserAsync(Guid actingUserId, Guid targetUserId, CancellationToken ct = default)
    {
        await _permissionService.EnsurePermissionAsync(actingUserId, PermissionCodes.UserLock, ct);

        var target = await _userRepository.GetByIdAsync(targetUserId, includeRoles: true, ct: ct)
            ?? throw new EntityNotFoundException(nameof(User), targetUserId);

        if (target.IsProtectedSystemAccount)
            throw new DomainException("The protected Developer Admin account cannot be manually locked.");

        if (actingUserId == targetUserId)
            throw new DomainException("You cannot lock your own account.");

        await EnsureCanModifyTargetUserAsync(actingUserId, target, ct);

        target.IsLocked = true;
        target.UpdatedAtUtc = DateTime.UtcNow;
        target.UpdatedBy = actingUserId;
        _userRepository.Update(target);
        await _unitOfWork.SaveChangesAsync(ct);

        await _permissionService.RefreshPermissionsAsync(target.UserId);

        var actingUser = await _userRepository.GetByIdAsync(actingUserId, ct: ct);
        await _auditLogService.LogAsync(
            actingUserId, actingUser?.Username, "UserLocked", ModuleCodes.Users, nameof(User), target.UserId.ToString(),
            new { IsLocked = false }, new { IsLocked = true },
            $"Locked user '{target.Username}'.", ct);
    }

    public async Task UnlockUserAsync(Guid actingUserId, Guid targetUserId, CancellationToken ct = default)
    {
        await _permissionService.EnsurePermissionAsync(actingUserId, PermissionCodes.UserUnlock, ct);

        var target = await _userRepository.GetByIdAsync(targetUserId, includeRoles: true, ct: ct)
            ?? throw new EntityNotFoundException(nameof(User), targetUserId);

        await EnsureCanModifyTargetUserAsync(actingUserId, target, ct);

        target.IsLocked = false;
        target.FailedLoginAttempts = 0;
        target.UpdatedAtUtc = DateTime.UtcNow;
        target.UpdatedBy = actingUserId;
        _userRepository.Update(target);
        await _unitOfWork.SaveChangesAsync(ct);

        await _permissionService.RefreshPermissionsAsync(target.UserId);

        var actingUser = await _userRepository.GetByIdAsync(actingUserId, ct: ct);
        await _auditLogService.LogAsync(
            actingUserId, actingUser?.Username, "UserUnlocked", ModuleCodes.Users, nameof(User), target.UserId.ToString(),
            new { IsLocked = true }, new { IsLocked = false, FailedLoginAttempts = 0 },
            $"Unlocked user '{target.Username}'.", ct);
    }

    public async Task ResetPasswordAsync(Guid actingUserId, ResetPasswordRequestDto request, CancellationToken ct = default)
    {
        await _permissionService.EnsurePermissionAsync(actingUserId, PermissionCodes.UserResetPassword, ct);

        var target = await _userRepository.GetByIdAsync(request.UserId, includeRoles: true, ct: ct)
            ?? throw new EntityNotFoundException(nameof(User), request.UserId);

        await EnsureCanModifyTargetUserAsync(actingUserId, target, ct);

        var policy = await _settingsService.GetPasswordPolicyAsync(ct);
        var errors = InputValidators.ValidatePassword(request.NewPassword, policy);
        if (!string.Equals(request.NewPassword, request.ConfirmNewPassword, StringComparison.Ordinal))
            errors.Add("New password and confirmation password do not match.");

        if (errors.Count > 0)
            throw new ValidationException(errors);

        target.PasswordHash = _passwordHasher.HashPassword(request.NewPassword);
        target.FailedLoginAttempts = 0;
        target.IsLocked = false;
        target.UpdatedAtUtc = DateTime.UtcNow;
        target.UpdatedBy = actingUserId;
        _userRepository.Update(target);
        await _unitOfWork.SaveChangesAsync(ct);

        var actingUser = await _userRepository.GetByIdAsync(actingUserId, ct: ct);
        await _auditLogService.LogAsync(
            actingUserId, actingUser?.Username, "PasswordReset", ModuleCodes.Users, nameof(User), target.UserId.ToString(),
            null, null,
            $"Administrator reset password for user '{target.Username}'.", ct);
    }

    public async Task AssignRolesAsync(Guid actingUserId, Guid targetUserId, IReadOnlyList<Guid> roleIds, CancellationToken ct = default)
    {
        await _permissionService.EnsurePermissionAsync(actingUserId, PermissionCodes.UserEdit, ct);

        var target = await _userRepository.GetByIdAsync(targetUserId, includeRoles: true, ct: ct)
            ?? throw new EntityNotFoundException(nameof(User), targetUserId);

        await EnsureCanModifyTargetUserAsync(actingUserId, target, ct);

        if (roleIds is null || roleIds.Count == 0)
            throw new ValidationException("At least one role must be assigned.");

        var distinctRoleIds = roleIds.Distinct().ToList();
        if (target.IsProtectedSystemAccount && !distinctRoleIds.Contains(SystemRoles.DeveloperAdminRoleId))
            throw new DomainException("Cannot remove Developer Admin role from the protected Developer Admin account.");

        await ValidateRoleAssignmentAuthorityAsync(actingUserId, distinctRoleIds, ct);

        var oldRoles = target.UserRoles.Select(ur => ur.Role?.Name).ToList();

        await _userRepository.ReplaceUserRolesAsync(targetUserId, distinctRoleIds, actingUserId, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        await _permissionService.RefreshPermissionsAsync(targetUserId);

        var updated = await _userRepository.GetByIdAsync(targetUserId, includeRoles: true, ct: ct);
        var actingUser = await _userRepository.GetByIdAsync(actingUserId, ct: ct);
        await _auditLogService.LogAsync(
            actingUserId, actingUser?.Username, "UserRolesUpdated", ModuleCodes.Users, nameof(User), targetUserId.ToString(),
            new { Roles = oldRoles },
            new { Roles = updated?.UserRoles.Select(ur => ur.Role?.Name).ToList() },
            $"Updated roles for user '{target.Username}'.", ct);
    }

    public async Task<PagedResult<LoginHistoryDto>> GetUserLoginHistoryAsync(Guid actingUserId, Guid targetUserId, int pageNumber = 1, int pageSize = 25, CancellationToken ct = default)
    {
        await _permissionService.EnsurePermissionAsync(actingUserId, PermissionCodes.UserView, ct);

        var paged = await _loginHistoryRepository.QueryAsync(
            new LoginHistoryFilterDto(UserId: targetUserId, PageNumber: pageNumber, PageSize: pageSize), ct);

        var items = paged.Items.Select(LoginHistoryService.MapToDto).ToList();
        return new PagedResult<LoginHistoryDto>(items, paged.TotalCount, paged.PageNumber, paged.PageSize);
    }

    public async Task<PagedResult<AuditLogDto>> GetUserAuditHistoryAsync(Guid actingUserId, Guid targetUserId, int pageNumber = 1, int pageSize = 25, CancellationToken ct = default)
    {
        await _permissionService.EnsurePermissionAsync(actingUserId, PermissionCodes.UserView, ct);

        var paged = await _auditLogRepository.QueryAsync(
            new AuditLogFilterDto(UserId: targetUserId, PageNumber: pageNumber, PageSize: pageSize), ct);

        var items = paged.Items.Select(AuditLogService.MapToDto).ToList();
        return new PagedResult<AuditLogDto>(items, paged.TotalCount, paged.PageNumber, paged.PageSize);
    }

    private async Task EnsureCanModifyTargetUserAsync(Guid actingUserId, User target, CancellationToken ct)
    {
        var actingIsDevAdmin = await _permissionService.IsDeveloperAdminAsync(actingUserId, ct);
        var targetIsDevAdmin = target.IsProtectedSystemAccount ||
            target.UserRoles.Any(ur => ur.RoleId == SystemRoles.DeveloperAdminRoleId ||
                string.Equals(ur.Role?.Name, SystemRoles.DeveloperAdmin, StringComparison.OrdinalIgnoreCase));

        if (targetIsDevAdmin && !actingIsDevAdmin)
        {
            throw new UnauthorizedOperationException(
                "Only a Developer Admin can view or modify a protected Developer Admin account.");
        }
    }

    private async Task ValidateRoleAssignmentAuthorityAsync(Guid actingUserId, IReadOnlyList<Guid> roleIds, CancellationToken ct)
    {
        var actingIsDevAdmin = await _permissionService.IsDeveloperAdminAsync(actingUserId, ct);
        var actingPermissions = actingIsDevAdmin
            ? null
            : (await _permissionService.GetUserPermissionsAsync(actingUserId)).ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var roleId in roleIds)
        {
            var role = await _roleRepository.GetByIdAsync(roleId, includePermissions: true, ct: ct)
                ?? throw new ValidationException($"Role '{roleId}' does not exist.");

            if (!actingIsDevAdmin)
            {
                if (role.RoleId == SystemRoles.DeveloperAdminRoleId ||
                    string.Equals(role.Name, SystemRoles.DeveloperAdmin, StringComparison.OrdinalIgnoreCase))
                {
                    throw new UnauthorizedOperationException("Only a Developer Admin can assign the Developer Admin role.");
                }

                // Prevent privilege escalation: Admin cannot assign a role containing permissions they do not possess
                foreach (var rp in role.RolePermissions)
                {
                    if (rp.Permission is not null && !actingPermissions!.Contains(rp.Permission.Code))
                    {
                        throw new UnauthorizedOperationException(
                            $"Cannot assign role '{role.Name}' because it includes permission '{rp.Permission.Code}' which you do not possess.");
                    }
                }
            }
        }
    }

    private static UserListItemDto MapToListItem(User u)
    {
        var roleNames = u.UserRoles
            .Where(ur => ur.Role is not null)
            .Select(ur => ur.Role.Name)
            .OrderBy(n => n)
            .ToList();

        return new UserListItemDto(
            u.UserId,
            u.Username,
            u.FullName,
            u.Email,
            u.Mobile,
            roleNames.Count > 0 ? string.Join(", ", roleNames) : "None",
            u.UserRoles.Select(ur => ur.RoleId).ToList(),
            u.IsActive,
            u.IsLocked,
            u.IsProtectedSystemAccount,
            u.FailedLoginAttempts,
            u.LastLoginAtUtc,
            u.CreatedAtUtc);
    }

    private static UserDetailDto MapToDetail(User u) =>
        new(
            u.UserId,
            u.Username,
            u.FullName,
            u.Email,
            u.Mobile,
            u.IsActive,
            u.IsLocked,
            u.IsProtectedSystemAccount,
            u.FailedLoginAttempts,
            u.LastLoginAtUtc,
            u.CreatedAtUtc,
            u.UpdatedAtUtc,
            u.UserRoles.Select(ur => ur.RoleId).ToList(),
            u.UserRoles.Where(ur => ur.Role is not null).Select(ur => ur.Role.Name).ToList());
}
