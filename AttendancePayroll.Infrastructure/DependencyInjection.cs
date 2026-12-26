using AttendancePayroll.Application.Interfaces;
using AttendancePayroll.Infrastructure.Data;
using AttendancePayroll.Infrastructure.Repositories;
using AttendancePayroll.Infrastructure.Security;
using AttendancePayroll.Infrastructure.Seed;
using AttendancePayroll.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AttendancePayroll.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<AttendancePayrollDbContext>((sp, options) =>
        {
            var cfg = sp.GetService<IConfiguration>() ?? configuration;
            var connectionString = cfg.GetConnectionString("DefaultConnection")
                ?? "Server=localhost;Database=AttendancePayrollDb;Trusted_Connection=True;TrustServerCertificate=True;";

            options.UseSqlServer(connectionString, sql =>
            {
                sql.MigrationsAssembly(typeof(AttendancePayrollDbContext).Assembly.FullName);
                sql.CommandTimeout(120);
                sql.EnableRetryOnFailure(maxRetryCount: 3, maxRetryDelay: TimeSpan.FromSeconds(5), errorNumbersToAdd: null);
            });
            options.ConfigureWarnings(w => w.Log(RelationalEventId.PendingModelChangesWarning));
        });

        // Phase 1 repositories & core security
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IRoleRepository, RoleRepository>();
        services.AddScoped<IPermissionRepository, PermissionRepository>();
        services.AddScoped<ILoginHistoryRepository, LoginHistoryRepository>();
        services.AddScoped<IAuditLogRepository, AuditLogRepository>();
        services.AddScoped<ISystemSettingRepository, SystemSettingRepository>();
        services.AddScoped<IUnitOfWork, EfUnitOfWork>();

        services.AddSingleton<IPasswordHasher, BcryptPasswordHasher>();
        services.AddSingleton<ISensitiveDataProtector, AesSensitiveDataProtector>();
        services.AddScoped<SystemDataSeeder>();
        services.AddScoped<IDatabaseInitializer, DatabaseInitializer>();
        services.AddSingleton<IDatabaseConnectionManager, DatabaseConnectionManager>();
        services.AddSingleton<IExcelExportService, ExcelExportService>();

        // Phase 2 - 14 enterprise services
        services.AddScoped<IOrganizationService, OrganizationService>();
        services.AddScoped<IEmployeeService, EmployeeService>();
        services.AddScoped<IShiftService, ShiftService>();
        services.AddScoped<IHolidayLeaveService, HolidayLeaveService>();

        services.AddSingleton<SimulatedBiometricAdapter>();
        services.AddSingleton<IBiometricDevice>(sp => sp.GetRequiredService<SimulatedBiometricAdapter>());
        services.AddSingleton<IBiometricDevice, ZKTecoAdapter>();
        services.AddSingleton<IBiometricDevice, HikvisionAdapter>();
        services.AddScoped<IBiometricService, BiometricService>();
        services.AddHostedService<BiometricSyncBackgroundService>();

        services.AddScoped<AttendanceAndOvertimeService>();
        services.AddScoped<IAttendanceService>(sp => sp.GetRequiredService<AttendanceAndOvertimeService>());
        services.AddScoped<IOvertimeService>(sp => sp.GetRequiredService<AttendanceAndOvertimeService>());

        services.AddScoped<PayrollAndLoansService>();
        services.AddScoped<IPayrollService>(sp => sp.GetRequiredService<PayrollAndLoansService>());
        services.AddScoped<ILoanService>(sp => sp.GetRequiredService<PayrollAndLoansService>());

        services.AddScoped<PayslipAndReportingService>();
        services.AddScoped<IPayslipService>(sp => sp.GetRequiredService<PayslipAndReportingService>());
        services.AddScoped<IReportingService>(sp => sp.GetRequiredService<PayslipAndReportingService>());

        services.AddScoped<INotificationService, NotificationService>();
        services.AddSingleton<IEmailNotificationChannel, LoggingEmailNotificationChannel>();
        services.AddSingleton<ISmsNotificationChannel, LoggingSmsNotificationChannel>();
        services.AddScoped<IBackupRestoreService, BackupRestoreService>();

        return services;
    }
}
