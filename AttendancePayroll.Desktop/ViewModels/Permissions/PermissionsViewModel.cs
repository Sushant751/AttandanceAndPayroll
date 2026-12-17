using System.Collections.ObjectModel;
using System.Windows.Input;
using AttendancePayroll.Application.DTOs;
using AttendancePayroll.Application.Interfaces;
using AttendancePayroll.Desktop.Services;
using AttendancePayroll.Domain.Constants;
using AttendancePayroll.Domain.Enums;

namespace AttendancePayroll.Desktop.ViewModels.Permissions;

public sealed class PermissionCheckboxItem : ObservableObject
{
    private bool _isAssigned;

    public PermissionCheckboxItem(PermissionDto dto, bool isAssigned)
    {
        PermissionId = dto.PermissionId;
        Code = dto.Code;
        Name = dto.Name;
        ActionType = dto.ActionType;
        Description = dto.Description ?? string.Empty;
        IsModuleImplemented = dto.IsModuleImplemented;
        _isAssigned = isAssigned;
    }

    public Guid PermissionId { get; }
    public string Code { get; }
    public string Name { get; }
    public string ActionType { get; }
    public string Description { get; }
    public bool IsModuleImplemented { get; }

    public bool IsAssigned
    {
        get => _isAssigned;
        set => SetProperty(ref _isAssigned, value);
    }
}

public sealed class PermissionModuleGroup : ObservableObject
{
    private bool _isExpanded = true;

    public PermissionModuleGroup(string moduleCode, string moduleName, bool isModuleImplemented)
    {
        ModuleCode = moduleCode;
        ModuleName = moduleName;
        IsModuleImplemented = isModuleImplemented;
    }

    public string ModuleCode { get; }
    public string ModuleName { get; }
    public bool IsModuleImplemented { get; }
    public string PhaseTag => IsModuleImplemented ? "Active" : "Future Phase";

    public bool IsExpanded
    {
        get => _isExpanded;
        set => SetProperty(ref _isExpanded, value);
    }

    public ObservableCollection<PermissionCheckboxItem> Permissions { get; } = new();
}

public sealed class UserPermissionOverrideRow : ObservableObject
{
    private PermissionOverrideState _overrideState;

    public UserPermissionOverrideRow(UserPermissionOverrideItemDto dto)
    {
        PermissionId = dto.PermissionId;
        Code = dto.Code;
        Name = dto.Name;
        ModuleName = dto.ModuleName;
        ActionType = dto.ActionType;
        IsModuleImplemented = dto.IsModuleImplemented;
        RoleGranted = dto.RoleGranted;
        _overrideState = dto.OverrideState;
    }

    public Guid PermissionId { get; }
    public string Code { get; }
    public string Name { get; }
    public string ModuleName { get; }
    public string ActionType { get; }
    public bool IsModuleImplemented { get; }
    public bool RoleGranted { get; }
    public string RolePermissionLabel => RoleGranted ? "Allow" : "Deny";

    public PermissionOverrideState OverrideState
    {
        get => _overrideState;
        set
        {
            if (SetProperty(ref _overrideState, value))
            {
                OnPropertyChanged(nameof(EffectiveAllowed));
                OnPropertyChanged(nameof(EffectiveLabel));
            }
        }
    }

    public bool EffectiveAllowed => OverrideState switch
    {
        PermissionOverrideState.Allow => true,
        PermissionOverrideState.Deny => false,
        _ => RoleGranted
    };

    public string EffectiveLabel => EffectiveAllowed ? "Allow" : "Deny";
}

public sealed class PermissionsViewModel : BaseViewModel
{
    private readonly IPermissionManagementService _permissionManagementService;
    private readonly IRoleService _roleService;
    private readonly IUserService _userService;
    private readonly ISessionContext _sessionContext;
    private readonly NotificationService _notifications;

    private IReadOnlyList<PermissionDto> _allPermissions = [];
    private RoleListItemDto? _selectedRole;
    private UserListItemDto? _selectedUser;
    private string _roleSearchText = string.Empty;
    private string _userSearchText = string.Empty;
    private int _selectedTabIndex;
    private List<UserPermissionOverrideRow> _allUserOverrideRows = [];

