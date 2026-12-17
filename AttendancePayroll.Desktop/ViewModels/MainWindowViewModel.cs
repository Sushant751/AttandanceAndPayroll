using System.Collections.ObjectModel;
using System.Windows.Input;
using AttendancePayroll.Application.DTOs;
using AttendancePayroll.Application.Interfaces;
using AttendancePayroll.Desktop.Services;
using AttendancePayroll.Desktop.ViewModels.AuditLogs;
using AttendancePayroll.Desktop.ViewModels.Dashboard;
using AttendancePayroll.Desktop.ViewModels.Enterprise;
using AttendancePayroll.Desktop.ViewModels.Login;
using AttendancePayroll.Desktop.ViewModels.Permissions;
using AttendancePayroll.Desktop.ViewModels.Roles;
using AttendancePayroll.Desktop.ViewModels.Settings;
using AttendancePayroll.Desktop.ViewModels.Setup;
using AttendancePayroll.Desktop.ViewModels.Users;
using AttendancePayroll.Desktop.Views.Dialogs;
using AttendancePayroll.Domain.Constants;

namespace AttendancePayroll.Desktop.ViewModels;

public enum AppShellMode
{
    Setup,
    Login,
    Workspace
}

public sealed class NavigationItem : ObservableObject
{
    private bool _isSelected;

    public NavigationItem(string moduleCode, string title, string iconGlyph)
    {
        ModuleCode = moduleCode;
        Title = title;
        IconGlyph = iconGlyph;
    }

    public string ModuleCode { get; }
    public string Title { get; }
    public string IconGlyph { get; }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }
}

public sealed class MainWindowViewModel : ObservableObject
{
    private readonly IAuthService _authService;
    private readonly IPermissionService _permissionService;
    private readonly ISettingsService _settingsService;
    private readonly ISessionContext _sessionContext;
    private readonly ThemeService _themeService;
    private readonly NotificationService _notifications;
    private readonly DialogService _dialogs;

    private AppShellMode _shellMode = AppShellMode.Login;
    private BaseViewModel? _currentModuleViewModel;
    private string _currentPageTitle = "Dashboard";
    private string _applicationTitle = "Attendance & Payroll";
    private string _companyName = "Enterprise Edition";
    private string _globalSearchText = string.Empty;

