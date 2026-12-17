using System.IO;
using System.Windows;
using System.Windows.Threading;
using AttendancePayroll.Application;
using AttendancePayroll.Application.Interfaces;
using AttendancePayroll.Desktop.Behaviors;
using AttendancePayroll.Desktop.Services;
using AttendancePayroll.Desktop.ViewModels;
using AttendancePayroll.Desktop.ViewModels.AuditLogs;
using AttendancePayroll.Desktop.ViewModels.Dashboard;
using AttendancePayroll.Desktop.ViewModels.Enterprise;
using AttendancePayroll.Desktop.ViewModels.Login;
using AttendancePayroll.Desktop.ViewModels.Permissions;
using AttendancePayroll.Desktop.ViewModels.Roles;
using AttendancePayroll.Desktop.ViewModels.Settings;
using AttendancePayroll.Desktop.ViewModels.Setup;
using AttendancePayroll.Desktop.ViewModels.Users;
using AttendancePayroll.Infrastructure;
using AttendancePayroll.Infrastructure.Logging;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Serilog;

namespace AttendancePayroll.Desktop;

/// <summary>
/// Application composition root using Microsoft.Extensions.Hosting, Dependency Injection, and Serilog.
/// </summary>
public partial class App : System.Windows.Application
{
    private IHost? _host;
    private IServiceScope? _uiScope;
    private DispatcherTimer? _sessionTimer;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var logDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "AttendancePayroll",
            "Logs");

        Log.Logger = SerilogConfiguration.ConfigureApplicationLogger(logDir).CreateLogger();

        RegisterGlobalExceptionHandlers();

        try
        {
            _host = Host.CreateDefaultBuilder()
                .UseSerilog()
                .ConfigureAppConfiguration((_, config) =>
                {
                    config.SetBasePath(AppContext.BaseDirectory);
                    config.AddJsonFile("appsettings.json", optional: false, reloadOnChange: true);
                })
                .ConfigureServices((context, services) =>
                {
                    services.AddApplication();
                    services.AddInfrastructure(context.Configuration);
                    RegisterDesktopServices(services);
                })
                .Build();

            await _host.StartAsync();

            var sessionContext = _host.Services.GetRequiredService<ISessionContext>();
            AuthorizationBehavior.SessionContext = sessionContext;

            // Step 1: Attempt database initialization via EF Core migrations and idempotent seeding
            bool launchSetupWizard;
            using (var initScope = _host.Services.CreateScope())
            {
                var initializer = initScope.ServiceProvider.GetRequiredService<IDatabaseInitializer>();
                var initResult = await initializer.InitializeAsync();

                if (!initResult.Succeeded)
                {
                    Log.Warning("Initial database connection/migration did not succeed ({Error}). Launching Setup Wizard Step 1.", initResult.ErrorMessage);
                    launchSetupWizard = true;
                }
                else
                {
                    launchSetupWizard = initResult.RequiresFirstRunSetup;
                }
            }

            Log.Information("Creating UI scope and resolving MainWindow...");
            _uiScope = _host.Services.CreateScope();
            var mainWindow = _uiScope.ServiceProvider.GetRequiredService<MainWindow>();
            var mainViewModel = _uiScope.ServiceProvider.GetRequiredService<MainWindowViewModel>();
            Log.Information("MainWindow resolved. Showing window...");
            MainWindow = mainWindow;
            mainWindow.Show();
            mainWindow.Activate();
            Log.Information("MainWindow shown. Starting MainWindowViewModel (LaunchSetupWizard={LaunchWizard})...", launchSetupWizard);

            await mainViewModel.StartAsync(launchSetupWizard);
            Log.Information("MainWindowViewModel started successfully. ShellMode={Mode}", mainViewModel.ShellMode);

            StartSessionTimeoutMonitor();
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "Fatal error during application startup.");
            MessageBox.Show(
                $"Application failed to start:\n{ex.Message}",
                "Startup Error",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    private static void RegisterDesktopServices(IServiceCollection services)
    {
        services.AddSingleton<NotificationService>();
        services.AddSingleton<DialogService>();
        services.AddSingleton<ThemeService>();
        services.AddSingleton<UserPreferencesService>();

        services.AddScoped<FirstRunSetupViewModel>();
        services.AddScoped<LoginViewModel>();
        services.AddScoped<DashboardViewModel>();
        services.AddScoped<UsersViewModel>();
        services.AddScoped<RolesViewModel>();
        services.AddScoped<PermissionsViewModel>();
        services.AddScoped<AuditLogsViewModel>();
        services.AddScoped<LoginHistoryViewModel>();
        services.AddScoped<SettingsViewModel>();
        services.AddScoped<OrganizationViewModel>();
        services.AddScoped<EmployeesViewModel>();
        services.AddScoped<ShiftsLeavesViewModel>();
        services.AddScoped<BiometricAttendanceViewModel>();
        services.AddScoped<PayrollLoansViewModel>();
        services.AddScoped<ReportsOperationsViewModel>();
        services.AddScoped<MainWindowViewModel>();
        services.AddScoped<MainWindow>();
    }

    private void StartSessionTimeoutMonitor()
    {
        _sessionTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(30)
        };
        _sessionTimer.Tick += async (_, _) =>
        {
            if (_host is null) return;
            try
            {
                var sessionContext = _host.Services.GetRequiredService<ISessionContext>();
                if (!sessionContext.IsAuthenticated) return;

                using var scope = _host.Services.CreateScope();
                var authService = scope.ServiceProvider.GetRequiredService<IAuthService>();
                var timeout = await authService.GetSessionTimeoutMinutesAsync();
                sessionContext.CheckAndRaiseExpiration(timeout);
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Session timeout check encountered an error.");
            }
        };
        _sessionTimer.Start();
    }

    private void RegisterGlobalExceptionHandlers()
    {
        DispatcherUnhandledException += (_, args) =>
        {
            Log.Error(args.Exception, "Unhandled UI exception.");
            MessageBox.Show(
                $"An unexpected error occurred:\n{args.Exception.Message}",
                "Application Error",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            args.Handled = true;
        };

        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception ex)
                Log.Fatal(ex, "Unhandled AppDomain exception.");
        };

        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            Log.Error(args.Exception, "Unobserved task exception.");
            args.SetObserved();
        };
    }

    protected override async void OnExit(ExitEventArgs e)
    {
        _sessionTimer?.Stop();

        if (_host is not null)
        {
            try
            {
                using var scope = _host.Services.CreateScope();
                var auth = scope.ServiceProvider.GetRequiredService<IAuthService>();
                await auth.LogoutAsync();
            }
            catch
            {
                // Best-effort logout on exit
            }

            _uiScope?.Dispose();
            await _host.StopAsync(TimeSpan.FromSeconds(3));
            _host.Dispose();
        }

        Log.CloseAndFlush();
        base.OnExit(e);
    }
}
