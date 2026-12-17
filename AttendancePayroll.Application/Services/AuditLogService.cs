using System.Text.Json;
using System.Text.Json.Nodes;
using AttendancePayroll.Application.DTOs;
using AttendancePayroll.Application.Interfaces;
using AttendancePayroll.Domain.Constants;
using AttendancePayroll.Domain.Entities;

namespace AttendancePayroll.Application.Services;

public sealed class AuditLogService : IAuditLogService
{
    private static readonly HashSet<string> SensitiveFieldNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "Password", "PasswordHash", "CurrentPassword", "NewPassword", "ConfirmPassword",
        "ConfirmNewPassword", "Secret", "ConnectionString", "Token", "ApiKey"
    };

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = false
    };

    private readonly IAuditLogRepository _auditLogRepository;
    private readonly IPermissionService _permissionService;
    private readonly IExcelExportService _excelExportService;
    private readonly IUnitOfWork _unitOfWork;

    public AuditLogService(
        IAuditLogRepository auditLogRepository,
        IPermissionService permissionService,
        IExcelExportService excelExportService,
        IUnitOfWork unitOfWork)
    {
        _auditLogRepository = auditLogRepository;
        _permissionService = permissionService;
        _excelExportService = excelExportService;
        _unitOfWork = unitOfWork;
    }

    public async Task LogAsync(
        Guid? userId,
        string? username,
        string action,
        string module,
        string entityName,
        string? entityId,
        object? oldValues,
        object? newValues,
        string description,
        CancellationToken ct = default)
    {
        var entry = new AuditLog
        {
            AuditId = Guid.NewGuid(),
            UserId = userId,
            Username = username,
            Action = action,
            Module = module,
            EntityName = entityName,
            EntityId = entityId,
            OldValues = SerializeSanitized(oldValues),
            NewValues = SerializeSanitized(newValues),
            Description = description,
            MachineName = Environment.MachineName,
            CreatedAtUtc = DateTime.UtcNow
        };

        await _auditLogRepository.AddAsync(entry, ct);
        await _unitOfWork.SaveChangesAsync(ct);
    }

    public async Task<PagedResult<AuditLogDto>> GetAuditLogsAsync(Guid actingUserId, AuditLogFilterDto filter, CancellationToken ct = default)
    {
        await _permissionService.EnsurePermissionAsync(actingUserId, PermissionCodes.AuditView, ct);

        var paged = await _auditLogRepository.QueryAsync(filter, ct);
        var items = paged.Items.Select(MapToDto).ToList();
        return new PagedResult<AuditLogDto>(items, paged.TotalCount, paged.PageNumber, paged.PageSize);
    }

    public async Task<IReadOnlyList<string>> GetDistinctModulesAsync(Guid actingUserId, CancellationToken ct = default)
    {
        await _permissionService.EnsurePermissionAsync(actingUserId, PermissionCodes.AuditView, ct);
        return await _auditLogRepository.GetDistinctModulesAsync(ct);
    }

    public async Task<IReadOnlyList<string>> GetDistinctActionsAsync(Guid actingUserId, CancellationToken ct = default)
    {
        await _permissionService.EnsurePermissionAsync(actingUserId, PermissionCodes.AuditView, ct);
        return await _auditLogRepository.GetDistinctActionsAsync(ct);
    }

    public async Task ExportToExcelAsync(Guid actingUserId, AuditLogFilterDto filter, string filePath, CancellationToken ct = default)
    {
        await _permissionService.EnsurePermissionAsync(actingUserId, PermissionCodes.AuditExport, ct);

        var rows = await _auditLogRepository.QueryAllForExportAsync(filter, ct);
        var dtos = rows.Select(MapToDto).ToList();
        await _excelExportService.ExportAuditLogsAsync(dtos, filePath, ct);

        await LogAsync(
            actingUserId,
            null,
            "AuditExport",
            ModuleCodes.AuditLogs,
            nameof(AuditLog),
            null,
            null,
            new { ExportedRows = dtos.Count, FileName = Path.GetFileName(filePath) },
            $"Exported {dtos.Count} audit log records to Excel.",
            ct);
    }

    internal static AuditLogDto MapToDto(AuditLog a) =>
        new(
            a.AuditId,
            a.UserId,
            a.User?.Username ?? a.Username ?? "System",
            a.Action,
            a.Module,
            a.EntityName,
            a.EntityId,
            a.OldValues,
            a.NewValues,
            a.Description,
            a.MachineName,
            a.CreatedAtUtc);

    internal static string? SerializeSanitized(object? data)
    {
        if (data is null) return null;

        try
        {
            var node = JsonSerializer.SerializeToNode(data, SerializerOptions);
            SanitizeNode(node);
            return node?.ToJsonString(SerializerOptions);
        }
        catch
        {
            return null;
        }
    }

    private static void SanitizeNode(JsonNode? node)
    {
        if (node is JsonObject obj)
        {
            var keys = obj.Select(kvp => kvp.Key).ToList();
            foreach (var key in keys)
            {
                if (SensitiveFieldNames.Contains(key) ||
                    key.Contains("password", StringComparison.OrdinalIgnoreCase) ||
                    key.Contains("secret", StringComparison.OrdinalIgnoreCase))
                {
                    obj[key] = "[REDACTED]";
                }
                else
                {
                    SanitizeNode(obj[key]);
                }
            }
        }
        else if (node is JsonArray arr)
        {
            foreach (var item in arr)
            {
                SanitizeNode(item);
            }
        }
    }
}