    public MainWindowViewModel(
        IAuthService authService,
        IPermissionService permissionService,
        ISettingsService settingsService,
        ISessionContext sessionContext,
        ThemeService themeService,
        NotificationService notifications,
        DialogService dialogs,
        FirstRunSetupViewModel setupVm,
        LoginViewModel loginVm,
        DashboardViewModel dashboardVm,
        UsersViewModel usersVm,
        RolesViewModel rolesVm,
        PermissionsViewModel permissionsVm,
        AuditLogsViewModel auditLogsVm,
        LoginHistoryViewModel loginHistoryVm,
        SettingsViewModel settingsVm,
        OrganizationViewModel orgVm,
        EmployeesViewModel employeesVm,
        ShiftsLeavesViewModel shiftsLeavesVm,
        BiometricAttendanceViewModel biometricAttendanceVm,
        PayrollLoansViewModel payrollLoansVm,
        ReportsOperationsViewModel reportsOpsVm)
    {
        _authService = authService;
        _permissionService = permissionService;
        _settingsService = settingsService;
        _sessionContext = sessionContext;
        _themeService = themeService;
        _notifications = notifications;
        _dialogs = dialogs;

        SetupViewModel = setupVm;
        LoginViewModel = loginVm;
        DashboardViewModel = dashboardVm;
        UsersViewModel = usersVm;
        RolesViewModel = rolesVm;
        PermissionsViewModel = permissionsVm;
        AuditLogsViewModel = auditLogsVm;
        LoginHistoryViewModel = loginHistoryVm;
        SettingsViewModel = settingsVm;
        OrganizationViewModel = orgVm;
        EmployeesViewModel = employeesVm;
        ShiftsLeavesViewModel = shiftsLeavesVm;
        BiometricAttendanceViewModel = biometricAttendanceVm;
        PayrollLoansViewModel = payrollLoansVm;
        ReportsOperationsViewModel = reportsOpsVm;

        SetupViewModel.SetupCompleted += async (_, prefillUsername) =>
        {
            await LoadBrandingAsync();
            ShowLogin(prefillUsername);
        };
        LoginViewModel.LoginSucceeded += async (_, session) => await EnterWorkspaceAsync(session);
        DashboardViewModel.NavigateRequested += async (_, module) => await NavigateToModuleAsync(module);
        UsersViewModel.OpenUserOverridesRequested += async (_, userId) =>
        {
            await NavigateToModuleAsync(ModuleCodes.Permissions);
            await PermissionsViewModel.FocusUserAsync(userId);
        };
        RolesViewModel.OpenRolePermissionsRequested += async (_, roleId) =>
        {
            await NavigateToModuleAsync(ModuleCodes.Permissions);
            await PermissionsViewModel.FocusRoleAsync(roleId);
        };
        SettingsViewModel.SettingsSaved += async (_, _) => await LoadBrandingAsync();
        _sessionContext.SessionExpired += async (_, _) => await HandleSessionExpiredAsync();

        NavigateCommand = new AsyncRelayCommand(param =>
        {
            if (param is string moduleCode)
                return NavigateToModuleAsync(moduleCode);
            return Task.CompletedTask;
        });
        LogoutCommand = new AsyncRelayCommand(LogoutAsync);
        ChangePasswordCommand = new AsyncRelayCommand(ChangePasswordAsync);
        ToggleThemeCommand = new RelayCommand(() => _themeService.ToggleTheme());
    }

    public FirstRunSetupViewModel SetupViewModel { get; }
    public LoginViewModel LoginViewModel { get; }
    public DashboardViewModel DashboardViewModel { get; }
    public UsersViewModel UsersViewModel { get; }
    public RolesViewModel RolesViewModel { get; }
    public PermissionsViewModel PermissionsViewModel { get; }
    public AuditLogsViewModel AuditLogsViewModel { get; }
    public LoginHistoryViewModel LoginHistoryViewModel { get; }
    public SettingsViewModel SettingsViewModel { get; }
    public OrganizationViewModel OrganizationViewModel { get; }
    public EmployeesViewModel EmployeesViewModel { get; }
    public ShiftsLeavesViewModel ShiftsLeavesViewModel { get; }
    public BiometricAttendanceViewModel BiometricAttendanceViewModel { get; }
    public PayrollLoansViewModel PayrollLoansViewModel { get; }
    public ReportsOperationsViewModel ReportsOperationsViewModel { get; }

    public NotificationService Notifications => _notifications;
    public ObservableCollection<NavigationItem> NavigationItems { get; } = new();

    public AppShellMode ShellMode
    {
        get => _shellMode;
        private set
        {
            if (SetProperty(ref _shellMode, value))
            {
                OnPropertyChanged(nameof(IsSetupMode));
                OnPropertyChanged(nameof(IsLoginMode));
                OnPropertyChanged(nameof(IsWorkspaceMode));
            }
        }
    }

    public bool IsSetupMode => ShellMode == AppShellMode.Setup;
    public bool IsLoginMode => ShellMode == AppShellMode.Login;
    public bool IsWorkspaceMode => ShellMode == AppShellMode.Workspace;

    public BaseViewModel? CurrentModuleViewModel
    {
        get => _currentModuleViewModel;
        private set => SetProperty(ref _currentModuleViewModel, value);
    }

    public string CurrentPageTitle { get => _currentPageTitle; private set => SetProperty(ref _currentPageTitle, value); }
    public string ApplicationTitle { get => _applicationTitle; private set => SetProperty(ref _applicationTitle, value); }
    public string CompanyName { get => _companyName; private set => SetProperty(ref _companyName, value); }
    public string GlobalSearchText { get => _globalSearchText; set => SetProperty(ref _globalSearchText, value); }

