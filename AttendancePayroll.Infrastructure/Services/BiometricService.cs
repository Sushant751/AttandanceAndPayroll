using AttendancePayroll.Application.DTOs;
using AttendancePayroll.Application.Interfaces;
using AttendancePayroll.Domain.Constants;
using AttendancePayroll.Domain.Entities;
using AttendancePayroll.Domain.Enums;
using AttendancePayroll.Domain.Exceptions;
using AttendancePayroll.Infrastructure.Data;
using AttendancePayroll.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;

namespace AttendancePayroll.Infrastructure.Services;

public sealed class BiometricService : IBiometricService
{
    private readonly AttendancePayrollDbContext _db;
    private readonly IEnumerable<IBiometricDevice> _adapters;
    private readonly ISensitiveDataProtector _protector;
    private readonly IPermissionService _permissions;
    private readonly IAttendanceService _attendanceService;
    private readonly INotificationService _notifications;
    private readonly IAuditLogService _audit;

    public BiometricService(
        AttendancePayrollDbContext db,
        IEnumerable<IBiometricDevice> adapters,
        ISensitiveDataProtector protector,
        IPermissionService permissions,
        IAttendanceService attendanceService,
        INotificationService notifications,
        IAuditLogService audit)
    {
        _db = db;
        _adapters = adapters;
        _protector = protector;
        _permissions = permissions;
        _attendanceService = attendanceService;
        _notifications = notifications;
        _audit = audit;
    }

    public async Task<IReadOnlyList<BiometricDeviceDto>> GetDevicesAsync(Guid actingUserId, CancellationToken ct = default)
    {
        await _permissions.EnsurePermissionAsync(actingUserId, PermissionCodes.BiometricView, ct);
        var scope = await CompanyScopeHelper.ResolveCompanyIdAsync(_db, actingUserId, ct);
        var q = _db.BiometricDevices.AsNoTracking().Include(d => d.Branch).AsQueryable();
        if (scope.HasValue) q = q.Where(d => d.Branch.CompanyId == scope.Value);
        return await q
            .OrderBy(d => d.DeviceName)
            .Select(d => new BiometricDeviceDto(
                d.DeviceId, d.DeviceName, d.Manufacturer, d.Model, d.SerialNumber,
                d.IpAddress, d.Port, d.ConnectionType, d.BranchId, d.Branch.BranchName,
                d.Location, d.Status, d.LastSyncAtUtc, d.SyncIntervalMinutes, d.IsEnabled))
            .ToListAsync(ct);
    }

