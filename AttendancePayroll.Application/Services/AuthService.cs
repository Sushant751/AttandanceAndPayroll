using AttendancePayroll.Application.DTOs;
using AttendancePayroll.Application.Interfaces;
using AttendancePayroll.Application.Validators;
using AttendancePayroll.Domain.Constants;
using AttendancePayroll.Domain.Entities;
using AttendancePayroll.Domain.Exceptions;

namespace AttendancePayroll.Application.Services;

public sealed class AuthService : IAuthService
{
    private static readonly SemaphoreSlim FirstRunSetupGate = new(1, 1);

    private readonly IUserRepository _userRepository;
    private readonly IRoleRepository _roleRepository;
    private readonly ILoginHistoryRepository _loginHistoryRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IPermissionService _permissionService;
    private readonly ISettingsService _settingsService;
    private readonly IAuditLogService _auditLogService;
    private readonly ISessionContext _sessionContext;
    private readonly IUnitOfWork _unitOfWork;

    public AuthService(
        IUserRepository userRepository,
        IRoleRepository roleRepository,
        ILoginHistoryRepository loginHistoryRepository,
        IPasswordHasher passwordHasher,
        IPermissionService permissionService,
        ISettingsService settingsService,
        IAuditLogService auditLogService,
        ISessionContext sessionContext,
        IUnitOfWork unitOfWork)
    {
        _userRepository = userRepository;
        _roleRepository = roleRepository;
        _loginHistoryRepository = loginHistoryRepository;
        _passwordHasher = passwordHasher;
        _permissionService = permissionService;
        _settingsService = settingsService;
        _auditLogService = auditLogService;
        _sessionContext = sessionContext;
        _unitOfWork = unitOfWork;
    }

    public async Task<bool> RequiresFirstRunSetupAsync(CancellationToken ct = default)
    {
        var devAdminExists = await _userRepository.AnyDeveloperAdminExistsAsync(ct);
        return !devAdminExists;
    }

    public async Task<UserDetailDto> CompleteFirstRunSetupAsync(FirstRunSetupRequestDto request, CancellationToken ct = default)
    {
        // Prevent simultaneous first-run setup processes within the application
        if (!await FirstRunSetupGate.WaitAsync(TimeSpan.FromSeconds(5), ct))
        {
            throw new DomainException("First-run setup is already in progress.");
        }

        try
        {
            var policy = await _settingsService.GetPasswordPolicyAsync(ct);
            var errors = new List<string>();
            errors.AddRange(InputValidators.ValidateFullName(request.FullName));
            errors.AddRange(InputValidators.ValidateUsername(request.Username));
            errors.AddRange(InputValidators.ValidateEmail(request.Email));
            errors.AddRange(InputValidators.ValidatePassword(request.Password, policy));

            if (!string.Equals(request.Password, request.ConfirmPassword, StringComparison.Ordinal))
            {
                errors.Add("Password and confirmation password do not match.");
            }

            if (errors.Count > 0)
                throw new ValidationException(errors);

            var trimmedUsername = request.Username.Trim();
            var trimmedFullName = request.FullName.Trim();
            var trimmedEmail = request.Email.Trim();

            return await _unitOfWork.ExecuteInTransactionAsync(async token =>
            {
                if (await _userRepository.AnyDeveloperAdminExistsAsync(token))
                {
                    throw new DomainException("A Developer Admin account already exists. Initial setup cannot be run again.");
                }

                if (await _userRepository.ExistsByUsernameAsync(trimmedUsername, ct: token))
                {
                    throw new ValidationException($"Username '{trimmedUsername}' is already taken.");
                }

                var devRole = await _roleRepository.GetByIdAsync(SystemRoles.DeveloperAdminRoleId, ct: token)
                    ?? await _roleRepository.GetByNameAsync(SystemRoles.DeveloperAdmin, ct: token)
                    ?? throw new DomainException("System role 'Developer Admin' was not found. Re-run database initialization.");

                var now = DateTime.UtcNow;
                var user = new User
                {
                    UserId = Guid.NewGuid(),
                    Username = trimmedUsername,
                    NormalizedUsername = trimmedUsername.ToUpperInvariant(),
                    FullName = trimmedFullName,
                    Email = trimmedEmail,
                    PasswordHash = _passwordHasher.HashPassword(request.Password),
                    IsActive = true,
                    IsLocked = false,
                    IsProtectedSystemAccount = true,
                    FailedLoginAttempts = 0,
                    CreatedAtUtc = now
                };

                await _userRepository.AddAsync(user, token);
                await _unitOfWork.SaveChangesAsync(token);

                await _userRepository.ReplaceUserRolesAsync(user.UserId, [devRole.RoleId], user.UserId, token);
                await _unitOfWork.SaveChangesAsync(token);

                await _auditLogService.LogAsync(
                    user.UserId,
                    user.Username,
                    "DeveloperAdminCreated",
                    ModuleCodes.Users,
                    nameof(User),
                    user.UserId.ToString(),
                    null,
                    new { user.Username, user.FullName, user.Email, Role = devRole.Name },
                    $"Initial setup completed. Protected Developer Admin '{user.Username}' created.",
                    token);

                return new UserDetailDto(
                    user.UserId,
                    user.Username,
                    user.FullName,
                    user.Email,
                    user.Mobile,
                    user.IsActive,
                    user.IsLocked,
                    user.IsProtectedSystemAccount,
                    user.FailedLoginAttempts,
                    user.LastLoginAtUtc,
                    user.CreatedAtUtc,
                    user.UpdatedAtUtc,
                    [devRole.RoleId],
                    [devRole.Name]);
            }, ct);
        }
        finally
        {
            FirstRunSetupGate.Release();
        }
    }

