using System.Collections.ObjectModel;
using System.Windows.Input;
using AttendancePayroll.Application.DTOs;
using AttendancePayroll.Application.Interfaces;
using AttendancePayroll.Desktop.Services;
using AttendancePayroll.Domain.Constants;

namespace AttendancePayroll.Desktop.ViewModels.Dashboard;

public sealed class DashboardViewModel : BaseViewModel
{
    private readonly IDashboardService _dashboardService;
    private readonly IAttendanceService _attendanceService;
    private readonly ISessionContext _sessionContext;
    private readonly NotificationService _notifications;

    private int _totalUsers;
    private int _activeUsers;
    private int _inactiveUsers;
    private int _lockedUsers;
    private int _totalRoles;
    private int _recentLoginsCount;
    private SelfPunchStatusDto? _myPunchStatus;

    public event EventHandler<string>? NavigateRequested;

    public DashboardViewModel(
        IDashboardService dashboardService,
        IAttendanceService attendanceService,
        ISessionContext sessionContext,
        NotificationService notifications)
    {
        _dashboardService = dashboardService;
        _attendanceService = attendanceService;
        _sessionContext = sessionContext;
        _notifications = notifications;

        RefreshCommand = new AsyncRelayCommand(InitializeAsync, () => !IsBusy, ex => _notifications.ShowError(ex.Message));
        QuickNavigateCommand = new RelayCommand(param =>
        {
            if (param is string module) NavigateRequested?.Invoke(this, module);
        });
        PunchInCommand = new AsyncRelayCommand(() => SelfPunchAsync("IN"), () => !IsBusy && IsLinkedEmployee, ex => _notifications.ShowError(ex.Message));
        PunchOutCommand = new AsyncRelayCommand(() => SelfPunchAsync("OUT"), () => !IsBusy && IsLinkedEmployee, ex => _notifications.ShowError(ex.Message));
    }

    public int TotalUsers { get => _totalUsers; private set => SetProperty(ref _totalUsers, value); }
    public int ActiveUsers { get => _activeUsers; private set => SetProperty(ref _activeUsers, value); }
    public int InactiveUsers { get => _inactiveUsers; private set => SetProperty(ref _inactiveUsers, value); }
    public int LockedUsers { get => _lockedUsers; private set => SetProperty(ref _lockedUsers, value); }
    public int TotalRoles { get => _totalRoles; private set => SetProperty(ref _totalRoles, value); }
    public int RecentLoginsCount { get => _recentLoginsCount; private set => SetProperty(ref _recentLoginsCount, value); }

    public string CurrentUserFullName => _sessionContext.CurrentUser?.FullName ?? "User";
    public string CurrentUserUsername => _sessionContext.CurrentUser?.Username ?? string.Empty;
    public string CurrentUserEmail => _sessionContext.CurrentUser?.Email ?? string.Empty;
    public string CurrentUserRoles => _sessionContext.CurrentUser is { } u ? string.Join(", ", u.Roles) : string.Empty;
    public DateTime? CurrentUserLoginTime => _sessionContext.CurrentUser?.LoginTimeUtc;

    public bool CanManageUsers => HasPerm(PermissionCodes.UserView);
    public bool CanManageRoles => HasPerm(PermissionCodes.RoleView);
    public bool CanManagePermissions => HasPerm(PermissionCodes.PermissionView);
    public bool CanViewAuditLogs => HasPerm(PermissionCodes.AuditView);
    public bool IsAdminDashboard => CanManageUsers || CanViewAuditLogs;
    public bool CanViewLeaves => HasPerm(PermissionCodes.LeaveView);
    public bool CanViewPayslips => HasPerm(PermissionCodes.PayslipView);

    public ObservableCollection<AuditLogDto> RecentActivity { get; } = new();
    public ObservableCollection<LoginHistoryDto> RecentLogins { get; } = new();
    public ObservableCollection<AuditLogDto> LatestSystemChanges { get; } = new();

    public ICommand RefreshCommand { get; }
    public ICommand QuickNavigateCommand { get; }
    public ICommand PunchInCommand { get; }
    public ICommand PunchOutCommand { get; }

    public SelfPunchStatusDto? MyPunchStatus
    {
        get => _myPunchStatus;
        private set
        {
            if (SetProperty(ref _myPunchStatus, value))
            {
                OnPropertyChanged(nameof(IsLinkedEmployee));
                OnPropertyChanged(nameof(SelfPunchSummaryText));
                ((AsyncRelayCommand)PunchInCommand).RaiseCanExecuteChanged();
                ((AsyncRelayCommand)PunchOutCommand).RaiseCanExecuteChanged();
            }
        }
    }