    public string CurrentUserDisplayName => _sessionContext.CurrentUser?.FullName ?? string.Empty;
    public string CurrentUserRoleBadge => _sessionContext.CurrentUser is { } u ? string.Join(", ", u.Roles) : string.Empty;
    public string CurrentUserInitials
    {
        get
        {
            var name = _sessionContext.CurrentUser?.FullName?.Trim();
            if (string.IsNullOrEmpty(name)) return "?";
            var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            return parts.Length == 1
                ? parts[0][0].ToString().ToUpperInvariant()
                : $"{parts[0][0]}{parts[^1][0]}".ToUpperInvariant();
        }
    }

    public ICommand NavigateCommand { get; }
    public ICommand LogoutCommand { get; }
    public ICommand ChangePasswordCommand { get; }
    public ICommand ToggleThemeCommand { get; }

    public async Task StartAsync(bool requiresFirstRunSetup)
    {
        await LoadBrandingAsync();
        if (requiresFirstRunSetup)
        {
            ShellMode = AppShellMode.Setup;
            await SetupViewModel.InitializeAsync();
        }
        else
        {
            ShowLogin();
        }
    }

    private void ShowLogin(string? prefillUsername = null)
    {
        LoginViewModel.ResetForNextLogin();
        if (!string.IsNullOrWhiteSpace(prefillUsername))
        {
            LoginViewModel.Username = prefillUsername;
        }
        ShellMode = AppShellMode.Login;
    }

    private async Task EnterWorkspaceAsync(UserSessionDto session)
    {
        await LoadBrandingAsync();
        await BuildDynamicNavigationAsync(session.UserId);

        OnPropertyChanged(nameof(CurrentUserDisplayName));
        OnPropertyChanged(nameof(CurrentUserRoleBadge));
        OnPropertyChanged(nameof(CurrentUserInitials));

        ShellMode = AppShellMode.Workspace;

        var firstModule = NavigationItems.FirstOrDefault()?.ModuleCode;
        if (!string.IsNullOrEmpty(firstModule))
        {
            await NavigateToModuleAsync(firstModule);
        }
    }

