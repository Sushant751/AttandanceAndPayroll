using System.Collections.ObjectModel;
using System.Windows.Input;
using AttendancePayroll.Application.DTOs;
using AttendancePayroll.Application.Interfaces;
using AttendancePayroll.Desktop.Services;
using AttendancePayroll.Desktop.Views.Dialogs;
using AttendancePayroll.Domain.Constants;

namespace AttendancePayroll.Desktop.ViewModels.Users;

public sealed class UsersViewModel : BaseViewModel
{
    private readonly IUserService _userService;
    private readonly IRoleService _roleService;
    private readonly ISessionContext _sessionContext;
    private readonly NotificationService _notifications;
    private readonly DialogService _dialogs;

    private string _searchTerm = string.Empty;
    private RoleListItemDto? _selectedFilterRole;
    private string _selectedStatusFilter = "All";
    private string _selectedSortBy = "CreatedAtUtc";
    private bool _sortDescending = true;
    private int _pageNumber = 1;
    private int _pageSize = 15;
    private int _totalCount;
    private int _totalPages = 1;
    private UserListItemDto? _selectedUser;

    public event EventHandler<Guid>? OpenUserOverridesRequested;

    public UsersViewModel(
        IUserService userService,
        IRoleService roleService,
        ISessionContext sessionContext,
        NotificationService notifications,
        DialogService dialogs)
    {
        _userService = userService;
        _roleService = roleService;
        _sessionContext = sessionContext;
        _notifications = notifications;
        _dialogs = dialogs;

        RefreshCommand = new AsyncRelayCommand(LoadUsersAsync, () => !IsBusy, HandleError);
        SearchCommand = new AsyncRelayCommand(() => { PageNumber = 1; return LoadUsersAsync(); }, () => !IsBusy, HandleError);
        ClearFiltersCommand = new AsyncRelayCommand(ClearFiltersAsync, () => !IsBusy, HandleError);
        PreviousPageCommand = new AsyncRelayCommand(PreviousPageAsync, () => PageNumber > 1 && !IsBusy, HandleError);
        NextPageCommand = new AsyncRelayCommand(NextPageAsync, () => PageNumber < TotalPages && !IsBusy, HandleError);

        AddUserCommand = new AuthorizedAsyncRelayCommand(_sessionContext, PermissionCodes.UserAdd, AddUserAsync, onError: HandleError);
        EditUserCommand = new AuthorizedAsyncRelayCommand(_sessionContext, PermissionCodes.UserEdit, EditUserAsync, param => param is UserListItemDto, HandleError);
        ToggleActiveCommand = new AuthorizedAsyncRelayCommand(_sessionContext, PermissionCodes.UserActivate, ToggleActiveAsync, param => param is UserListItemDto, HandleError);
        ToggleLockCommand = new AuthorizedAsyncRelayCommand(_sessionContext, PermissionCodes.UserUnlock, ToggleLockAsync, param => param is UserListItemDto, HandleError);
        ResetPasswordCommand = new AuthorizedAsyncRelayCommand(_sessionContext, PermissionCodes.UserResetPassword, ResetPasswordAsync, param => param is UserListItemDto, HandleError);
        ViewHistoryCommand = new AsyncRelayCommand(ViewHistoryAsync, param => param is UserListItemDto, HandleError);
        ManageOverridesCommand = new RelayCommand(param =>
        {
            if (param is UserListItemDto u) OpenUserOverridesRequested?.Invoke(this, u.UserId);
        });
    }

    public ObservableCollection<UserListItemDto> Users { get; } = new();
    public ObservableCollection<RoleListItemDto> FilterRoles { get; } = new();
    public IReadOnlyList<string> StatusFilterOptions { get; } = ["All", "Active", "Inactive", "Locked"];
    public IReadOnlyList<string> SortOptions { get; } = ["CreatedAtUtc", "Username", "FullName", "Email", "LastLoginAtUtc"];

    public string SearchTerm { get => _searchTerm; set => SetProperty(ref _searchTerm, value); }
    public RoleListItemDto? SelectedFilterRole { get => _selectedFilterRole; set => SetProperty(ref _selectedFilterRole, value); }
    public string SelectedStatusFilter { get => _selectedStatusFilter; set => SetProperty(ref _selectedStatusFilter, value); }
    public string SelectedSortBy { get => _selectedSortBy; set => SetProperty(ref _selectedSortBy, value); }
    public bool SortDescending { get => _sortDescending; set => SetProperty(ref _sortDescending, value); }
    public int PageNumber { get => _pageNumber; set => SetProperty(ref _pageNumber, value); }
    public int PageSize { get => _pageSize; set => SetProperty(ref _pageSize, value); }
    public int TotalCount { get => _totalCount; private set => SetProperty(ref _totalCount, value); }
    public int TotalPages { get => _totalPages; private set => SetProperty(ref _totalPages, value); }
    public UserListItemDto? SelectedUser { get => _selectedUser; set => SetProperty(ref _selectedUser, value); }