    public PermissionsViewModel(
        IPermissionManagementService permissionManagementService,
        IRoleService roleService,
        IUserService userService,
        ISessionContext sessionContext,
        NotificationService notifications)
    {
        _permissionManagementService = permissionManagementService;
        _roleService = roleService;
        _userService = userService;
        _sessionContext = sessionContext;
        _notifications = notifications;

        SaveRolePermissionsCommand = new AuthorizedAsyncRelayCommand(
            _sessionContext, PermissionCodes.PermissionAssign, SaveRolePermissionsAsync,
            () => SelectedRole is not null && SelectedRole.RoleId != SystemRoles.DeveloperAdminRoleId, HandleError);

        SelectAllRolePermissionsCommand = new RelayCommand(() => SetAllRolePermissions(true));
        ClearAllRolePermissionsCommand = new RelayCommand(() => SetAllRolePermissions(false));
        ExpandAllCommand = new RelayCommand(() => { foreach (var g in ModuleGroups) g.IsExpanded = true; });
        CollapseAllCommand = new RelayCommand(() => { foreach (var g in ModuleGroups) g.IsExpanded = false; });

        SaveUserOverridesCommand = new AuthorizedAsyncRelayCommand(
            _sessionContext, PermissionCodes.PermissionOverride, SaveUserOverridesAsync,
            () => SelectedUser is not null && !SelectedUser.IsProtectedSystemAccount, HandleError);

        ResetAllOverridesToInheritCommand = new RelayCommand(() =>
        {
            foreach (var row in _allUserOverrideRows)
                row.OverrideState = PermissionOverrideState.Inherit;
        });

        RefreshCommand = new AsyncRelayCommand(InitializeAsync, () => !IsBusy, HandleError);
    }

    public ObservableCollection<RoleListItemDto> Roles { get; } = new();
    public ObservableCollection<PermissionModuleGroup> ModuleGroups { get; } = new();
    public ObservableCollection<UserListItemDto> Users { get; } = new();
    public ObservableCollection<UserPermissionOverrideRow> FilteredUserOverrides { get; } = new();

    public IReadOnlyList<PermissionOverrideState> OverrideOptions { get; } =
        [PermissionOverrideState.Inherit, PermissionOverrideState.Allow, PermissionOverrideState.Deny];

    public int SelectedTabIndex
    {
        get => _selectedTabIndex;
        set => SetProperty(ref _selectedTabIndex, value);
    }

    public RoleListItemDto? SelectedRole
    {
        get => _selectedRole;
        set
        {
            if (SetProperty(ref _selectedRole, value))
            {
                OnPropertyChanged(nameof(IsSelectedRoleEditable));
                ((AuthorizedAsyncRelayCommand)SaveRolePermissionsCommand).RaiseCanExecuteChanged();
                _ = LoadRolePermissionsAsync();
            }
        }
    }

    public bool IsSelectedRoleEditable =>
        SelectedRole is not null &&
        SelectedRole.RoleId != SystemRoles.DeveloperAdminRoleId &&
        HasPerm(PermissionCodes.PermissionAssign);

    public UserListItemDto? SelectedUser
    {
        get => _selectedUser;
        set
        {
            if (SetProperty(ref _selectedUser, value))
            {
                OnPropertyChanged(nameof(IsSelectedUserEditable));
                ((AuthorizedAsyncRelayCommand)SaveUserOverridesCommand).RaiseCanExecuteChanged();
                _ = LoadUserOverridesAsync();
            }
        }
    }

    public bool IsSelectedUserEditable =>
        SelectedUser is not null &&
        !SelectedUser.IsProtectedSystemAccount &&
        HasPerm(PermissionCodes.PermissionOverride);

    public string RoleSearchText
    {
        get => _roleSearchText;
        set
        {
            if (SetProperty(ref _roleSearchText, value))
                _ = LoadRolePermissionsAsync();
        }
    }

    public string UserSearchText
    {
        get => _userSearchText;
        set
        {
            if (SetProperty(ref _userSearchText, value))
                ApplyUserOverrideFilter();
        }
    }

    public ICommand SaveRolePermissionsCommand { get; }
    public ICommand SelectAllRolePermissionsCommand { get; }
    public ICommand ClearAllRolePermissionsCommand { get; }
    public ICommand ExpandAllCommand { get; }
    public ICommand CollapseAllCommand { get; }
    public ICommand SaveUserOverridesCommand { get; }
    public ICommand ResetAllOverridesToInheritCommand { get; }
    public ICommand RefreshCommand { get; }