    public async Task<BiometricDeviceDto> SaveDeviceAsync(Guid actingUserId, SaveBiometricDeviceRequestDto request, CancellationToken ct = default)
    {
        var isNew = !request.DeviceId.HasValue || request.DeviceId.Value == Guid.Empty;
        await _permissions.EnsurePermissionAsync(actingUserId, isNew ? PermissionCodes.BiometricAdd : PermissionCodes.BiometricEdit, ct);

        if (string.IsNullOrWhiteSpace(request.DeviceName) || string.IsNullOrWhiteSpace(request.SerialNumber) || string.IsNullOrWhiteSpace(request.IpAddress))
            throw new ValidationException("Device Name, Serial Number, and IP Address are required.");

        var serial = request.SerialNumber.Trim().ToUpperInvariant();
        BiometricDevice device;
        if (isNew)
        {
            if (await _db.BiometricDevices.AnyAsync(d => d.SerialNumber == serial, ct))
                throw new ValidationException($"Biometric device with serial '{serial}' already exists.");
            device = new BiometricDevice { DeviceId = Guid.NewGuid(), CreatedAtUtc = DateTime.UtcNow };
            await _db.BiometricDevices.AddAsync(device, ct);
        }
        else
        {
            device = await _db.BiometricDevices.FirstOrDefaultAsync(d => d.DeviceId == request.DeviceId!.Value, ct)
                ?? throw new EntityNotFoundException(nameof(BiometricDevice), request.DeviceId!.Value);
            device.UpdatedAtUtc = DateTime.UtcNow;
        }

        device.DeviceName = request.DeviceName.Trim();
        device.Manufacturer = request.Manufacturer.Trim();
        device.Model = request.Model.Trim();
        device.SerialNumber = serial;
        device.IpAddress = request.IpAddress.Trim();
        device.Port = request.Port <= 0 ? 4370 : request.Port;
        device.ConnectionType = request.ConnectionType;
        if (!string.IsNullOrWhiteSpace(request.CredentialPlaintext))
            device.CredentialEncrypted = _protector.Protect(request.CredentialPlaintext);
        device.BranchId = request.BranchId;
        device.Location = request.Location?.Trim();
        device.SyncIntervalMinutes = Math.Clamp(request.SyncIntervalMinutes, 1, 1440);
        device.IsEnabled = request.IsEnabled;

        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(actingUserId, null, isNew ? "BiometricDeviceAdded" : "BiometricDeviceUpdated", ModuleCodes.Biometric,
            nameof(BiometricDevice), device.DeviceId.ToString(), null,
            new { device.DeviceName, device.Manufacturer, device.SerialNumber, device.IpAddress, device.Port },
            $"{(isNew ? "Registered" : "Updated")} biometric device '{device.DeviceName}'.", ct);

        var branchName = await _db.Branches.Where(b => b.BranchId == device.BranchId).Select(b => b.BranchName).FirstOrDefaultAsync(ct) ?? "";
        return new BiometricDeviceDto(device.DeviceId, device.DeviceName, device.Manufacturer, device.Model, device.SerialNumber,
            device.IpAddress, device.Port, device.ConnectionType, device.BranchId, branchName,
            device.Location, device.Status, device.LastSyncAtUtc, device.SyncIntervalMinutes, device.IsEnabled);
    }

    public async Task DeleteDeviceAsync(Guid actingUserId, Guid deviceId, CancellationToken ct = default)
    {
        await _permissions.EnsurePermissionAsync(actingUserId, PermissionCodes.BiometricDelete, ct);
        var device = await _db.BiometricDevices.FirstOrDefaultAsync(d => d.DeviceId == deviceId, ct)
            ?? throw new EntityNotFoundException(nameof(BiometricDevice), deviceId);

        _db.BiometricDevices.Remove(device);
        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(actingUserId, null, "BiometricDeviceDeleted", ModuleCodes.Biometric,
            nameof(BiometricDevice), deviceId.ToString(), new { device.DeviceName, device.SerialNumber }, null,
            $"Removed biometric device '{device.DeviceName}'.", ct);
    }

    public async Task<(bool Connected, BiometricDeviceInfoDto? Info, string Message)> TestConnectionAsync(Guid actingUserId, Guid deviceId, CancellationToken ct = default)
    {
        await _permissions.EnsurePermissionAsync(actingUserId, PermissionCodes.BiometricSync, ct);
        var device = await _db.BiometricDevices.FirstOrDefaultAsync(d => d.DeviceId == deviceId, ct)
            ?? throw new EntityNotFoundException(nameof(BiometricDevice), deviceId);

        var adapter = ResolveAdapter(device);
        var connected = await adapter.ConnectAsync(device, ct);
        var info = await adapter.GetDeviceInfoAsync(device, ct);

        device.Status = connected ? BiometricDeviceStatus.Online : BiometricDeviceStatus.Offline;
        await _db.SaveChangesAsync(ct);

        return (connected, info, info.Notes);
    }

