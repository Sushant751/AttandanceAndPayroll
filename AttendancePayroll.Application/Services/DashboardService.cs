using AttendancePayroll.Application.DTOs;
using AttendancePayroll.Application.Interfaces;
using AttendancePayroll.Domain.Constants;

namespace AttendancePayroll.Application.Services;

public sealed class DashboardService : IDashboardService
{
    private readonly IUserRepository _userRepository;
    private readonly IRoleRepository _roleRepository;
    private readonly ILoginHistoryRepository _loginHistoryRepository;
    private readonly IAuditLogRepository _auditLogRepository;
    private readonly IPermissionService _permissionService;

    public DashboardService(
        IUserRepository userRepository,
        IRoleRepository roleRepository,
        ILoginHistoryRepository loginHistoryRepository,
        IAuditLogRepository auditLogRepository,
        IPermissionService permissionService)
    {
        _userRepository = userRepository;
        _roleRepository = roleRepository;
        _loginHistoryRepository = loginHistoryRepository;
        _auditLogRepository = auditLogRepository;
        _permissionService = permissionService;
    }

    public async Task<DashboardSummaryDto> GetSummaryAsync(Guid actingUserId, CancellationToken ct = default)
    {
        await _permissionService.EnsurePermissionAsync(actingUserId, PermissionCodes.DashboardView, ct);

        var (total, active, inactive, locked) = await _userRepository.GetCountsAsync(ct);
        var totalRoles = await _roleRepository.GetTotalCountAsync(ct);
        var recentLogins24h = await _loginHistoryRepository.GetSuccessfulLoginsCountSinceAsync(DateTime.UtcNow.AddHours(-24), ct);

        var recentActivity = (await _auditLogRepository.GetRecentAsync(10, ct: ct))
            .Select(AuditLogService.MapToDto)
            .ToList();

        var recentLogins = (await _loginHistoryRepository.GetRecentAsync(10, ct))
            .Select(LoginHistoryService.MapToDto)
            .ToList();

        var systemChanges = (await _auditLogRepository.GetRecentAsync(8, ModuleCodes.Settings, ct))
            .Select(AuditLogService.MapToDto)
            .ToList();

        return new DashboardSummaryDto(
            total,
            active,
            inactive,
            locked,
            totalRoles,
            recentLogins24h,
            recentActivity,
            recentLogins,
            systemChanges);
    }
}
