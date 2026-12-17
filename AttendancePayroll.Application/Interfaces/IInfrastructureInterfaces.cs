using AttendancePayroll.Application.DTOs;

namespace AttendancePayroll.Application.Interfaces;

public interface IPasswordHasher
{
    string HashPassword(string password);
    bool VerifyPassword(string password, string passwordHash);
}

public interface ISessionContext
{
    UserSessionDto? CurrentUser { get; }
    bool IsAuthenticated { get; }
    DateTime LastActivityAtUtc { get; }

    event EventHandler? SessionChanged;
    event EventHandler? SessionExpired;

    void SetSession(UserSessionDto session);
    void UpdatePermissions(IReadOnlySet<string> permissions);
    void ClearSession();
    void TouchActivity();
    bool CheckAndRaiseExpiration(int timeoutMinutes);
}

public interface IDatabaseInitializer
{
    Task<DatabaseInitializationResult> InitializeAsync(CancellationToken ct = default);
    Task<DatabaseStatusDto> CheckConnectivityAsync(CancellationToken ct = default);
}

public interface IExcelExportService
{
    Task ExportAuditLogsAsync(IEnumerable<AuditLogDto> logs, string filePath, CancellationToken ct = default);
}
