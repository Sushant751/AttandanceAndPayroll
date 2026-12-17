namespace AttendancePayroll.Application.DTOs;

public sealed record UserListItemDto(
    Guid UserId,
    string Username,
    string FullName,
    string Email,
    string? Mobile,
    string RolesDisplay,
    IReadOnlyList<Guid> RoleIds,
    bool IsActive,
    bool IsLocked,
    bool IsProtectedSystemAccount,
    int FailedLoginAttempts,
    DateTime? LastLoginAtUtc,
    DateTime CreatedAtUtc);

public sealed record UserDetailDto(
    Guid UserId,
    string Username,
    string FullName,
    string Email,
    string? Mobile,
    bool IsActive,
    bool IsLocked,
    bool IsProtectedSystemAccount,
    int FailedLoginAttempts,
    DateTime? LastLoginAtUtc,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc,
    IReadOnlyList<Guid> RoleIds,
    IReadOnlyList<string> RoleNames);

public sealed record CreateUserRequestDto(
    string Username,
    string FullName,
    string Email,
    string? Mobile,
    string Password,
    bool IsActive,
    IReadOnlyList<Guid> RoleIds);

public sealed record UpdateUserRequestDto(
    Guid UserId,
    string FullName,
    string Email,
    string? Mobile,
    bool IsActive,
    IReadOnlyList<Guid> RoleIds);

public sealed record ResetPasswordRequestDto(
    Guid UserId,
    string NewPassword,
    string ConfirmNewPassword);

public sealed record UserQueryDto(
    string? SearchTerm = null,
    Guid? RoleId = null,
    bool? IsActive = null,
    bool? IsLocked = null,
    string SortBy = "CreatedAtUtc",
    bool SortDescending = true,
    int PageNumber = 1,
    int PageSize = 20);
