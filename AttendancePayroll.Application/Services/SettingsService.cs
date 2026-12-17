using AttendancePayroll.Application.DTOs;
using AttendancePayroll.Application.Interfaces;
using AttendancePayroll.Domain.Constants;
using AttendancePayroll.Domain.Entities;
using AttendancePayroll.Domain.Enums;
using AttendancePayroll.Domain.Exceptions;

namespace AttendancePayroll.Application.Services;

public sealed class SettingsService : ISettingsService
{
    private readonly ISystemSettingRepository _settingRepository;
    private readonly IPermissionService _permissionService;
    private readonly IAuditLogService _auditLogService;
    private readonly IDatabaseInitializer _databaseInitializer;
    private readonly IUserRepository _userRepository;
    private readonly IUnitOfWork _unitOfWork;

    public SettingsService(
        ISystemSettingRepository settingRepository,
        IPermissionService permissionService,
        IAuditLogService auditLogService,
        IDatabaseInitializer databaseInitializer,
        IUserRepository userRepository,
        IUnitOfWork unitOfWork)
    {
        _settingRepository = settingRepository;
        _permissionService = permissionService;
        _auditLogService = auditLogService;
        _databaseInitializer = databaseInitializer;
        _userRepository = userRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<IReadOnlyList<SystemSettingDto>> GetAllSettingsAsync(Guid actingUserId, CancellationToken ct = default)
    {
        await _permissionService.EnsurePermissionAsync(actingUserId, PermissionCodes.SystemView, ct);

        var settings = await _settingRepository.GetAllAsync(ct);
        return settings.Select(s => new SystemSettingDto(
            s.SettingKey,
            s.SettingValue,
            s.Category,
            s.DisplayName,
            s.Description,
            s.ValueType,
            s.IsReadOnly,
            s.UpdatedAtUtc)).ToList();
    }

    public async Task<string?> GetSettingValueAsync(string key, CancellationToken ct = default)
    {
        var setting = await _settingRepository.GetByKeyAsync(key, ct);
        return setting?.SettingValue;
    }

    public async Task<int> GetIntSettingAsync(string key, int defaultValue, CancellationToken ct = default)
    {
        var val = await GetSettingValueAsync(key, ct);
        return int.TryParse(val, out var parsed) ? parsed : defaultValue;
    }

    public async Task<bool> GetBoolSettingAsync(string key, bool defaultValue, CancellationToken ct = default)
    {
        var val = await GetSettingValueAsync(key, ct);
        return bool.TryParse(val, out var parsed) ? parsed : defaultValue;
    }

    public async Task<PasswordPolicyDto> GetPasswordPolicyAsync(CancellationToken ct = default)
    {
        var minLength = await GetIntSettingAsync(SettingKeys.PasswordMinLength, 8, ct);
        var reqUpper = await GetBoolSettingAsync(SettingKeys.PasswordRequireUppercase, true, ct);
        var reqLower = await GetBoolSettingAsync(SettingKeys.PasswordRequireLowercase, true, ct);
        var reqDigit = await GetBoolSettingAsync(SettingKeys.PasswordRequireDigit, true, ct);
        var reqSpecial = await GetBoolSettingAsync(SettingKeys.PasswordRequireSpecialChar, true, ct);

        return new PasswordPolicyDto(
            Math.Clamp(minLength, 6, 128),
            reqUpper,
            reqLower,
            reqDigit,
            reqSpecial);
    }

    public async Task UpdateSettingsAsync(Guid actingUserId, IReadOnlyList<UpdateSettingItemDto> updates, CancellationToken ct = default)
    {
        await _permissionService.EnsurePermissionAsync(actingUserId, PermissionCodes.SystemConfigure, ct);

        if (updates is null || updates.Count == 0)
            return;

        var actingUser = await _userRepository.GetByIdAsync(actingUserId, ct: ct);
        var oldValues = new Dictionary<string, string>();
        var newValues = new Dictionary<string, string>();

        foreach (var item in updates)
        {
            var setting = await _settingRepository.GetByKeyAsync(item.SettingKey, ct);
            if (setting is null || setting.IsReadOnly)
                continue;

            ValidateSettingValue(setting, item.SettingValue);

            if (string.Equals(setting.SettingValue, item.SettingValue, StringComparison.Ordinal))
                continue;

            oldValues[setting.SettingKey] = setting.SettingValue;
            newValues[setting.SettingKey] = item.SettingValue;

            setting.SettingValue = item.SettingValue.Trim();
            setting.UpdatedAtUtc = DateTime.UtcNow;
            setting.UpdatedBy = actingUserId;
            _settingRepository.Update(setting);
        }

        if (newValues.Count == 0)
            return;

        await _unitOfWork.SaveChangesAsync(ct);

        await _auditLogService.LogAsync(
            actingUserId,
            actingUser?.Username,
            "SettingsUpdated",
            ModuleCodes.Settings,
            nameof(SystemSetting),
            null,
            oldValues,
            newValues,
            $"Updated {newValues.Count} system setting(s): {string.Join(", ", newValues.Keys)}.",
            ct);
    }

    public Task<DatabaseStatusDto> GetDatabaseStatusAsync(CancellationToken ct = default) =>
        _databaseInitializer.CheckConnectivityAsync(ct);

    private static void ValidateSettingValue(SystemSetting setting, string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ValidationException($"Setting '{setting.DisplayName}' cannot be empty.");

        if (setting.ValueType == SettingValueType.Integer)
        {
            if (!int.TryParse(value, out var intVal))
                throw new ValidationException($"Setting '{setting.DisplayName}' must be a valid integer.");

            if (setting.SettingKey == SettingKeys.SessionTimeoutMinutes && (intVal < 1 || intVal > 1440))
                throw new ValidationException("Session timeout must be between 1 and 1440 minutes.");

            if (setting.SettingKey == SettingKeys.MaxFailedLoginAttempts && (intVal < 1 || intVal > 20))
                throw new ValidationException("Maximum failed login attempts must be between 1 and 20.");

            if (setting.SettingKey == SettingKeys.PasswordMinLength && (intVal < 6 || intVal > 64))
                throw new ValidationException("Minimum password length must be between 6 and 64 characters.");
        }
        else if (setting.ValueType == SettingValueType.Boolean)
        {
            if (!bool.TryParse(value, out _))
                throw new ValidationException($"Setting '{setting.DisplayName}' must be 'true' or 'false'.");
        }
    }
}