    public async Task<BiometricSyncResultDto> SyncDeviceAsync(Guid actingUserId, Guid deviceId, CancellationToken ct = default)
    {
        await _permissions.EnsurePermissionAsync(actingUserId, PermissionCodes.BiometricSync, ct);
        var result = await SyncDeviceInternalAsync(deviceId, ct);

        await _audit.LogAsync(actingUserId, null, "BiometricDeviceSynced", ModuleCodes.Biometric,
            nameof(BiometricDevice), deviceId.ToString(), null,
            new { result.Succeeded, result.EventsFetched, result.EventsProcessed, result.DuplicatesSkipped, result.UnmappedUsersCount },
            $"Manual sync for '{result.DeviceName}': {result.EventsProcessed} processed, {result.DuplicatesSkipped} duplicates skipped.", ct);

        return result;
    }

    public Task<BiometricSyncResultDto> SyncDeviceSystemAsync(Guid deviceId, CancellationToken ct = default) =>
        SyncDeviceInternalAsync(deviceId, ct);

    private async Task<BiometricSyncResultDto> SyncDeviceInternalAsync(Guid deviceId, CancellationToken ct)
    {
        var device = await _db.BiometricDevices.FirstOrDefaultAsync(d => d.DeviceId == deviceId, ct)
            ?? throw new EntityNotFoundException(nameof(BiometricDevice), deviceId);

        var syncLog = new BiometricSyncLog
        {
            SyncLogId = Guid.NewGuid(),
            DeviceId = deviceId,
            StartedAtUtc = DateTime.UtcNow
        };

        var adapter = ResolveAdapter(device);
        var affectedEmpDates = new HashSet<(Guid EmpId, DateTime Date)>();

        try
        {
            device.Status = BiometricDeviceStatus.Syncing;
            await _db.SaveChangesAsync(ct);

            var events = await adapter.SyncEventsAsync(device, null, ct);
            syncLog.EventsFetched = events.Count;

            // Load employee mapping lookup (both explicit BiometricDeviceUsers and Employee.BiometricDeviceUserId)
            var empByBioId = await _db.Employees.AsNoTracking()
                .Where(e => !e.IsDeleted && e.BiometricDeviceUserId != null)
                .ToDictionaryAsync(e => e.BiometricDeviceUserId!, e => e.EmployeeId, StringComparer.OrdinalIgnoreCase, ct);

            var deviceUserMappings = await _db.BiometricDeviceUsers
                .Where(u => u.DeviceId == deviceId)
                .ToDictionaryAsync(u => u.DeviceUserId, StringComparer.OrdinalIgnoreCase, ct);

            foreach (var ev in events)
            {
                var idempotencyKey = $"{deviceId:N}|{ev.DeviceUserId.Trim().ToUpperInvariant()}|{ev.PunchTimeUtc:yyyyMMddHHmmss}";
                if (await _db.BiometricAttendanceLogs.AnyAsync(l => l.IdempotencyKey == idempotencyKey, ct))
                {
                    syncLog.DuplicatesSkipped++;
                    continue;
                }

                // Resolve employee mapping
                Guid? employeeId = null;
                if (deviceUserMappings.TryGetValue(ev.DeviceUserId, out var devUser))
                {
                    devUser.LastSeenAtUtc = DateTime.UtcNow;
                    employeeId = devUser.MappedEmployeeId;
                }
                else
                {
                    empByBioId.TryGetValue(ev.DeviceUserId, out var directEmpId);
                    employeeId = directEmpId == Guid.Empty ? null : directEmpId;

                    var newDevUser = new BiometricDeviceUser
                    {
                        DeviceUserRecordId = Guid.NewGuid(),
                        DeviceId = deviceId,
                        DeviceUserId = ev.DeviceUserId,
                        MappedEmployeeId = employeeId,
                        LastSeenAtUtc = DateTime.UtcNow
                    };
                    await _db.BiometricDeviceUsers.AddAsync(newDevUser, ct);
                    deviceUserMappings[ev.DeviceUserId] = newDevUser;
                }

                if (!employeeId.HasValue && empByBioId.TryGetValue(ev.DeviceUserId, out var fallbackId))
                {
                    employeeId = fallbackId;
                    deviceUserMappings[ev.DeviceUserId].MappedEmployeeId = fallbackId;
                }

                var rawLog = new BiometricAttendanceLog
                {
                    RawLogId = Guid.NewGuid(),
                    DeviceId = deviceId,
                    DeviceUserId = ev.DeviceUserId,
                    EmployeeId = employeeId,
                    PunchTimeUtc = ev.PunchTimeUtc,
                    VerifyMode = ev.VerifyMode,
                    RawDirection = ev.RawDirection,
                    IdempotencyKey = idempotencyKey,
                    IsProcessed = employeeId.HasValue,
                    ProcessingError = employeeId.HasValue ? null : "Unmapped biometric user ID.",
                    ReceivedAtUtc = DateTime.UtcNow
                };
                await _db.BiometricAttendanceLogs.AddAsync(rawLog, ct);

                if (employeeId.HasValue)
                {
                    await _db.AttendancePunches.AddAsync(new AttendancePunch
                    {
                        PunchId = Guid.NewGuid(),
                        EmployeeId = employeeId.Value,
                        PunchTimeUtc = ev.PunchTimeUtc,
                        Source = PunchSource.BiometricDevice,
                        DeviceId = deviceId,
                        RawBiometricLogId = rawLog.RawLogId,
                        DirectionHint = ev.RawDirection,
                        CreatedAtUtc = DateTime.UtcNow
                    }, ct);

                    var istDay = IndiaTime.FromUtc(ev.PunchTimeUtc).Date;
                    affectedEmpDates.Add((employeeId.Value, istDay));
                    // Also cover previous Indian business date in case this punch belongs to an overnight shift!
                    affectedEmpDates.Add((employeeId.Value, istDay.AddDays(-1)));
                    syncLog.EventsProcessed++;
                }
                else
                {
                    syncLog.UnmappedUsersCount++;
                }
            }

            syncLog.Succeeded = true;
            syncLog.CompletedAtUtc = DateTime.UtcNow;
            device.Status = BiometricDeviceStatus.Online;
            device.LastSyncAtUtc = syncLog.CompletedAtUtc;

            await _db.BiometricSyncLogs.AddAsync(syncLog, ct);
            await _db.SaveChangesAsync(ct);

            foreach (var (empId, date) in affectedEmpDates)
            {
                await _attendanceService.CalculateDailyAttendanceAsync(empId, date, ct);
            }
        }
        catch (Exception ex)
        {
            syncLog.Succeeded = false;
            syncLog.CompletedAtUtc = DateTime.UtcNow;
            syncLog.ErrorMessage = ex.Message;
            device.Status = BiometricDeviceStatus.Error;

            await _db.BiometricSyncLogs.AddAsync(syncLog, ct);
            await _db.SaveChangesAsync(ct);

            await _notifications.CreateAsync(null, NotificationCategory.Biometric,
                $"Biometric Sync Failed — {device.DeviceName}", ex.Message, ct);
        }

        return new BiometricSyncResultDto(
            syncLog.SyncLogId, device.DeviceId, device.DeviceName, syncLog.Succeeded,
            syncLog.EventsFetched, syncLog.EventsProcessed, syncLog.DuplicatesSkipped,
            syncLog.UnmappedUsersCount, syncLog.ErrorMessage, syncLog.CompletedAtUtc ?? DateTime.UtcNow);
    }