    public bool CanAdd => HasPerm(PermissionCodes.UserAdd);
    public bool CanEdit => HasPerm(PermissionCodes.UserEdit);
    public bool CanActivateOrDeactivate => HasPerm(PermissionCodes.UserActivate) || HasPerm(PermissionCodes.UserDeactivate);
    public bool CanLockOrUnlock => HasPerm(PermissionCodes.UserLock) || HasPerm(PermissionCodes.UserUnlock);
    public bool CanResetPassword => HasPerm(PermissionCodes.UserResetPassword);
    public bool CanOverridePermissions => HasPerm(PermissionCodes.PermissionOverride);
    public bool HasNoResults => !IsBusy && Users.Count == 0;

    public ICommand RefreshCommand { get; }
    public ICommand SearchCommand { get; }
    public ICommand ClearFiltersCommand { get; }
    public ICommand PreviousPageCommand { get; }
    public ICommand NextPageCommand { get; }
    public ICommand AddUserCommand { get; }
    public ICommand EditUserCommand { get; }
    public ICommand ToggleActiveCommand { get; }
    public ICommand ToggleLockCommand { get; }
    public ICommand ResetPasswordCommand { get; }
    public ICommand ViewHistoryCommand { get; }
    public ICommand ManageOverridesCommand { get; }

    public override async Task InitializeAsync()
    {
        if (!_sessionContext.IsAuthenticated) return;

        OnPropertyChanged(nameof(CanAdd));
        OnPropertyChanged(nameof(CanEdit));
        OnPropertyChanged(nameof(CanActivateOrDeactivate));
        OnPropertyChanged(nameof(CanLockOrUnlock));
        OnPropertyChanged(nameof(CanResetPassword));
        OnPropertyChanged(nameof(CanOverridePermissions));

        await LoadFilterRolesAsync();
        await LoadUsersAsync();
    }

    private async Task LoadFilterRolesAsync()
    {
        try
        {
            var roles = await _roleService.GetRolesAsync(RequireCurrentUserId(_sessionContext));
            FilterRoles.Clear();
            FilterRoles.Add(new RoleListItemDto(Guid.Empty, "All Roles", null, false, false, true, 0, 0, DateTime.UtcNow));
            foreach (var r in roles) FilterRoles.Add(r);
            SelectedFilterRole = FilterRoles.FirstOrDefault();
        }
        catch
        {
            // Ignore if role list not accessible
        }
    }

    public async Task LoadUsersAsync()
    {
        IsBusy = true;
        ErrorMessage = null;
        try
        {
            bool? isActive = SelectedStatusFilter switch
            {
                "Active" => true,
                "Inactive" => false,
                _ => null
            };
            bool? isLocked = SelectedStatusFilter == "Locked" ? true : null;

            var query = new UserQueryDto(
                SearchTerm: string.IsNullOrWhiteSpace(SearchTerm) ? null : SearchTerm.Trim(),
                RoleId: SelectedFilterRole is { RoleId: var rid } && rid != Guid.Empty ? rid : null,
                IsActive: isActive,
                IsLocked: isLocked,
                SortBy: SelectedSortBy,
                SortDescending: SortDescending,
                PageNumber: PageNumber,
                PageSize: PageSize);

            var result = await _userService.GetUsersAsync(RequireCurrentUserId(_sessionContext), query);

            Users.Clear();
            foreach (var u in result.Items) Users.Add(u);

            TotalCount = result.TotalCount;
            TotalPages = result.TotalPages;
            OnPropertyChanged(nameof(HasNoResults));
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
            OnPropertyChanged(nameof(HasNoResults));
        }
    }

    private Task ClearFiltersAsync()
    {
        SearchTerm = string.Empty;
        SelectedFilterRole = FilterRoles.FirstOrDefault();
        SelectedStatusFilter = "All";
        SelectedSortBy = "CreatedAtUtc";
        SortDescending = true;
        PageNumber = 1;
        return LoadUsersAsync();
    }

    private Task PreviousPageAsync()
    {
        if (PageNumber > 1) PageNumber--;
        return LoadUsersAsync();
    }

    private Task NextPageAsync()
    {
        if (PageNumber < TotalPages) PageNumber++;
        return LoadUsersAsync();
    }