    public async Task<LoginResultDto> LoginAsync(LoginRequestDto request, CancellationToken ct = default)
    {
        const string genericFailure = "Invalid username or password.";

        if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrEmpty(request.Password))
        {
            return new LoginResultDto(false, "Username and password are required.");
        }

        var username = request.Username.Trim();
        var maxAttempts = await _settingsService.GetIntSettingAsync(SettingKeys.MaxFailedLoginAttempts, 5, ct);
        var user = await _userRepository.GetByUsernameAsync(username, includeRoles: true, includePermissions: true, ct: ct);
        var now = DateTime.UtcNow;

        if (user is null)
        {
            await RecordLoginAttemptAsync(null, username, false, "Invalid credentials", now, ct);
            await _auditLogService.LogAsync(
                null, username, "LoginFailed", "AUTH", nameof(User), null, null,
                new { AttemptedUsername = username },
                $"Failed login attempt for '{username}'.", ct);
            return new LoginResultDto(false, genericFailure);
        }

        if (!user.IsActive)
        {
            await RecordLoginAttemptAsync(user.UserId, username, false, "Account inactive", now, ct);
            await _auditLogService.LogAsync(
                user.UserId, user.Username, "LoginFailed", "AUTH", nameof(User), user.UserId.ToString(), null, null,
                $"Blocked login attempt for inactive account '{user.Username}'.", ct);
            return new LoginResultDto(false, "Your account has been deactivated. Please contact an administrator.");
        }

        if (user.IsLocked)
        {
            await RecordLoginAttemptAsync(user.UserId, username, false, "Account locked", now, ct);
            await _auditLogService.LogAsync(
                user.UserId, user.Username, "LoginFailed", "AUTH", nameof(User), user.UserId.ToString(), null, null,
                $"Blocked login attempt for locked account '{user.Username}'.", ct);
            return new LoginResultDto(false, "Your account is locked due to repeated failed login attempts. Contact an administrator to unlock it.", IsLockedOut: true);
        }

        var passwordValid = _passwordHasher.VerifyPassword(request.Password, user.PasswordHash);
        if (!passwordValid)
        {
            user.FailedLoginAttempts++;
            var lockedNow = false;

            if (user.FailedLoginAttempts >= maxAttempts)
            {
                user.IsLocked = true;
                lockedNow = true;
            }

            user.UpdatedAtUtc = now;
            _userRepository.Update(user);
            await _unitOfWork.SaveChangesAsync(ct);

            var reason = lockedNow
                ? $"Invalid credentials (account locked after {user.FailedLoginAttempts} failed attempts)"
                : $"Invalid credentials (attempt {user.FailedLoginAttempts}/{maxAttempts})";

            await RecordLoginAttemptAsync(user.UserId, username, false, reason, now, ct);
            await _auditLogService.LogAsync(
                user.UserId,
                user.Username,
                lockedNow ? "AccountLocked" : "LoginFailed",
                "AUTH",
                nameof(User),
                user.UserId.ToString(),
                null,
                new { user.FailedLoginAttempts, user.IsLocked },
                lockedNow
                    ? $"Account '{user.Username}' was automatically locked after {user.FailedLoginAttempts} failed login attempts."
                    : $"Failed login attempt for '{user.Username}' ({user.FailedLoginAttempts}/{maxAttempts}).",
                ct);

            return lockedNow
                ? new LoginResultDto(false, "Account locked after too many failed login attempts. Contact an administrator.", IsLockedOut: true)
                : new LoginResultDto(false, genericFailure);
        }

