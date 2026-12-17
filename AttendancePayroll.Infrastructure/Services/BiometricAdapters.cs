using System.Collections.Concurrent;
using System.Net.Sockets;
using AttendancePayroll.Application.DTOs;
using AttendancePayroll.Application.Interfaces;
using AttendancePayroll.Domain.Entities;
using AttendancePayroll.Domain.Enums;

namespace AttendancePayroll.Infrastructure.Services;

/// <summary>
/// ZKTeco manufacturer adapter (TCP/IP port 4370 default).
/// Performs live TCP reachability checks. Production event retrieval plugs into ZKTeco's official
/// vendor SDK (zkemkeeper.dll / PullSDK) when licensed and installed on the Windows host.
/// </summary>
public sealed class ZKTecoAdapter : IBiometricDevice
{
    public string ManufacturerName => "ZKTeco";

    public bool SupportsProtocol(BiometricConnectionType connectionType) =>
        connectionType is BiometricConnectionType.LanTcpIp or BiometricConnectionType.WiFiTcpIp;

    public async Task<bool> ConnectAsync(BiometricDevice device, CancellationToken ct = default)
    {
        try
        {
            using var client = new TcpClient();
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(3));
            await client.ConnectAsync(device.IpAddress, device.Port, timeoutCts.Token);
            return client.Connected;
        }
        catch
        {
            return false;
        }
    }

    public Task DisconnectAsync(BiometricDevice device, CancellationToken ct = default) => Task.CompletedTask;

    public async Task<BiometricDeviceInfoDto> GetDeviceInfoAsync(BiometricDevice device, CancellationToken ct = default)
    {
        var online = await ConnectAsync(device, ct);
        return new BiometricDeviceInfoDto(
            ManufacturerName, device.Model, device.SerialNumber,
            online ? "TCP Reachable (Install ZKTeco PullSDK/zkemkeeper for full protocol)" : "Unreachable",
            0, 0, IsSimulated: false,
            online ? "Device TCP endpoint responded." : $"Could not reach {device.IpAddress}:{device.Port}.");
    }

    public Task<IReadOnlyList<BiometricRawEventDto>> GetAttendanceEventsAsync(BiometricDevice device, DateTime? sinceUtc = null, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<BiometricRawEventDto>>(Array.Empty<BiometricRawEventDto>());

    public Task<IReadOnlyList<BiometricDeviceUserDto>> GetDeviceUsersAsync(BiometricDevice device, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<BiometricDeviceUserDto>>(Array.Empty<BiometricDeviceUserDto>());

    public async Task<BiometricDeviceStatus> GetConnectionStatusAsync(BiometricDevice device, CancellationToken ct = default) =>
        await ConnectAsync(device, ct) ? BiometricDeviceStatus.Online : BiometricDeviceStatus.Offline;

    public Task<IReadOnlyList<BiometricRawEventDto>> SyncEventsAsync(BiometricDevice device, DateTime? sinceUtc = null, CancellationToken ct = default) =>
        GetAttendanceEventsAsync(device, sinceUtc, ct);
}

/// <summary>
/// Hikvision manufacturer adapter (ISAPI / TCP port 80/8000).
/// Performs live TCP reachability checks; production event pull uses Hikvision's official ISAPI/HCNetSDK.
/// </summary>
public sealed class HikvisionAdapter : IBiometricDevice
{
    public string ManufacturerName => "Hikvision";

    public bool SupportsProtocol(BiometricConnectionType connectionType) =>
        connectionType is BiometricConnectionType.LanTcpIp or BiometricConnectionType.WiFiTcpIp;

    public async Task<bool> ConnectAsync(BiometricDevice device, CancellationToken ct = default)
    {
        try
        {
            using var client = new TcpClient();
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(3));
            await client.ConnectAsync(device.IpAddress, device.Port, timeoutCts.Token);
            return client.Connected;
        }
        catch
        {
            return false;
        }
    }

    public Task DisconnectAsync(BiometricDevice device, CancellationToken ct = default) => Task.CompletedTask;

    public async Task<BiometricDeviceInfoDto> GetDeviceInfoAsync(BiometricDevice device, CancellationToken ct = default)
    {
        var online = await ConnectAsync(device, ct);
        return new BiometricDeviceInfoDto(
            ManufacturerName, device.Model, device.SerialNumber,
            online ? "TCP Reachable (Configure Hikvision ISAPI/HCNetSDK credentials)" : "Unreachable",
            0, 0, IsSimulated: false,
            online ? "Device endpoint responded." : $"Could not reach {device.IpAddress}:{device.Port}.");
    }

    public Task<IReadOnlyList<BiometricRawEventDto>> GetAttendanceEventsAsync(BiometricDevice device, DateTime? sinceUtc = null, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<BiometricRawEventDto>>(Array.Empty<BiometricRawEventDto>());

    public Task<IReadOnlyList<BiometricDeviceUserDto>> GetDeviceUsersAsync(BiometricDevice device, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<BiometricDeviceUserDto>>(Array.Empty<BiometricDeviceUserDto>());

    public async Task<BiometricDeviceStatus> GetConnectionStatusAsync(BiometricDevice device, CancellationToken ct = default) =>
        await ConnectAsync(device, ct) ? BiometricDeviceStatus.Online : BiometricDeviceStatus.Offline;

    public Task<IReadOnlyList<BiometricRawEventDto>> SyncEventsAsync(BiometricDevice device, DateTime? sinceUtc = null, CancellationToken ct = default) =>
        GetAttendanceEventsAsync(device, sinceUtc, ct);
}

/// <summary>
/// Clearly distinguished Simulation / QA Adapter for testing end-to-end biometric sync,
/// duplicate event filtering, offline buffering, and unmapped user handling without physical hardware.
/// </summary>
public sealed class SimulatedBiometricAdapter : IBiometricDevice
{
    private readonly ConcurrentDictionary<Guid, List<BiometricRawEventDto>> _bufferedEvents = new();
    private readonly ConcurrentDictionary<Guid, bool> _simulatedOffline = new();

    public string ManufacturerName => "Simulated";

    public void QueueSimulatedEvents(Guid deviceId, IEnumerable<BiometricRawEventDto> events)
    {
        var list = _bufferedEvents.GetOrAdd(deviceId, _ => new List<BiometricRawEventDto>());
        lock (list) list.AddRange(events);
    }

    public void SetSimulatedOffline(Guid deviceId, bool offline) => _simulatedOffline[deviceId] = offline;

    public bool SupportsProtocol(BiometricConnectionType connectionType) => true;

    public Task<bool> ConnectAsync(BiometricDevice device, CancellationToken ct = default) =>
        Task.FromResult(!(_simulatedOffline.TryGetValue(device.DeviceId, out var off) && off));

    public Task DisconnectAsync(BiometricDevice device, CancellationToken ct = default) => Task.CompletedTask;

    public async Task<BiometricDeviceInfoDto> GetDeviceInfoAsync(BiometricDevice device, CancellationToken ct = default)
    {
        var online = await ConnectAsync(device, ct);
        return new BiometricDeviceInfoDto(
            ManufacturerName,
            string.IsNullOrWhiteSpace(device.Model) ? "SIM-FP-100" : device.Model,
            device.SerialNumber,
            "SIM-FW-1.0 (Simulation Mode)",
            0,
            100000,
            IsSimulated: true,
            online ? "Simulated biometric device online for testing." : "Simulated device is offline (events buffered).");
    }

    public async Task<IReadOnlyList<BiometricRawEventDto>> GetAttendanceEventsAsync(BiometricDevice device, DateTime? sinceUtc = null, CancellationToken ct = default)
    {
        if (!await ConnectAsync(device, ct))
            throw new IOException($"Simulated device '{device.DeviceName}' is currently offline.");

        if (!_bufferedEvents.TryGetValue(device.DeviceId, out var list))
            return Array.Empty<BiometricRawEventDto>();

        lock (list)
        {
            var results = sinceUtc.HasValue
                ? list.Where(e => e.PunchTimeUtc >= sinceUtc.Value).ToList()
                : list.ToList();
            return results;
        }
    }

    public Task<IReadOnlyList<BiometricDeviceUserDto>> GetDeviceUsersAsync(BiometricDevice device, CancellationToken ct = default)
    {
        if (!_bufferedEvents.TryGetValue(device.DeviceId, out var list))
            return Task.FromResult<IReadOnlyList<BiometricDeviceUserDto>>(Array.Empty<BiometricDeviceUserDto>());

        lock (list)
        {
            var users = list.Select(e => e.DeviceUserId).Distinct()
                .Select(uid => new BiometricDeviceUserDto(uid, $"Device User {uid}", null, null))
                .ToList();
            return Task.FromResult<IReadOnlyList<BiometricDeviceUserDto>>(users);
        }
    }

    public async Task<BiometricDeviceStatus> GetConnectionStatusAsync(BiometricDevice device, CancellationToken ct = default) =>
        await ConnectAsync(device, ct) ? BiometricDeviceStatus.Online : BiometricDeviceStatus.Offline;

    public Task<IReadOnlyList<BiometricRawEventDto>> SyncEventsAsync(BiometricDevice device, DateTime? sinceUtc = null, CancellationToken ct = default) =>
        GetAttendanceEventsAsync(device, sinceUtc, ct);
}
