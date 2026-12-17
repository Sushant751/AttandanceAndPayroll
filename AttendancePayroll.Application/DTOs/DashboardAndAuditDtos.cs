namespace AttendancePayroll.Application.DTOs;

public sealed record DashboardSummaryDto(
    int TotalUsers,
    int ActiveUsers,
    int InactiveUsers,
    int LockedUsers,
    int TotalRoles,
    int RecentLoginsCount24h,
    IReadOnlyList<AuditLogDto> RecentUserActivity,
    IReadOnlyList<LoginHistoryDto> RecentLoginHistory,
    IReadOnlyList<AuditLogDto> LatestSystemChanges);

public sealed record AuditLogDto(
    Guid AuditId,
    Guid? UserId,
    string Username,
    string Action,
    string Module,
    string EntityName,
    string? EntityId,
    string? OldValues,
    string? NewValues,
    string Description,
    string MachineName,
    DateTime CreatedAtUtc);

public sealed record AuditLogFilterDto(
    DateTime? FromUtc = null,
    DateTime? ToUtc = null,
    Guid? UserId = null,
    string? Module = null,
    string? Action = null,
    string? SearchTerm = null,
    int PageNumber = 1,
    int PageSize = 50);

public sealed record LoginHistoryDto(
    Guid LoginHistoryId,
    Guid? UserId,
    string Username,
    DateTime LoginTimeUtc,
    DateTime? LogoutTimeUtc,
    bool Success,
    string? FailureReason,
    string MachineName);

public sealed record LoginHistoryFilterDto(
    Guid? UserId = null,
    string? UsernameSearch = null,
    DateTime? FromUtc = null,
    DateTime? ToUtc = null,
    bool? SuccessOnly = null,
    int PageNumber = 1,
    int PageSize = 50);
