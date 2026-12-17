using AttendancePayroll.Application;
using AttendancePayroll.Application.DTOs;
using AttendancePayroll.Application.Interfaces;
using AttendancePayroll.Infrastructure.Data;
using AttendancePayroll.Infrastructure.Repositories;
using AttendancePayroll.Infrastructure.Security;
using AttendancePayroll.Infrastructure.Seed;
using AttendancePayroll.Infrastructure.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace AttendancePayroll.Tests.Integration;

public sealed class TestEnvironment : IAsyncDisposable
{
    private readonly SqliteConnection _connection;
    private readonly ServiceProvider _serviceProvider;
    private readonly IServiceScope _scope;

    private TestEnvironment(SqliteConnection connection, ServiceProvider serviceProvider, IServiceScope scope)
    {
        _connection = connection;
        _serviceProvider = serviceProvider;
        _scope = scope;
    }

    public IServiceProvider Services => _scope.ServiceProvider;
    public AttendancePayrollDbContext DbContext => Services.GetRequiredService<AttendancePayrollDbContext>();
    public IAuthService AuthService => Services.GetRequiredService<IAuthService>();
    public IUserService UserService => Services.GetRequiredService<IUserService>();
    public IRoleService RoleService => Services.GetRequiredService<IRoleService>();
    public IPermissionService PermissionService => Services.GetRequiredService<IPermissionService>();
    public IPermissionManagementService PermissionManagementService => Services.GetRequiredService<IPermissionManagementService>();
    public IAuditLogService AuditLogService => Services.GetRequiredService<IAuditLogService>();
    public ILoginHistoryService LoginHistoryService => Services.GetRequiredService<ILoginHistoryService>();
    public IDashboardService DashboardService => Services.GetRequiredService<IDashboardService>();
    public ISettingsService SettingsService => Services.GetRequiredService<ISettingsService>();
    public ISessionContext SessionContext => Services.GetRequiredService<ISessionContext>();

    // Phase 2 - 14 services
    public IOrganizationService OrganizationService => Services.GetRequiredService<IOrganizationService>();
    public IEmployeeService EmployeeService => Services.GetRequiredService<IEmployeeService>();
    public IShiftService ShiftService => Services.GetRequiredService<IShiftService>();
    public IHolidayLeaveService HolidayLeaveService => Services.GetRequiredService<IHolidayLeaveService>();
    public IBiometricService BiometricService => Services.GetRequiredService<IBiometricService>();
    public SimulatedBiometricAdapter SimulatedBiometric => Services.GetRequiredService<SimulatedBiometricAdapter>();
    public IAttendanceService AttendanceService => Services.GetRequiredService<IAttendanceService>();
    public IOvertimeService OvertimeService => Services.GetRequiredService<IOvertimeService>();
    public IPayrollService PayrollService => Services.GetRequiredService<IPayrollService>();
    public ILoanService LoanService => Services.GetRequiredService<ILoanService>();
    public IPayslipService PayslipService => Services.GetRequiredService<IPayslipService>();
    public IReportingService ReportingService => Services.GetRequiredService<IReportingService>();
    public INotificationService NotificationService => Services.GetRequiredService<INotificationService>();

    public static async Task<TestEnvironment> CreateAsync()
    {
        var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();

        var services = new ServiceCollection();
        services.AddLogging(b => b.SetMinimumLevel(LogLevel.Warning));
        services.AddApplication();

        services.AddDbContext<AttendancePayrollDbContext>(opts => opts.UseSqlite(connection));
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
        services.AddSingleton<IExcelExportService, ExcelExportService>();

        services.AddScoped<IOrganizationService, OrganizationService>();
        services.AddScoped<IEmployeeService, EmployeeService>();
        services.AddScoped<IShiftService, ShiftService>();
        services.AddScoped<IHolidayLeaveService, HolidayLeaveService>();
        services.AddSingleton<SimulatedBiometricAdapter>();
        services.AddSingleton<IBiometricDevice>(sp => sp.GetRequiredService<SimulatedBiometricAdapter>());
        services.AddSingleton<IBiometricDevice, ZKTecoAdapter>();
        services.AddSingleton<IBiometricDevice, HikvisionAdapter>();
        services.AddScoped<IBiometricService, BiometricService>();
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

        var provider = services.BuildServiceProvider();
        var scope = provider.CreateScope();

        var db = scope.ServiceProvider.GetRequiredService<AttendancePayrollDbContext>();
        await db.Database.EnsureCreatedAsync();

        var seeder = scope.ServiceProvider.GetRequiredService<SystemDataSeeder>();
        await seeder.SeedAsync();

        return new TestEnvironment(connection, provider, scope);
    }

    public async Task<UserDetailDto> CreateDeveloperAdminAsync(
        string username = "devadmin",
        string password = "DevAdmin@2026!")
    {
        return await AuthService.CompleteFirstRunSetupAsync(new FirstRunSetupRequestDto(
            "Developer Administrator",
            username,
            "devadmin@enterprise.local",
            password,
            password));
    }

    public async ValueTask DisposeAsync()
    {
        _scope.Dispose();
        await _serviceProvider.DisposeAsync();
        await _connection.DisposeAsync();
    }
}
