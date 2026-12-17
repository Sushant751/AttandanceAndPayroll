using AttendancePayroll.Application.DTOs;
using AttendancePayroll.Application.Interfaces;
using AttendancePayroll.Domain.Constants;
using AttendancePayroll.Domain.Entities;
using AttendancePayroll.Domain.Enums;
using AttendancePayroll.Domain.Exceptions;
using AttendancePayroll.Infrastructure.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace AttendancePayroll.Infrastructure.Services;

public sealed class NotificationService : INotificationService
{
    private readonly AttendancePayrollDbContext _db;
    private readonly IPermissionService _permissions;

    public NotificationService(AttendancePayrollDbContext db, IPermissionService permissions)
    {
        _db = db;
        _permissions = permissions;
    }

    public async Task CreateAsync(Guid? targetUserId, NotificationCategory category, string title, string message, CancellationToken ct = default)
    {
        await _db.Notifications.AddAsync(new Notification
        {
            NotificationId = Guid.NewGuid(),
            TargetUserId = targetUserId,
            Category = category,
            Title = title.Trim(),
            Message = message.Trim(),
            IsRead = false,
            CreatedAtUtc = DateTime.UtcNow
        }, ct);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<NotificationDto>> GetNotificationsAsync(Guid actingUserId, bool unreadOnly = false, int take = 50, CancellationToken ct = default)
    {
        await _permissions.EnsurePermissionAsync(actingUserId, PermissionCodes.NotificationView, ct);

        var q = _db.Notifications.AsNoTracking()
            .Where(n => n.TargetUserId == null || n.TargetUserId == actingUserId);

        if (unreadOnly) q = q.Where(n => !n.IsRead);

        return await q.OrderByDescending(n => n.CreatedAtUtc).Take(take)
            .Select(n => new NotificationDto(n.NotificationId, n.Category, n.Title, n.Message, n.IsRead, n.CreatedAtUtc))
            .ToListAsync(ct);
    }

    public async Task MarkAsReadAsync(Guid actingUserId, Guid notificationId, CancellationToken ct = default)
    {
        var n = await _db.Notifications.FirstOrDefaultAsync(x => x.NotificationId == notificationId, ct);
        if (n is null) return;
        n.IsRead = true;
        n.ReadAtUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
    }

    public async Task MarkAllAsReadAsync(Guid actingUserId, CancellationToken ct = default)
    {
        var items = await _db.Notifications
            .Where(n => !n.IsRead && (n.TargetUserId == null || n.TargetUserId == actingUserId))
            .ToListAsync(ct);
        var now = DateTime.UtcNow;
        foreach (var n in items) { n.IsRead = true; n.ReadAtUtc = now; }
        await _db.SaveChangesAsync(ct);
    }
}

public sealed class LoggingEmailNotificationChannel : IEmailNotificationChannel
{
    private readonly ILogger<LoggingEmailNotificationChannel> _logger;
    public LoggingEmailNotificationChannel(ILogger<LoggingEmailNotificationChannel> logger) => _logger = logger;

    public Task SendEmailAsync(string toEmail, string subject, string body, CancellationToken ct = default)
    {
        _logger.LogInformation("Email channel ready (SMTP provider not configured). To={To}, Subject={Subject}", toEmail, subject);
        return Task.CompletedTask;
    }
}

public sealed class LoggingSmsNotificationChannel : ISmsNotificationChannel
{
    private readonly ILogger<LoggingSmsNotificationChannel> _logger;
    public LoggingSmsNotificationChannel(ILogger<LoggingSmsNotificationChannel> logger) => _logger = logger;

    public Task SendSmsAsync(string phoneNumber, string message, CancellationToken ct = default)
    {
        _logger.LogInformation("SMS channel ready (SMS gateway not configured). To={Phone}", phoneNumber);
        return Task.CompletedTask;
    }
}

public sealed class BackupRestoreService : IBackupRestoreService
{
    private readonly AttendancePayrollDbContext _db;
    private readonly IConfiguration _configuration;
    private readonly IPermissionService _permissions;
    private readonly IAuditLogService _audit;
    private readonly ILogger<BackupRestoreService> _logger;

    public BackupRestoreService(
        AttendancePayrollDbContext db,
        IConfiguration configuration,
        IPermissionService permissions,
        IAuditLogService audit,
        ILogger<BackupRestoreService> logger)
    {
        _db = db;
        _configuration = configuration;
        _permissions = permissions;
        _audit = audit;
        _logger = logger;
    }

    public async Task<IReadOnlyList<BackupHistoryDto>> GetBackupHistoryAsync(Guid actingUserId, CancellationToken ct = default)
    {
        var canAccess = await _permissions.HasPermissionAsync(actingUserId, PermissionCodes.BackupCreate)
            || await _permissions.HasPermissionAsync(actingUserId, PermissionCodes.SystemBackup)
            || await _permissions.HasPermissionAsync(actingUserId, PermissionCodes.SystemView);
        if (!canAccess) throw new UnauthorizedOperationException("Access denied.", PermissionCodes.BackupCreate);

        return await _db.BackupHistory.AsNoTracking()
            .OrderByDescending(b => b.CreatedAtUtc)
            .Take(100)
            .Select(b => new BackupHistoryDto(b.BackupId, b.DatabaseName, b.BackupFilePath, b.FileSizeBytes, b.Status, b.IsVerified, b.Remarks, b.CreatedAtUtc))
            .ToListAsync(ct);
    }

