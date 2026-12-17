using AttendancePayroll.Application.DTOs;

namespace AttendancePayroll.Application.Interfaces;

public sealed record DatabaseConnectionSettingsDto(
    string Server,
    string Database,
    bool UseWindowsAuthentication,
    string? SqlUsername,
    string? SqlPassword,
    bool TrustServerCertificate);

public sealed record ConnectionTestResultDto(
    bool Succeeded,
    string Message,
    string? ServerVersion = null);

public interface IDatabaseConnectionManager
{
    DatabaseConnectionSettingsDto GetCurrentSettings();
    Task<ConnectionTestResultDto> TestConnectionAsync(DatabaseConnectionSettingsDto settings, CancellationToken ct = default);
    Task SaveConnectionAsync(DatabaseConnectionSettingsDto settings, CancellationToken ct = default);
}
