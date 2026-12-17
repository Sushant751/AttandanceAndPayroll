using System.Collections.ObjectModel;
using System.IO;
using System.Windows.Input;
using AttendancePayroll.Application.DTOs;
using AttendancePayroll.Application.Interfaces;
using AttendancePayroll.Desktop.Services;
using AttendancePayroll.Domain.Constants;

namespace AttendancePayroll.Desktop.ViewModels.AuditLogs;

public sealed class AuditLogsViewModel : BaseViewModel
{
    private readonly IAuditLogService _auditLogService;
    private readonly IUserService _userService;
    private readonly ISessionContext _sessionContext;
    private readonly NotificationService _notifications;
    private readonly DialogService _dialogs;

    private DateTime? _fromDate;
    private DateTime? _toDate;
    private UserListItemDto? _selectedUser;
    private string _selectedModule = "All";
    private string _selectedAction = "All";
    private string _searchTerm = string.Empty;
    private int _pageNumber = 1;
    private int _totalPages = 1;
    private int _totalCount;
    private AuditLogDto? _selectedLog;

    public AuditLogsViewModel(
        IAuditLogService auditLogService,
        IUserService userService,
        ISessionContext sessionContext,
        NotificationService notifications,
        DialogService dialogs)
    {
        _auditLogService = auditLogService;
        _userService = userService;
        _sessionContext = sessionContext;
        _notifications = notifications;
        _dialogs = dialogs;

        SearchCommand = new AsyncRelayCommand(() => { PageNumber = 1; return LoadLogsAsync(); }, () => !IsBusy, HandleError);
        ClearFiltersCommand = new AsyncRelayCommand(ClearFiltersAsync, () => !IsBusy, HandleError);
        PreviousPageCommand = new AsyncRelayCommand(() => { if (PageNumber > 1) PageNumber--; return LoadLogsAsync(); }, () => PageNumber > 1 && !IsBusy, HandleError);
        NextPageCommand = new AsyncRelayCommand(() => { if (PageNumber < TotalPages) PageNumber++; return LoadLogsAsync(); }, () => PageNumber < TotalPages && !IsBusy, HandleError);
        ExportExcelCommand = new AuthorizedAsyncRelayCommand(_sessionContext, PermissionCodes.AuditExport, ExportExcelAsync, onError: HandleError);
    }

    public ObservableCollection<AuditLogDto> Logs { get; } = new();
    public ObservableCollection<UserListItemDto> Users { get; } = new();
    public ObservableCollection<string> Modules { get; } = new();
    public ObservableCollection<string> Actions { get; } = new();

    public DateTime? FromDate { get => _fromDate; set => SetProperty(ref _fromDate, value); }
    public DateTime? ToDate { get => _toDate; set => SetProperty(ref _toDate, value); }
    public UserListItemDto? SelectedUser { get => _selectedUser; set => SetProperty(ref _selectedUser, value); }
    public string SelectedModule { get => _selectedModule; set => SetProperty(ref _selectedModule, value); }
    public string SelectedAction { get => _selectedAction; set => SetProperty(ref _selectedAction, value); }
    public string SearchTerm { get => _searchTerm; set => SetProperty(ref _searchTerm, value); }
    public int PageNumber { get => _pageNumber; set => SetProperty(ref _pageNumber, value); }
    public int TotalPages { get => _totalPages; private set => SetProperty(ref _totalPages, value); }
    public int TotalCount { get => _totalCount; private set => SetProperty(ref _totalCount, value); }
    public AuditLogDto? SelectedLog { get => _selectedLog; set => SetProperty(ref _selectedLog, value); }

    public bool CanExport => _sessionContext.CurrentUser is { } u && (u.IsDeveloperAdmin || u.Permissions.Contains(PermissionCodes.AuditExport));

    public ICommand SearchCommand { get; }
    public ICommand ClearFiltersCommand { get; }
    public ICommand PreviousPageCommand { get; }
    public ICommand NextPageCommand { get; }
    public ICommand ExportExcelCommand { get; }

    public override async Task InitializeAsync()
    {
        if (!_sessionContext.IsAuthenticated) return;
        OnPropertyChanged(nameof(CanExport));

        var actingId = RequireCurrentUserId(_sessionContext);
        try
        {
            var users = await _userService.GetAllUsersBriefAsync(actingId);
            Users.Clear();
            Users.Add(new UserListItemDto(Guid.Empty, "All Users", "All Users", "", null, "", [], true, false, false, 0, null, DateTime.UtcNow));
            foreach (var u in users) Users.Add(u);
            SelectedUser = Users.FirstOrDefault();

            var mods = await _auditLogService.GetDistinctModulesAsync(actingId);
            Modules.Clear();
            Modules.Add("All");
            foreach (var m in mods) Modules.Add(m);
            SelectedModule = "All";

            var acts = await _auditLogService.GetDistinctActionsAsync(actingId);
            Actions.Clear();
            Actions.Add("All");
            foreach (var a in acts) Actions.Add(a);
            SelectedAction = "All";
        }
        catch
        {
            // Continue loading logs
        }

        await LoadLogsAsync();
    }

    private AuditLogFilterDto BuildFilter() =>
        new(
            FromUtc: FromDate?.Date.ToUniversalTime(),
            ToUtc: ToDate?.Date.AddDays(1).AddTicks(-1).ToUniversalTime(),
            UserId: SelectedUser is { UserId: var uid } && uid != Guid.Empty ? uid : null,
            Module: SelectedModule == "All" ? null : SelectedModule,
            Action: SelectedAction == "All" ? null : SelectedAction,
            SearchTerm: string.IsNullOrWhiteSpace(SearchTerm) ? null : SearchTerm.Trim(),
            PageNumber: PageNumber,
            PageSize: 25);

    public async Task LoadLogsAsync()
    {
        IsBusy = true;
        ErrorMessage = null;
        try
        {
            var result = await _auditLogService.GetAuditLogsAsync(RequireCurrentUserId(_sessionContext), BuildFilter());
            Logs.Clear();
            foreach (var item in result.Items) Logs.Add(item);
            TotalCount = result.TotalCount;
            TotalPages = result.TotalPages;
            ((AsyncRelayCommand)PreviousPageCommand).RaiseCanExecuteChanged();
            ((AsyncRelayCommand)NextPageCommand).RaiseCanExecuteChanged();
        }
        catch (Exception ex)
        {
            HandleError(ex);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private Task ClearFiltersAsync()
    {
        FromDate = null;
        ToDate = null;
        SelectedUser = Users.FirstOrDefault();
        SelectedModule = "All";
        SelectedAction = "All";
        SearchTerm = string.Empty;
        PageNumber = 1;
        return LoadLogsAsync();
    }

    private async Task ExportExcelAsync()
    {
        var path = _dialogs.PickExcelSavePath($"AuditLogs_{DateTime.Now:yyyyMMdd_HHmm}.xlsx");
        if (string.IsNullOrWhiteSpace(path)) return;

        IsBusy = true;
        try
        {
            await _auditLogService.ExportToExcelAsync(RequireCurrentUserId(_sessionContext), BuildFilter(), path);
            _notifications.ShowSuccess($"Audit logs exported to {Path.GetFileName(path)}.");
        }
        catch (Exception ex)
        {
            HandleError(ex);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void HandleError(Exception ex)
    {
        ErrorMessage = ex.Message;
        _notifications.ShowError(ex.Message);
        IsBusy = false;
    }
}