    public override async Task InitializeAsync()
    {
        if (!_sessionContext.IsAuthenticated) return;

        IsBusy = true;
        ErrorMessage = null;
        try
        {
            var actingId = RequireCurrentUserId(_sessionContext);
            _allPermissions = await _permissionManagementService.GetAllPermissionsAsync(actingId);

            var roles = await _roleService.GetRolesAsync(actingId);
            var prevRoleId = SelectedRole?.RoleId;
            Roles.Clear();
            foreach (var r in roles) Roles.Add(r);

            var users = await _userService.GetAllUsersBriefAsync(actingId);
            var prevUserId = SelectedUser?.UserId;
            Users.Clear();
            foreach (var u in users) Users.Add(u);

            SelectedRole = Roles.FirstOrDefault(r => r.RoleId == prevRoleId) ?? Roles.FirstOrDefault();
            SelectedUser = Users.FirstOrDefault(u => u.UserId == prevUserId) ?? Users.FirstOrDefault(u => !u.IsProtectedSystemAccount) ?? Users.FirstOrDefault();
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

    public async Task FocusRoleAsync(Guid roleId)
    {
        SelectedTabIndex = 0;
        await InitializeAsync();
        var match = Roles.FirstOrDefault(r => r.RoleId == roleId);
        if (match is not null) SelectedRole = match;
    }

    public async Task FocusUserAsync(Guid userId)
    {
        SelectedTabIndex = 1;
        await InitializeAsync();
        var match = Users.FirstOrDefault(u => u.UserId == userId);
        if (match is not null) SelectedUser = match;
    }

    private async Task LoadRolePermissionsAsync()
    {
        if (SelectedRole is null || !_sessionContext.IsAuthenticated) return;

        try
        {
            var assignedIds = (await _permissionManagementService.GetRolePermissionIdsAsync(
                RequireCurrentUserId(_sessionContext), SelectedRole.RoleId)).ToHashSet();

            var term = RoleSearchText?.Trim() ?? string.Empty;
            var filtered = string.IsNullOrWhiteSpace(term)
                ? _allPermissions
                : _allPermissions.Where(p =>
                    p.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    p.Code.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    p.ModuleName.Contains(term, StringComparison.OrdinalIgnoreCase)).ToList();

            ModuleGroups.Clear();
            foreach (var grp in filtered.GroupBy(p => new { p.ModuleCode, p.ModuleName, p.IsModuleImplemented }))
            {
                var moduleGroup = new PermissionModuleGroup(grp.Key.ModuleCode, grp.Key.ModuleName, grp.Key.IsModuleImplemented);
                foreach (var p in grp)
                {
                    var isChecked = SelectedRole.RoleId == SystemRoles.DeveloperAdminRoleId || assignedIds.Contains(p.PermissionId);
                    moduleGroup.Permissions.Add(new PermissionCheckboxItem(p, isChecked));
                }
                ModuleGroups.Add(moduleGroup);
            }
        }
        catch (Exception ex)
        {
            HandleError(ex);
        }
    }

    private async Task SaveRolePermissionsAsync()
    {
        if (SelectedRole is null) return;

        IsBusy = true;
        try
        {
            var selectedIds = ModuleGroups
                .SelectMany(g => g.Permissions)
                .Where(p => p.IsAssigned)
                .Select(p => p.PermissionId)
                .ToList();

            await _roleService.AssignPermissionsAsync(RequireCurrentUserId(_sessionContext), SelectedRole.RoleId, selectedIds);
            _notifications.ShowSuccess($"Permissions saved for role '{SelectedRole.Name}'.");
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

    private void SetAllRolePermissions(bool value)
    {
        if (!IsSelectedRoleEditable) return;
        foreach (var group in ModuleGroups)
        {
            foreach (var p in group.Permissions)
                p.IsAssigned = value;
        }
    }

    private async Task LoadUserOverridesAsync()
    {
        if (SelectedUser is null || !_sessionContext.IsAuthenticated) return;

        try
        {
            var items = await _permissionManagementService.GetUserPermissionOverridesAsync(
                RequireCurrentUserId(_sessionContext), SelectedUser.UserId);

            _allUserOverrideRows = items.Select(i => new UserPermissionOverrideRow(i)).ToList();
            ApplyUserOverrideFilter();
        }
        catch (Exception ex)
        {
            HandleError(ex);
        }
    }

    private void ApplyUserOverrideFilter()
    {
        var term = UserSearchText?.Trim() ?? string.Empty;
        FilteredUserOverrides.Clear();
        foreach (var row in _allUserOverrideRows)
        {
            if (string.IsNullOrWhiteSpace(term) ||
                row.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                row.Code.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                row.ModuleName.Contains(term, StringComparison.OrdinalIgnoreCase))
            {
                FilteredUserOverrides.Add(row);
            }
        }
    }

    private async Task SaveUserOverridesAsync()
    {
        if (SelectedUser is null) return;

        IsBusy = true;
        try
        {
            var changes = _allUserOverrideRows
                .Select(r => new UserPermissionOverrideChangeDto(r.PermissionId, r.OverrideState))
                .ToList();

            await _permissionManagementService.UpdateUserPermissionOverridesAsync(
                RequireCurrentUserId(_sessionContext),
                new UpdateUserPermissionOverridesRequestDto(SelectedUser.UserId, changes));

            _notifications.ShowSuccess($"Permission overrides saved for '{SelectedUser.Username}'.");
            await LoadUserOverridesAsync();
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
