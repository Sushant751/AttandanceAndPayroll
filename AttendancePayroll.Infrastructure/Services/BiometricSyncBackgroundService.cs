using AttendancePayroll.Application.Interfaces;
using AttendancePayroll.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace AttendancePayroll.Infrastructure.Services;

/// <summary>
/// Hosted Windows background worker that automatically synchronizes enabled biometric devices
/// on their configured SyncIntervalMinutes schedule, with resilient error handling and retry.
/// </summary>
public sealed class BiometricSyncBackgroundService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<BiometricSyncBackgroundService> _logger;

    public BiometricSyncBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<BiometricSyncBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Delay initial poll slightly so app startup & migrations finish first
        try { await Task.Delay(TimeSpan.FromSeconds(20), stoppingToken); }
        catch (OperationCanceledException) { return; }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AttendancePayrollDbContext>();
                var biometricService = scope.ServiceProvider.GetRequiredService<IBiometricService>();

                var now = DateTime.UtcNow;
                var devices = await db.BiometricDevices.AsNoTracking()
                    .Where(d => d.IsEnabled)
                    .ToListAsync(stoppingToken);

                foreach (var device in devices)
                {
                    if (stoppingToken.IsCancellationRequested) break;

                    var due = !device.LastSyncAtUtc.HasValue ||
                              (now - device.LastSyncAtUtc.Value).TotalMinutes >= Math.Max(1, device.SyncIntervalMinutes);

                    if (!due) continue;

                    try
                    {
                        var res = await biometricService.SyncDeviceSystemAsync(device.DeviceId, stoppingToken);
                        _logger.LogInformation(
                            "Auto-synced biometric device {Device}: Success={Success}, Processed={Processed}, Duplicates={Dup}",
                            device.DeviceName, res.Succeeded, res.EventsProcessed, res.DuplicatesSkipped);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Scheduled sync failed for biometric device {Device}. Will retry on next cycle.", device.DeviceName);
                    }
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogDebug(ex, "Biometric background sync cycle skipped (database may not be initialized yet).");
            }

            try { await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken); }
            catch (OperationCanceledException) { break; }
        }
    }
}