    public async Task<BackupHistoryDto> CreateBackupAsync(Guid actingUserId, string? targetDirectory = null, string? remarks = null, CancellationToken ct = default)
    {
        var allowed = await _permissions.HasPermissionAsync(actingUserId, PermissionCodes.BackupCreate)
            || await _permissions.HasPermissionAsync(actingUserId, PermissionCodes.SystemBackup);
        if (!allowed) throw new UnauthorizedOperationException("Missing BACKUP.CREATE permission.", PermissionCodes.BackupCreate);

        var connStr = _configuration.GetConnectionString("DefaultConnection")
            ?? throw new DomainException("SQL Server connection string is not configured.");

        var csb = new SqlConnectionStringBuilder(connStr);
        var dbName = string.IsNullOrWhiteSpace(csb.InitialCatalog) ? "AttendancePayrollDb" : csb.InitialCatalog;

        var backupDir = string.IsNullOrWhiteSpace(targetDirectory)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "AttendancePayroll", "Backups")
            : targetDirectory.Trim();
        Directory.CreateDirectory(backupDir);

        var filePath = Path.Combine(backupDir, $"{dbName}_{DateTime.Now:yyyyMMdd_HHmmss}.bak");
        var history = new BackupHistory
        {
            BackupId = Guid.NewGuid(),
            DatabaseName = dbName,
            BackupFilePath = filePath,
            Remarks = remarks?.Trim(),
            CreatedAtUtc = DateTime.UtcNow,
            CreatedBy = actingUserId
        };

        try
        {
            await using var conn = new SqlConnection(connStr);
            await conn.OpenAsync(ct);

            await using (var cmd = new SqlCommand($"BACKUP DATABASE [{dbName}] TO DISK = @path WITH FORMAT, INIT, CHECKSUM;", conn))
            {
                cmd.CommandTimeout = 300;
                cmd.Parameters.AddWithValue("@path", filePath);
                await cmd.ExecuteNonQueryAsync(ct);
            }

            // Verify backup integrity
            await using (var verifyCmd = new SqlCommand("RESTORE VERIFYONLY FROM DISK = @path WITH CHECKSUM;", conn))
            {
                verifyCmd.CommandTimeout = 300;
                verifyCmd.Parameters.AddWithValue("@path", filePath);
                await verifyCmd.ExecuteNonQueryAsync(ct);
            }

            history.FileSizeBytes = File.Exists(filePath) ? new FileInfo(filePath).Length : 0;
            history.IsVerified = true;
            history.Status = BackupStatus.Verified;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Database backup failed.");
            history.Status = BackupStatus.Failed;
            history.Remarks = ex.Message;
            await _db.BackupHistory.AddAsync(history, ct);
            await _db.SaveChangesAsync(ct);
            throw new DomainException($"Backup failed: {ex.Message}");
        }

        await _db.BackupHistory.AddAsync(history, ct);
        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(actingUserId, null, "DatabaseBackupCreated", ModuleCodes.Backup,
            nameof(BackupHistory), history.BackupId.ToString(), null,
            new { history.DatabaseName, File = Path.GetFileName(filePath), history.FileSizeBytes, history.IsVerified },
            $"Created and verified SQL Server backup '{Path.GetFileName(filePath)}'.", ct);

        return new BackupHistoryDto(history.BackupId, history.DatabaseName, history.BackupFilePath,
            history.FileSizeBytes, history.Status, history.IsVerified, history.Remarks, history.CreatedAtUtc);
    }

    public async Task RestoreBackupAsync(Guid actingUserId, string backupFilePath, bool confirmedExplicitly, CancellationToken ct = default)
    {
        var allowed = await _permissions.HasPermissionAsync(actingUserId, PermissionCodes.BackupRestore)
            || await _permissions.HasPermissionAsync(actingUserId, PermissionCodes.SystemRestore);
        if (!allowed) throw new UnauthorizedOperationException("Missing BACKUP.RESTORE permission.", PermissionCodes.BackupRestore);

        if (!confirmedExplicitly)
            throw new DomainException("Explicit confirmation is required before restoring the database.");
        if (!File.Exists(backupFilePath))
            throw new ValidationException($"Backup file '{backupFilePath}' does not exist.");

        // Mandatory safety backup before overwriting existing database
        await CreateBackupAsync(actingUserId, Path.GetDirectoryName(backupFilePath), "Pre-restore automatic safety backup", ct);

        var connStr = _configuration.GetConnectionString("DefaultConnection")!;
        var csb = new SqlConnectionStringBuilder(connStr);
        var dbName = csb.InitialCatalog;
        csb.InitialCatalog = "master";

        await using var conn = new SqlConnection(csb.ConnectionString);
        await conn.OpenAsync(ct);

        await using var cmd = new SqlCommand($@"
ALTER DATABASE [{dbName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
RESTORE DATABASE [{dbName}] FROM DISK = @path WITH REPLACE;
ALTER DATABASE [{dbName}] SET MULTI_USER;", conn);
        cmd.CommandTimeout = 600;
        cmd.Parameters.AddWithValue("@path", backupFilePath);
        await cmd.ExecuteNonQueryAsync(ct);

        await _audit.LogAsync(actingUserId, null, "DatabaseRestored", ModuleCodes.Backup,
            nameof(BackupHistory), null, null, new { DatabaseName = dbName, RestoredFrom = Path.GetFileName(backupFilePath) },
            $"Restored SQL Server database '{dbName}' from '{Path.GetFileName(backupFilePath)}'.", ct);
    }
}