    public bool IsLinkedEmployee => MyPunchStatus?.IsLinkedToEmployee == true;

    public string SelfPunchSummaryText
    {
        get
        {
            if (MyPunchStatus is null || !MyPunchStatus.IsLinkedToEmployee)
                return "No Employee profile is linked to this login yet. Register this user in Employees to enable manual Punch IN / Punch OUT.";

            var inStr = MyPunchStatus.FirstInUtc.HasValue ? IndiaTime.FromUtc(MyPunchStatus.FirstInUtc.Value).ToString("hh:mm tt") + " IST" : "—";
            var outStr = MyPunchStatus.LastOutUtc.HasValue ? IndiaTime.FromUtc(MyPunchStatus.LastOutUtc.Value).ToString("hh:mm tt") + " IST" : "—";
            return $"Employee: {MyPunchStatus.EmployeeName} ({MyPunchStatus.EmployeeCode})  •  Status: {MyPunchStatus.TodayStatus}  •  First IN: {inStr}  •  Last OUT: {outStr}  •  Worked: {MyPunchStatus.NetWorkedHours:0.##} hrs";
        }
    }

    public override async Task InitializeAsync()
    {
        if (!_sessionContext.IsAuthenticated) return;

        IsBusy = true;
        ErrorMessage = null;
        try
        {
            OnPropertyChanged(nameof(CurrentUserFullName));
            OnPropertyChanged(nameof(CurrentUserUsername));
            OnPropertyChanged(nameof(CurrentUserEmail));
            OnPropertyChanged(nameof(CurrentUserRoles));
            OnPropertyChanged(nameof(CurrentUserLoginTime));
            OnPropertyChanged(nameof(CanManageUsers));
            OnPropertyChanged(nameof(CanManageRoles));
            OnPropertyChanged(nameof(CanManagePermissions));
            OnPropertyChanged(nameof(CanViewAuditLogs));
            OnPropertyChanged(nameof(IsAdminDashboard));
            OnPropertyChanged(nameof(CanViewLeaves));
            OnPropertyChanged(nameof(CanViewPayslips));

            if (IsAdminDashboard)
            {
                var summary = await _dashboardService.GetSummaryAsync(RequireCurrentUserId(_sessionContext));

                TotalUsers = summary.TotalUsers;
                ActiveUsers = summary.ActiveUsers;
                InactiveUsers = summary.InactiveUsers;
                LockedUsers = summary.LockedUsers;
                TotalRoles = summary.TotalRoles;
                RecentLoginsCount = summary.RecentLoginsCount24h;

                RecentActivity.Clear();
                foreach (var item in summary.RecentUserActivity) RecentActivity.Add(item);

                RecentLogins.Clear();
                foreach (var item in summary.RecentLoginHistory) RecentLogins.Add(item);

                LatestSystemChanges.Clear();
                foreach (var item in summary.LatestSystemChanges) LatestSystemChanges.Add(item);
            }

            MyPunchStatus = await _attendanceService.GetMyTodayAttendanceAsync(RequireCurrentUserId(_sessionContext));
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
            _notifications.ShowError(ex.Message);
        }
        finally
        {
            IsBusy = false;
            ((AsyncRelayCommand)RefreshCommand).RaiseCanExecuteChanged();
            ((AsyncRelayCommand)PunchInCommand).RaiseCanExecuteChanged();
            ((AsyncRelayCommand)PunchOutCommand).RaiseCanExecuteChanged();
        }
    }

    private async Task SelfPunchAsync(string direction)
    {
        IsBusy = true;
        ((AsyncRelayCommand)PunchInCommand).RaiseCanExecuteChanged();
        ((AsyncRelayCommand)PunchOutCommand).RaiseCanExecuteChanged();
        try
        {
            var uid = RequireCurrentUserId(_sessionContext);
            await _attendanceService.RecordMySelfPunchAsync(uid, direction);
            MyPunchStatus = await _attendanceService.GetMyTodayAttendanceAsync(uid);
            _notifications.ShowSuccess($"Manual Punch {direction} recorded at {IndiaTime.Now:hh:mm:ss tt} IST.");
        }
        catch (Exception ex)
        {
            _notifications.ShowError(ex.Message);
        }
        finally
        {
            IsBusy = false;
            ((AsyncRelayCommand)RefreshCommand).RaiseCanExecuteChanged();
            ((AsyncRelayCommand)PunchInCommand).RaiseCanExecuteChanged();
            ((AsyncRelayCommand)PunchOutCommand).RaiseCanExecuteChanged();
        }
    }

    private bool HasPerm(string code)
    {
        var u = _sessionContext.CurrentUser;
        return u is not null && (u.IsDeveloperAdmin || u.Permissions.Contains(code));
    }
}