    private async Task BuildDynamicNavigationAsync(Guid userId)
    {
        NavigationItems.Clear();

        async Task<bool> CanAny(params string[] modules)
        {
            foreach (var m in modules)
                if (await _permissionService.CanAccessModuleAsync(userId, m))
                    return true;
            return false;
        }

        if (await CanAny(ModuleCodes.Dashboard))
            NavigationItems.Add(new NavigationItem(ModuleCodes.Dashboard, "Dashboard", "\uE80F"));

        if (await CanAny(ModuleCodes.Organization))
            NavigationItems.Add(new NavigationItem(ModuleCodes.Organization, "Organization", "\uE731"));

        if (await CanAny(ModuleCodes.Employees))
            NavigationItems.Add(new NavigationItem(ModuleCodes.Employees, "Employees", "\uE77B"));

        if (await CanAny(ModuleCodes.Shifts, ModuleCodes.Holidays, ModuleCodes.Leave))
        {
            var canManageShifts = await _permissionService.CanAccessModuleAsync(userId, ModuleCodes.Shifts);
            NavigationItems.Add(new NavigationItem(
                canManageShifts ? ModuleCodes.Shifts : ModuleCodes.Leave,
                canManageShifts ? "Shifts & Leaves" : "My Leaves",
                "\uE787"));
        }

        if (await CanAny(ModuleCodes.Biometric, ModuleCodes.Attendance, ModuleCodes.Overtime))
        {
            var canManageBio = await _permissionService.CanAccessModuleAsync(userId, ModuleCodes.Biometric);
            NavigationItems.Add(new NavigationItem(
                ModuleCodes.Attendance,
                canManageBio ? "Biometric & Attendance" : "My Attendance",
                "\uE928"));
        }

        if (await CanAny(ModuleCodes.Payroll, ModuleCodes.Loans, ModuleCodes.Payslips))
        {
            var canManagePayroll = await _permissionService.CanAccessModuleAsync(userId, ModuleCodes.Payroll);
            NavigationItems.Add(new NavigationItem(
                canManagePayroll ? ModuleCodes.Payroll : ModuleCodes.Payslips,
                canManagePayroll ? "Payroll & Loans" : "My Payslips",
                "\uE8C7"));
        }

        if (await CanAny(ModuleCodes.Reports, ModuleCodes.Notifications, ModuleCodes.Backup))
        {
            var canManageReports = await _permissionService.CanAccessModuleAsync(userId, ModuleCodes.Reports)
                || await _permissionService.CanAccessModuleAsync(userId, ModuleCodes.Backup);
            NavigationItems.Add(new NavigationItem(
                canManageReports ? ModuleCodes.Reports : ModuleCodes.Notifications,
                canManageReports ? "Reports & Backup" : "Notifications",
                "\uE9F9"));
        }

        if (await CanAny(ModuleCodes.Users))
            NavigationItems.Add(new NavigationItem(ModuleCodes.Users, "User Management", "\uE716"));

        if (await CanAny(ModuleCodes.Roles))
            NavigationItems.Add(new NavigationItem(ModuleCodes.Roles, "Role Management", "\uE7EF"));

        if (await CanAny(ModuleCodes.Permissions))
            NavigationItems.Add(new NavigationItem(ModuleCodes.Permissions, "Permissions", "\uE72E"));

        if (await CanAny(ModuleCodes.AuditLogs))
            NavigationItems.Add(new NavigationItem(ModuleCodes.AuditLogs, "Audit Logs", "\uE81C"));

        if (await CanAny(ModuleCodes.LoginHistory))
            NavigationItems.Add(new NavigationItem(ModuleCodes.LoginHistory, "Login History", "\uE823"));

        if (await CanAny(ModuleCodes.Settings))
            NavigationItems.Add(new NavigationItem(ModuleCodes.Settings, "System Settings", "\uE713"));
    }

