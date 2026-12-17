using AttendancePayroll.Application.DTOs;
using AttendancePayroll.Application.Interfaces;
using AttendancePayroll.Domain.Constants;
using AttendancePayroll.Domain.Entities;

namespace AttendancePayroll.Application.Services;

public sealed class LoginHistoryService : ILoginHistoryService
{
    private readonly ILoginHistoryRepository _loginHistoryRepository;
    private readonly IPermissionService _permissionService;

    public LoginHistoryService(
        ILoginHistoryRepository loginHistoryRepository,
        IPermissionService permissionService)
    {
        _loginHistoryRepository = loginHistoryRepository;
        _permissionService = permissionService;
    }

    public async Task<PagedResult<LoginHistoryDto>> GetLoginHistoryAsync(Guid actingUserId, LoginHistoryFilterDto filter, CancellationToken ct = default)
    {
        await _permissionService.EnsurePermissionAsync(actingUserId, PermissionCodes.LoginHistoryView, ct);

        var paged = await _loginHistoryRepository.QueryAsync(filter, ct);
        var items = paged.Items.Select(MapToDto).ToList();
        return new PagedResult<LoginHistoryDto>(items, paged.TotalCount, paged.PageNumber, paged.PageSize);
    }

    internal static LoginHistoryDto MapToDto(LoginHistory lh) =>
        new(
            lh.LoginHistoryId,
            lh.UserId,
            lh.User?.Username ?? lh.AttemptedUsername,
            lh.LoginTimeUtc,
            lh.LogoutTimeUtc,
            lh.Success,
            lh.FailureReason,
            lh.MachineName);
}
