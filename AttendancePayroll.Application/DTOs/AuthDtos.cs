namespace AttendancePayroll.Application.DTOs;

public sealed record LoginRequestDto(
    string Username,
    string Password);

public sealed record LoginResultDto(
    bool Succeeded,
    string? ErrorMessage = null,
    bool IsLockedOut = false,
    UserSessionDto? Session = null);

public sealed record UserSessionDto(
    Guid UserId,
    string Username,
    string FullName,
    string Email,
    bool IsDeveloperAdmin,
    IReadOnlyList<string> Roles,
    IReadOnlySet<string> Permissions,
    Guid LoginHistoryId,
    DateTime LoginTimeUtc);

public sealed record FirstRunSetupRequestDto(
    string FullName,
    string Username,
    string Email,
    string Password,
    string ConfirmPassword);

public sealed record ChangePasswordRequestDto(
    string CurrentPassword,
    string NewPassword,
    string ConfirmNewPassword);