    private async Task AddUserAsync()
    {
        var roles = await _roleService.GetRolesAsync(RequireCurrentUserId(_sessionContext), activeOnly: true);
        var dlg = new UserEditorDialog(roles, null)
        {
            Owner = System.Windows.Application.Current.MainWindow
        };

        if (dlg.ShowDialog() != true) return;

        var request = new CreateUserRequestDto(
            dlg.Username,
            dlg.FullName,
            dlg.Email,
            dlg.Mobile,
            dlg.Password,
            dlg.IsActiveUser,
            dlg.SelectedRoleIds);

        await _userService.CreateUserAsync(RequireCurrentUserId(_sessionContext), request);
        _notifications.ShowSuccess($"User '{request.Username}' created successfully.");
        await LoadUsersAsync();
    }

    private async Task EditUserAsync(object? param)
    {
        if (param is not UserListItemDto item) return;

        var actingId = RequireCurrentUserId(_sessionContext);
        var detail = await _userService.GetUserByIdAsync(actingId, item.UserId);
        var roles = await _roleService.GetRolesAsync(actingId, activeOnly: true);

        var dlg = new UserEditorDialog(roles, detail)
        {
            Owner = System.Windows.Application.Current.MainWindow
        };

        if (dlg.ShowDialog() != true) return;

        var request = new UpdateUserRequestDto(
            detail.UserId,
            dlg.FullName,
            dlg.Email,
            dlg.Mobile,
            dlg.IsActiveUser,
            dlg.SelectedRoleIds);

        await _userService.UpdateUserAsync(actingId, request);
        _notifications.ShowSuccess($"User '{detail.Username}' updated.");
        await LoadUsersAsync();
    }

    private async Task ToggleActiveAsync(object? param)
    {
        if (param is not UserListItemDto item) return;

        var actionName = item.IsActive ? "deactivate" : "activate";
        if (!_dialogs.Confirm("Confirm Action", $"Are you sure you want to {actionName} user '{item.Username}'?"))
            return;

        var actingId = RequireCurrentUserId(_sessionContext);
        if (item.IsActive)
            await _userService.DeactivateUserAsync(actingId, item.UserId);
        else
            await _userService.ActivateUserAsync(actingId, item.UserId);

        _notifications.ShowSuccess($"User '{item.Username}' {(item.IsActive ? "deactivated" : "activated")}.");
        await LoadUsersAsync();
    }

    private async Task ToggleLockAsync(object? param)
    {
        if (param is not UserListItemDto item) return;

        var actionName = item.IsLocked ? "unlock" : "lock";
        if (!_dialogs.Confirm("Confirm Security Action", $"Are you sure you want to {actionName} user '{item.Username}'?"))
            return;

        var actingId = RequireCurrentUserId(_sessionContext);
        if (item.IsLocked)
            await _userService.UnlockUserAsync(actingId, item.UserId);
        else
            await _userService.LockUserAsync(actingId, item.UserId);

        _notifications.ShowSuccess($"User '{item.Username}' {(item.IsLocked ? "unlocked" : "locked")}.");
        await LoadUsersAsync();
    }

    private async Task ResetPasswordAsync(object? param)
    {
        if (param is not UserListItemDto item) return;

        var dlg = new ResetPasswordDialog(item.Username)
        {
            Owner = System.Windows.Application.Current.MainWindow
        };

        if (dlg.ShowDialog() != true) return;

        await _userService.ResetPasswordAsync(
            RequireCurrentUserId(_sessionContext),
            new ResetPasswordRequestDto(item.UserId, dlg.NewPassword, dlg.ConfirmPassword));

        _notifications.ShowSuccess($"Password reset for '{item.Username}'.");
    }

    private async Task ViewHistoryAsync(object? param)
    {
        if (param is not UserListItemDto item) return;

        var actingId = RequireCurrentUserId(_sessionContext);
        var logins = await _userService.GetUserLoginHistoryAsync(actingId, item.UserId, 1, 50);
        var audits = await _userService.GetUserAuditHistoryAsync(actingId, item.UserId, 1, 50);

        var dlg = new UserHistoryDialog(item.Username, logins.Items, audits.Items)
        {
            Owner = System.Windows.Application.Current.MainWindow
        };
        dlg.ShowDialog();
    }

    private bool HasPerm(string code)
    {
        var u = _sessionContext.CurrentUser;
        return u is not null && (u.IsDeveloperAdmin || u.Permissions.Contains(code));
    }

    private void HandleError(Exception ex)
    {
        ErrorMessage = ex.Message;
        _notifications.ShowError(ex.Message);
        IsBusy = false;
    }
}