    public async Task NavigateToModuleAsync(string moduleCode)
    {
        if (!_sessionContext.IsAuthenticated) return;

        var userId = _sessionContext.CurrentUser!.UserId;
        if (!await _permissionService.CanAccessModuleAsync(userId, moduleCode))
        {
            _notifications.ShowWarning("You do not have permission to access this module.");
            return;
        }

        foreach (var item in NavigationItems)
            item.IsSelected = string.Equals(item.ModuleCode, moduleCode, StringComparison.OrdinalIgnoreCase);

        (CurrentPageTitle, CurrentModuleViewModel) = moduleCode switch
        {
            ModuleCodes.Dashboard => ("Dashboard", (BaseViewModel)DashboardViewModel),
            ModuleCodes.Organization => ("Organization Management", (BaseViewModel)OrganizationViewModel),
            ModuleCodes.Employees => ("Employee Management", (BaseViewModel)EmployeesViewModel),
            ModuleCodes.Shifts => ("Shifts, Holidays & Leaves", (BaseViewModel)ShiftsLeavesViewModel),
            ModuleCodes.Holidays => ("Shifts, Holidays & Leaves", (BaseViewModel)ShiftsLeavesViewModel),
            ModuleCodes.Leave => ("Shifts, Holidays & Leaves", (BaseViewModel)ShiftsLeavesViewModel),
            ModuleCodes.Biometric => ("Biometric, Attendance & Overtime", (BaseViewModel)BiometricAttendanceViewModel),
            ModuleCodes.Attendance => ("Biometric, Attendance & Overtime", (BaseViewModel)BiometricAttendanceViewModel),
            ModuleCodes.Overtime => ("Biometric, Attendance & Overtime", (BaseViewModel)BiometricAttendanceViewModel),
            ModuleCodes.Payroll => ("Payroll, Statutory, Loans & Payslips", (BaseViewModel)PayrollLoansViewModel),
            ModuleCodes.Loans => ("Payroll, Statutory, Loans & Payslips", (BaseViewModel)PayrollLoansViewModel),
            ModuleCodes.Payslips => ("Payroll, Statutory, Loans & Payslips", (BaseViewModel)PayrollLoansViewModel),
            ModuleCodes.Reports => ("Reports, Notifications & Backup", (BaseViewModel)ReportsOperationsViewModel),
            ModuleCodes.Notifications => ("Reports, Notifications & Backup", (BaseViewModel)ReportsOperationsViewModel),
            ModuleCodes.Backup => ("Reports, Notifications & Backup", (BaseViewModel)ReportsOperationsViewModel),
            ModuleCodes.Users => ("User Management", (BaseViewModel)UsersViewModel),
            ModuleCodes.Roles => ("Role Management", (BaseViewModel)RolesViewModel),
            ModuleCodes.Permissions => ("Permission Management", (BaseViewModel)PermissionsViewModel),
            ModuleCodes.AuditLogs => ("Audit Logs", (BaseViewModel)AuditLogsViewModel),
            ModuleCodes.LoginHistory => ("Login History", (BaseViewModel)LoginHistoryViewModel),
            ModuleCodes.Settings => ("System Settings", (BaseViewModel)SettingsViewModel),
            _ => ("Dashboard", (BaseViewModel)DashboardViewModel)
        };

        if (CurrentModuleViewModel is not null)
        {
            await CurrentModuleViewModel.InitializeAsync();
        }
    }

    private async Task ChangePasswordAsync()
    {
        if (!_sessionContext.IsAuthenticated) return;

        var dlg = new ChangePasswordDialog { Owner = System.Windows.Application.Current.MainWindow };
        if (dlg.ShowDialog() != true) return;

        try
        {
            await _authService.ChangePasswordAsync(
                _sessionContext.CurrentUser!.UserId,
                new ChangePasswordRequestDto(dlg.CurrentPassword, dlg.NewPassword, dlg.ConfirmNewPassword));

            _notifications.ShowSuccess("Your password has been changed successfully.");
        }
        catch (Exception ex)
        {
            _notifications.ShowError(ex.Message);
        }
    }

    private async Task LogoutAsync()
    {
        if (!_dialogs.Confirm("Sign Out", "Are you sure you want to sign out?"))
            return;

        await _authService.LogoutAsync();
        NavigationItems.Clear();
        CurrentModuleViewModel = null;
        ShowLogin();
        _notifications.ShowInfo("You have been signed out securely.");
    }

    private async Task HandleSessionExpiredAsync()
    {
        await System.Windows.Application.Current.Dispatcher.InvokeAsync(async () =>
        {
            if (ShellMode != AppShellMode.Workspace) return;
            await _authService.LogoutAsync();
            NavigationItems.Clear();
            CurrentModuleViewModel = null;
            ShowLogin();
            _notifications.ShowWarning("Your session expired due to inactivity. Please sign in again.", "Session Expired");
        });
    }

    private async Task LoadBrandingAsync()
    {
        try
        {
            var appName = await _settingsService.GetSettingValueAsync(SettingKeys.ApplicationName);
            var company = await _settingsService.GetSettingValueAsync(SettingKeys.CompanyName);
            var theme = await _settingsService.GetSettingValueAsync(SettingKeys.Theme);

            if (!string.IsNullOrWhiteSpace(appName)) ApplicationTitle = appName;
            if (!string.IsNullOrWhiteSpace(company)) CompanyName = company;
            if (!string.IsNullOrWhiteSpace(theme)) _themeService.ApplyTheme(theme);
        }
        catch
        {
            // Keep defaults
        }
    }
}
