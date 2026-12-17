using AttendancePayroll.Application.Authorization;
using AttendancePayroll.Application.Interfaces;
using AttendancePayroll.Application.Services;
using Microsoft.Extensions.DependencyInjection;

namespace AttendancePayroll.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddMemoryCache();
        services.AddSingleton<ISessionContext, SessionContext>();

        services.AddScoped<IPermissionService, PermissionService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IUserService, UserService>();
        services.AddScoped<IRoleService, RoleService>();
        services.AddScoped<IPermissionManagementService, PermissionManagementService>();
        services.AddScoped<IDashboardService, DashboardService>();
        services.AddScoped<IAuditLogService, AuditLogService>();
        services.AddScoped<ILoginHistoryService, LoginHistoryService>();
        services.AddScoped<ISettingsService, SettingsService>();

        return services;
    }
}
