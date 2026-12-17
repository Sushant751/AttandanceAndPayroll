using AttendancePayroll.Domain.Enums;

namespace AttendancePayroll.Application.DTOs;

public sealed record SystemSettingDto(
    string SettingKey,
    string SettingValue,
    string Category,
    string DisplayName,
    string? Description,
    SettingValueType ValueType,
    bool IsReadOnly,
    DateTime UpdatedAtUtc);

public sealed record UpdateSettingItemDto(
    string SettingKey,
    string SettingValue);

public sealed record PasswordPolicyDto(
    int MinLength,
    bool RequireUppercase,
    bool RequireLowercase,
    bool RequireDigit,
    bool RequireSpecialChar);