        // Successful authentication
        user.FailedLoginAttempts = 0;
        user.LastLoginAtUtc = now;
        user.UpdatedAtUtc = now;
        _userRepository.Update(user);
        await _unitOfWork.SaveChangesAsync(ct);

        var loginHistory = await RecordLoginAttemptAsync(user.UserId, user.Username, true, null, now, ct);

        await _permissionService.RefreshPermissionsAsync(user.UserId);
        var permissions = (await _permissionService.GetUserPermissionsAsync(user.UserId))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var isDevAdmin = await _permissionService.IsDeveloperAdminAsync(user.UserId, ct);
        var roleNames = user.UserRoles
            .Where(ur => ur.Role is not null && ur.Role.IsActive)
            .Select(ur => ur.Role.Name)
            .ToList();

        var session = new UserSessionDto(
            user.UserId,
            user.Username,
            user.FullName,
            user.Email,
            isDevAdmin,
            roleNames,
            permissions,
            loginHistory.LoginHistoryId,
            now);

        _sessionContext.SetSession(session);

        await _auditLogService.LogAsync(
            user.UserId,
            user.Username,
            "Login",
            "AUTH",
            nameof(User),
            user.UserId.ToString(),
            null,
            new { MachineName = Environment.MachineName },
            $"User '{user.Username}' logged in successfully.",
            ct);

        return new LoginResultDto(true, Session: session);
    }

    public async Task LogoutAsync(CancellationToken ct = default)
    {
        var current = _sessionContext.CurrentUser;
        if (current is null)
            return;

        var now = DateTime.UtcNow;
        var loginRecord = await _loginHistoryRepository.GetByIdAsync(current.LoginHistoryId, ct);
        if (loginRecord is not null && loginRecord.LogoutTimeUtc is null)
        {
            loginRecord.LogoutTimeUtc = now;
            await _unitOfWork.SaveChangesAsync(ct);
        }

        await _auditLogService.LogAsync(
            current.UserId,
            current.Username,
            "Logout",
            "AUTH",
            nameof(User),
            current.UserId.ToString(),
            null,
            null,
            $"User '{current.Username}' logged out.",
            ct);

        _sessionContext.ClearSession();
    }

    public async Task ChangePasswordAsync(Guid userId, ChangePasswordRequestDto request, CancellationToken ct = default)
    {
        var user = await _userRepository.GetByIdAsync(userId, ct: ct)
            ?? throw new EntityNotFoundException(nameof(User), userId);

        if (!_passwordHasher.VerifyPassword(request.CurrentPassword, user.PasswordHash))
        {
            throw new ValidationException("Current password is incorrect.");
        }

        var policy = await _settingsService.GetPasswordPolicyAsync(ct);
        var errors = InputValidators.ValidatePassword(request.NewPassword, policy);
        if (!string.Equals(request.NewPassword, request.ConfirmNewPassword, StringComparison.Ordinal))
        {
            errors.Add("New password and confirmation password do not match.");
        }
        if (string.Equals(request.CurrentPassword, request.NewPassword, StringComparison.Ordinal))
        {
            errors.Add("New password must be different from the current password.");
        }
        if (errors.Count > 0)
            throw new ValidationException(errors);

        user.PasswordHash = _passwordHasher.HashPassword(request.NewPassword);
        user.UpdatedAtUtc = DateTime.UtcNow;
        user.UpdatedBy = userId;
        _userRepository.Update(user);
        await _unitOfWork.SaveChangesAsync(ct);

        await _auditLogService.LogAsync(
            user.UserId,
            user.Username,
            "PasswordChanged",
            "AUTH",
            nameof(User),
            user.UserId.ToString(),
            null,
            null,
            $"User '{user.Username}' changed their password.",
            ct);
    }

    public Task<int> GetSessionTimeoutMinutesAsync(CancellationToken ct = default) =>
        _settingsService.GetIntSettingAsync(SettingKeys.SessionTimeoutMinutes, 30, ct);

    private async Task<LoginHistory> RecordLoginAttemptAsync(
        Guid? userId,
        string attemptedUsername,
        bool success,
        string? failureReason,
        DateTime loginTimeUtc,
        CancellationToken ct)
    {
        var entry = new LoginHistory
        {
            LoginHistoryId = Guid.NewGuid(),
            UserId = userId,
            AttemptedUsername = attemptedUsername,
            LoginTimeUtc = loginTimeUtc,
            Success = success,
            FailureReason = failureReason,
            MachineName = Environment.MachineName
        };

        await _loginHistoryRepository.AddAsync(entry, ct);
        await _unitOfWork.SaveChangesAsync(ct);
        return entry;
    }
}
