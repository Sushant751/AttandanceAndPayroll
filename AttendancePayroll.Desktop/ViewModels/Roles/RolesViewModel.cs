using System.Collections.ObjectModel;
using System.Windows.Input;
using AttendancePayroll.Application.DTOs;
using AttendancePayroll.Application.Interfaces;
using AttendancePayroll.Desktop.Services;
using AttendancePayroll.Desktop.Views.Dialogs;
using AttendancePayroll.Domain.Constants;

namespace AttendancePayroll.Desktop.ViewModels.Roles;

public sealed class RolesViewModel : BaseViewModel
{
    private readonly IRoleService _roleService;
    private readonly ISessionContext _sessionContext;
    private readonly NotificationService _notifications;
    private readonly DialogService _dialogs;

    private string _searchTerm = string.Empty;

    public event EventHandler<Guid>? OpenRolePermissionsRequested;

    public RolesViewModel(
        IRoleService roleService,
        ISessionContext sessionContext,
        NotificationService notifications,
        DialogService dialogs)
    {
        _roleService = roleService;
        _sessionContext = sessionContext;
        _notifications = notifications;
        _dialogs = dialogs;

        RefreshCommand = new AsyncRelayCommand(LoadRolesAsync, () => !IsBusy, HandleError);
        AddRoleCommand = new AuthorizedAsyncRelayCommand(_sessionContext, PermissionCodes.RoleAdd, AddRoleAsync, onError: HandleError);
        EditRoleCommand = new AuthorizedAsyncRelayCommand(_sessionContext, PermissionCodes.RoleEdit, EditRoleAsync, param => param is RoleListItemDto, HandleError);
        ToggleActiveCommand = new AuthorizedAsyncRelayCommand(_sessionContext, PermissionCodes.RoleEdit, ToggleActiveAsync, param => param is RoleListItemDto, HandleError);
        DeleteRoleCommand = new AuthorizedAsyncRelayCommand(_sessionContext, PermissionCodes.RoleDelete, DeleteRoleAsync, param => param is RoleListItemDto, HandleError);
        CopyPermissionsCommand = new AuthorizedAsyncRelayCommand(_sessionContext, PermissionCodes.PermissionAssign, CopyPermissionsAsync, param => param is RoleListItemDto, HandleError);
        ViewUsersCommand = new AsyncRelayCommand(ViewUsersAsync, param => param is RoleListItemDto, HandleError);
        EditPermissionsCommand = new RelayCommand(param =>
        {
            if (param is RoleListItemDto r) OpenRolePermissionsRequested?.Invoke(this, r.RoleId);
        });
    }

    public ObservableCollection<RoleListItemDto> Roles { get; } = new();

    public string SearchTerm { get => _searchTerm; set => SetProperty(ref _searchTerm, value); }

    public bool CanAdd => HasPerm(PermissionCodes.RoleAdd);
    public bool CanEdit => HasPerm(PermissionCodes.RoleEdit);
    public bool CanDelete => HasPerm(PermissionCodes.RoleDelete);
    public bool CanAssignPermissions => HasPerm(PermissionCodes.PermissionAssign);

    public ICommand RefreshCommand { get; }
    public ICommand AddRoleCommand { get; }
    public ICommand EditRoleCommand { get; }
    public ICommand ToggleActiveCommand { get; }
    public ICommand DeleteRoleCommand { get; }
    public ICommand CopyPermissionsCommand { get; }
    public ICommand ViewUsersCommand { get; }
    public ICommand EditPermissionsCommand { get; }

    public override async Task InitializeAsync()
    {
        if (!_sessionContext.IsAuthenticated) return;

        OnPropertyChanged(nameof(CanAdd));
        OnPropertyChanged(nameof(CanEdit));
        OnPropertyChanged(nameof(CanDelete));
        OnPropertyChanged(nameof(CanAssignPermissions));

        await LoadRolesAsync();
    }

    public async Task LoadRolesAsync()
    {
        IsBusy = true;
        ErrorMessage = null;
        try
        {
            var roles = await _roleService.GetRolesAsync(
                RequireCurrentUserId(_sessionContext),
                string.IsNullOrWhiteSpace(SearchTerm) ? null : SearchTerm.Trim());

            Roles.Clear();
            foreach (var r in roles) Roles.Add(r);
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

    private async Task AddRoleAsync()
    {
        var dlg = new RoleEditorDialog(null) { Owner = System.Windows.Application.Current.MainWindow };
        if (dlg.ShowDialog() != true) return;

        await _roleService.CreateRoleAsync(
            RequireCurrentUserId(_sessionContext),
            new CreateRoleRequestDto(dlg.RoleName, dlg.Description, dlg.IsActiveRole));

        _notifications.ShowSuccess($"Role '{dlg.RoleName}' created.");
        await LoadRolesAsync();
    }

    private async Task EditRoleAsync(object? param)
    {
        if (param is not RoleListItemDto item) return;

        var dlg = new RoleEditorDialog(item) { Owner = System.Windows.Application.Current.MainWindow };
        if (dlg.ShowDialog() != true) return;

        await _roleService.UpdateRoleAsync(
            RequireCurrentUserId(_sessionContext),
            new UpdateRoleRequestDto(item.RoleId, dlg.RoleName, dlg.Description, dlg.IsActiveRole));

        _notifications.ShowSuccess($"Role '{dlg.RoleName}' updated.");
        await LoadRolesAsync();
    }

    private async Task ToggleActiveAsync(object? param)
    {
        if (param is not RoleListItemDto item) return;

        var action = item.IsActive ? "deactivate" : "activate";
        if (!_dialogs.Confirm("Confirm Role Change", $"Are you sure you want to {action} role '{item.Name}'?"))
            return;

        var actingId = RequireCurrentUserId(_sessionContext);
        if (item.IsActive)
            await _roleService.DeactivateRoleAsync(actingId, item.RoleId);
        else
            await _roleService.ActivateRoleAsync(actingId, item.RoleId);

        _notifications.ShowSuccess($"Role '{item.Name}' {(item.IsActive ? "deactivated" : "activated")}.");
        await LoadRolesAsync();
    }

    private async Task DeleteRoleAsync(object? param)
    {
        if (param is not RoleListItemDto item) return;

        if (!_dialogs.Confirm("Delete Role", $"Permanently delete custom role '{item.Name}'?"))
            return;

        await _roleService.DeleteRoleAsync(RequireCurrentUserId(_sessionContext), item.RoleId);
        _notifications.ShowSuccess($"Role '{item.Name}' deleted.");
        await LoadRolesAsync();
    }

    private async Task CopyPermissionsAsync(object? param)
    {
        if (param is not RoleListItemDto targetRole) return;

        var sourceCandidates = Roles.Where(r => r.RoleId != targetRole.RoleId).ToList();
        var dlg = new CopyPermissionsDialog(targetRole.Name, sourceCandidates)
        {
            Owner = System.Windows.Application.Current.MainWindow
        };

        if (dlg.ShowDialog() != true || dlg.SelectedSourceRoleId is null) return;

        await _roleService.CopyPermissionsAsync(
            RequireCurrentUserId(_sessionContext),
            dlg.SelectedSourceRoleId.Value,
            targetRole.RoleId);

        _notifications.ShowSuccess($"Permissions copied into '{targetRole.Name}'.");
        await LoadRolesAsync();
    }

    private async Task ViewUsersAsync(object? param)
    {
        if (param is not RoleListItemDto item) return;

        var users = await _roleService.GetRoleUsersAsync(RequireCurrentUserId(_sessionContext), item.RoleId);
        var dlg = new RoleUsersDialog(item.Name, users)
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