    public async Task<IReadOnlyList<BiometricSyncResultDto>> GetSyncLogsAsync(Guid actingUserId, Guid? deviceId = null, int take = 50, CancellationToken ct = default)
    {
        await _permissions.EnsurePermissionAsync(actingUserId, PermissionCodes.BiometricView, ct);
        var scope = await CompanyScopeHelper.ResolveCompanyIdAsync(_db, actingUserId, ct);
        var q = _db.BiometricSyncLogs.AsNoTracking().Include(s => s.Device).ThenInclude(d => d.Branch).AsQueryable();
        if (scope.HasValue) q = q.Where(s => s.Device.Branch.CompanyId == scope.Value);
        if (deviceId.HasValue && deviceId.Value != Guid.Empty) q = q.Where(s => s.DeviceId == deviceId.Value);

        return await q.OrderByDescending(s => s.StartedAtUtc).Take(take)
            .Select(s => new BiometricSyncResultDto(
                s.SyncLogId, s.DeviceId, s.Device.DeviceName, s.Succeeded,
                s.EventsFetched, s.EventsProcessed, s.DuplicatesSkipped,
                s.UnmappedUsersCount, s.ErrorMessage, s.CompletedAtUtc ?? s.StartedAtUtc))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<BiometricDeviceUserDto>> GetDeviceUsersAsync(Guid actingUserId, Guid deviceId, CancellationToken ct = default)
    {
        await _permissions.EnsurePermissionAsync(actingUserId, PermissionCodes.BiometricView, ct);
        var users = await _db.BiometricDeviceUsers.AsNoTracking()
            .Include(u => u.MappedEmployee)
            .Where(u => u.DeviceId == deviceId)
            .OrderBy(u => u.DeviceUserId)
            .ToListAsync(ct);

        return users.Select(u => new BiometricDeviceUserDto(u.DeviceUserId, u.DeviceUserName, u.MappedEmployeeId, u.MappedEmployee?.FullName)).ToList();
    }

    public async Task MapDeviceUserToEmployeeAsync(Guid actingUserId, Guid deviceId, string deviceUserId, Guid employeeId, CancellationToken ct = default)
    {
        await _permissions.EnsurePermissionAsync(actingUserId, PermissionCodes.BiometricEdit, ct);
        var user = await _db.BiometricDeviceUsers.FirstOrDefaultAsync(u => u.DeviceId == deviceId && u.DeviceUserId == deviceUserId, ct);
        if (user is null)
        {
            user = new BiometricDeviceUser
            {
                DeviceUserRecordId = Guid.NewGuid(),
                DeviceId = deviceId,
                DeviceUserId = deviceUserId,
                MappedEmployeeId = employeeId,
                LastSeenAtUtc = DateTime.UtcNow
            };
            await _db.BiometricDeviceUsers.AddAsync(user, ct);
        }
        else
        {
            user.MappedEmployeeId = employeeId;
        }

        // Reprocess previously unmapped raw logs for this device user
        var unmappedLogs = await _db.BiometricAttendanceLogs
            .Where(l => l.DeviceId == deviceId && l.DeviceUserId == deviceUserId && !l.IsProcessed)
            .ToListAsync(ct);

        foreach (var raw in unmappedLogs)
        {
            raw.EmployeeId = employeeId;
            raw.IsProcessed = true;
            raw.ProcessingError = null;
            await _db.AttendancePunches.AddAsync(new AttendancePunch
            {
                PunchId = Guid.NewGuid(),
                EmployeeId = employeeId,
                PunchTimeUtc = raw.PunchTimeUtc,
                Source = PunchSource.BiometricDevice,
                DeviceId = deviceId,
                RawBiometricLogId = raw.RawLogId,
                DirectionHint = raw.RawDirection,
                CreatedAtUtc = DateTime.UtcNow
            }, ct);
        }

        await _db.SaveChangesAsync(ct);

        foreach (var dt in unmappedLogs.Select(l => l.PunchTimeUtc.Date).Distinct())
        {
            await _attendanceService.CalculateDailyAttendanceAsync(employeeId, dt, ct);
        }
    }

    private IBiometricDevice ResolveAdapter(BiometricDevice device)
    {
        if (device.ConnectionType == BiometricConnectionType.Simulated ||
            string.Equals(device.Manufacturer, "Simulated", StringComparison.OrdinalIgnoreCase))
        {
            return _adapters.First(a => a is SimulatedBiometricAdapter);
        }

        return _adapters.FirstOrDefault(a =>
                   string.Equals(a.ManufacturerName, device.Manufacturer, StringComparison.OrdinalIgnoreCase))
               ?? _adapters.First(a => a is ZKTecoAdapter);
    }
}
