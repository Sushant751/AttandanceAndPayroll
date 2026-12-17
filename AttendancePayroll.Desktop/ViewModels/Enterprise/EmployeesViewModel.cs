using System.Collections.ObjectModel;
using System.Windows.Input;
using AttendancePayroll.Application.DTOs;
using AttendancePayroll.Application.Interfaces;
using AttendancePayroll.Desktop.Services;
using AttendancePayroll.Desktop.Views.Dialogs;
using AttendancePayroll.Domain.Constants;
using AttendancePayroll.Domain.Enums;

namespace AttendancePayroll.Desktop.ViewModels.Enterprise;

public sealed class EmployeesViewModel : BaseViewModel
{
    private readonly IEmployeeService _employeeService;
    private readonly IOrganizationService _orgService;
    private readonly IUserService _userService;
    private readonly IRoleService _roleService;
    private readonly ISessionContext _session;
    private readonly NotificationService _notifications;

    private string _searchTerm = string.Empty;
    private EmployeeListItemDto? _selectedEmployee;
    private EmployeeProfileDto? _selectedProfile;

    // Employee registration fields
    private string _empCode = string.Empty;
    private string _firstName = string.Empty;
    private string _lastName = string.Empty;
    private string _email = string.Empty;
    private string _mobile = string.Empty;
    private string _pan = string.Empty;
    private string _aadhaar = string.Empty;
    private string _biometricId = string.Empty;
    private DateTime _joiningDate = DateTime.Today;
    private CompanyDto? _selectedCompany;
    private BranchDto? _selectedBranch;
    private DepartmentDto? _selectedDepartment;
    private DesignationDto? _selectedDesignation;

    // Unified Login Account Creation fields (Employee IS User)
    private bool _createLoginAccount = true;
    private string _loginUsername = string.Empty;
    private string _loginPassword = string.Empty;
    private RoleListItemDto? _selectedRole;

    public EmployeesViewModel(
        IEmployeeService employeeService,
        IOrganizationService orgService,
        IUserService userService,
        IRoleService roleService,
        ISessionContext session,
        NotificationService notifications)
    {
        _employeeService = employeeService;
        _orgService = orgService;
        _userService = userService;
        _roleService = roleService;
        _session = session;
        _notifications = notifications;

        RefreshCommand = new AsyncRelayCommand(InitializeAsync, () => !IsBusy, OnErr);
        SearchCommand = new AsyncRelayCommand(LoadEmployeesAsync, () => !IsBusy, OnErr);
        RegisterEmployeeCommand = new AuthorizedAsyncRelayCommand(_session, PermissionCodes.EmployeeAdd, RegisterEmployeeAsync, onError: OnErr);
        EditEmployeeCommand = new AuthorizedAsyncRelayCommand(_session, PermissionCodes.EmployeeEdit, EditSelectedEmployeeAsync, () => SelectedEmployee is not null, OnErr);
        ManageEmployeeLoginCommand = new AuthorizedAsyncRelayCommand(_session, PermissionCodes.EmployeeEdit, ManageSelectedEmployeeLoginAsync, () => SelectedEmployee is not null, OnErr);
        MarkResignedCommand = new AuthorizedAsyncRelayCommand(_session, PermissionCodes.EmployeeEdit, () => ChangeStatusAsync(EmploymentStatus.Resigned), () => SelectedEmployee is not null, OnErr);
        MarkTerminatedCommand = new AuthorizedAsyncRelayCommand(_session, PermissionCodes.EmployeeEdit, () => ChangeStatusAsync(EmploymentStatus.Terminated), () => SelectedEmployee is not null, OnErr);
        MarkRejoinedCommand = new AuthorizedAsyncRelayCommand(_session, PermissionCodes.EmployeeEdit, () => ChangeStatusAsync(EmploymentStatus.Rejoined), () => SelectedEmployee is not null, OnErr);
    }

    public ObservableCollection<EmployeeListItemDto> Employees { get; } = new();
    public ObservableCollection<CompanyDto> Companies { get; } = new();
    public ObservableCollection<BranchDto> Branches { get; } = new();
    public ObservableCollection<DepartmentDto> Departments { get; } = new();
    public ObservableCollection<DesignationDto> Designations { get; } = new();
    public ObservableCollection<RoleListItemDto> Roles { get; } = new();

    public string SearchTerm { get => _searchTerm; set => SetProperty(ref _searchTerm, value); }
    public EmployeeListItemDto? SelectedEmployee
    {
        get => _selectedEmployee;
        set
        {
            if (SetProperty(ref _selectedEmployee, value))
            {
                ((AuthorizedAsyncRelayCommand)EditEmployeeCommand).RaiseCanExecuteChanged();
                ((AuthorizedAsyncRelayCommand)ManageEmployeeLoginCommand).RaiseCanExecuteChanged();
                ((AuthorizedAsyncRelayCommand)MarkResignedCommand).RaiseCanExecuteChanged();
                ((AuthorizedAsyncRelayCommand)MarkTerminatedCommand).RaiseCanExecuteChanged();
                ((AuthorizedAsyncRelayCommand)MarkRejoinedCommand).RaiseCanExecuteChanged();
                if (!IsBusy) _ = LoadSelectedProfileAsync();
            }
        }
    }

    public EmployeeProfileDto? SelectedProfile { get => _selectedProfile; private set => SetProperty(ref _selectedProfile, value); }

    public string EmpCode { get => _empCode; set => SetProperty(ref _empCode, value); }
    public string FirstName { get => _firstName; set => SetProperty(ref _firstName, value); }
    public string LastName { get => _lastName; set => SetProperty(ref _lastName, value); }
    public string Email { get => _email; set => SetProperty(ref _email, value); }
    public string Mobile { get => _mobile; set => SetProperty(ref _mobile, value); }
    public string Pan { get => _pan; set => SetProperty(ref _pan, value); }
    public string Aadhaar { get => _aadhaar; set => SetProperty(ref _aadhaar, value); }
    public string BiometricId { get => _biometricId; set => SetProperty(ref _biometricId, value); }
    public DateTime JoiningDate { get => _joiningDate; set => SetProperty(ref _joiningDate, value); }
    public CompanyDto? SelectedCompany { get => _selectedCompany; set => SetProperty(ref _selectedCompany, value); }
    public BranchDto? SelectedBranch { get => _selectedBranch; set => SetProperty(ref _selectedBranch, value); }
    public DepartmentDto? SelectedDepartment { get => _selectedDepartment; set => SetProperty(ref _selectedDepartment, value); }
    public DesignationDto? SelectedDesignation { get => _selectedDesignation; set => SetProperty(ref _selectedDesignation, value); }

    public bool CreateLoginAccount { get => _createLoginAccount; set => SetProperty(ref _createLoginAccount, value); }
    public string LoginUsername { get => _loginUsername; set => SetProperty(ref _loginUsername, value); }
    public string LoginPassword { get => _loginPassword; set => SetProperty(ref _loginPassword, value); }
    public RoleListItemDto? SelectedRole { get => _selectedRole; set => SetProperty(ref _selectedRole, value); }

    public ICommand RefreshCommand { get; }
    public ICommand SearchCommand { get; }
    public ICommand RegisterEmployeeCommand { get; }
    public ICommand EditEmployeeCommand { get; }
    public ICommand ManageEmployeeLoginCommand { get; }
    public ICommand MarkResignedCommand { get; }
    public ICommand MarkTerminatedCommand { get; }
    public ICommand MarkRejoinedCommand { get; }

    public override async Task InitializeAsync()
    {
        if (!_session.IsAuthenticated) return;
        IsBusy = true;
        try
        {
            var uid = RequireCurrentUserId(_session);
            Companies.Clear(); foreach (var c in await _orgService.GetCompaniesAsync(uid)) Companies.Add(c);
            Branches.Clear(); foreach (var b in await _orgService.GetBranchesAsync(uid)) Branches.Add(b);
            Departments.Clear(); foreach (var d in await _orgService.GetDepartmentsAsync(uid)) Departments.Add(d);
            Designations.Clear(); foreach (var g in await _orgService.GetDesignationsAsync(uid)) Designations.Add(g);

            Roles.Clear();
            try
            {
                var isDevAdmin = _session.CurrentUser?.IsDeveloperAdmin == true;
                var allRoles = await _roleService.GetRolesAsync(uid, activeOnly: true);
                foreach (var r in allRoles)
                {
                    if (!isDevAdmin && r.RoleId == SystemRoles.DeveloperAdminRoleId)
                        continue;
                    Roles.Add(r);
                }
            }
            catch { }

            SelectedCompany ??= Companies.FirstOrDefault();
            SelectedBranch ??= Branches.FirstOrDefault();
            SelectedDepartment ??= Departments.FirstOrDefault();
            SelectedDesignation ??= Designations.FirstOrDefault();
            SelectedRole ??= Roles.FirstOrDefault(r => r.RoleId == SystemRoles.StaffRoleId) ?? Roles.FirstOrDefault();

            await LoadEmployeesAsync();
        }
        catch (Exception ex) { OnErr(ex); }
        finally { IsBusy = false; }
    }

    private async Task LoadEmployeesAsync()
    {
        var paged = await _employeeService.GetEmployeesAsync(RequireCurrentUserId(_session), SearchTerm, pageSize: 100);
        Employees.Clear();
        foreach (var e in paged.Items) Employees.Add(e);
    }

    private async Task LoadSelectedProfileAsync()
    {
        if (SelectedEmployee is null || !_session.IsAuthenticated) { SelectedProfile = null; return; }
        try
        {
            SelectedProfile = await _employeeService.GetProfileAsync(RequireCurrentUserId(_session), SelectedEmployee.EmployeeId);
        }
        catch { SelectedProfile = null; }
    }

    private async Task RegisterEmployeeAsync()
    {
        if (SelectedCompany is null || SelectedBranch is null || SelectedDepartment is null || SelectedDesignation is null)
        {
            _notifications.ShowWarning("Please configure Company, Branch, Department, and Designation in Organization first.");
            return;
        }

        var uid = RequireCurrentUserId(_session);
        Guid? linkedUserId = null;

        if (CreateLoginAccount)
        {
            if (SelectedRole is null)
            {
                _notifications.ShowWarning("Select a Role (e.g. Staff or Admin) for the login account.");
                return;
            }
            if (string.IsNullOrWhiteSpace(LoginUsername) || string.IsNullOrWhiteSpace(LoginPassword))
            {
                _notifications.ShowWarning("Enter Login Username and Password (or uncheck 'Create Login Account').");
                return;
            }

            var fullName = $"{FirstName.Trim()} {LastName.Trim()}".Trim();
            var createdUser = await _userService.CreateUserAsync(uid, new CreateUserRequestDto(
                LoginUsername.Trim(),
                string.IsNullOrWhiteSpace(fullName) ? LoginUsername.Trim() : fullName,
                Email.Trim(),
                Mobile.Trim(),
                LoginPassword,
                true,
                [SelectedRole.RoleId]));

            linkedUserId = createdUser.UserId;
        }

        await _employeeService.SaveEmployeeAsync(uid, new SaveEmployeeRequestDto(
            null, EmpCode, FirstName, null, LastName, Gender.PreferNotToSay, null, null, MaritalStatus.Single, "Indian",
            Mobile, null, Email, null, null, null, null,
            SelectedCompany.CompanyId, SelectedBranch.BranchId, SelectedDepartment.DepartmentId, SelectedDesignation.DesignationId,
            null, linkedUserId, BiometricId, JoiningDate, null, EmploymentType.FullTime, EmploymentStatus.Active, 90, null,
            Pan, Aadhaar, null, null));

        var createdMsg = CreateLoginAccount
            ? $"Employee '{FirstName} {LastName}' registered with '{SelectedRole?.Name}' login '{LoginUsername}'."
            : $"Employee '{FirstName} {LastName}' registered (no app login).";

        EmpCode = FirstName = LastName = Email = Mobile = Pan = Aadhaar = BiometricId = LoginUsername = LoginPassword = string.Empty;
        _notifications.ShowSuccess(createdMsg);
        await LoadEmployeesAsync();
    }

    private async Task ChangeStatusAsync(EmploymentStatus status)
    {
        if (SelectedEmployee is null) return;
        await _employeeService.ChangeStatusAsync(RequireCurrentUserId(_session),
            new EmployeeStatusChangeRequestDto(SelectedEmployee.EmployeeId, status, DateTime.Today, $"Status updated to {status}."));
        _notifications.ShowSuccess($"Employee '{SelectedEmployee.FullName}' status changed to {status}.");
        await LoadEmployeesAsync();
        await LoadSelectedProfileAsync();
    }

    private async Task EditSelectedEmployeeAsync()
    {
        if (SelectedEmployee is null) return;
        var uid = RequireCurrentUserId(_session);
        var profile = await _employeeService.GetProfileAsync(uid, SelectedEmployee.EmployeeId);

        var dlg = new EmployeeEditorDialog(profile, Companies.ToList(), Branches.ToList(), Departments.ToList(), Designations.ToList())
        {
            Owner = System.Windows.Application.Current.MainWindow
        };

        if (dlg.ShowDialog() != true) return;

        await _employeeService.SaveEmployeeAsync(uid, new SaveEmployeeRequestDto(
            profile.EmployeeId, profile.EmployeeCode, dlg.FirstName, profile.MiddleName, dlg.LastName,
            profile.Gender, profile.DateOfBirth, profile.BloodGroup, profile.MaritalStatus, profile.Nationality,
            dlg.Mobile, profile.AlternateMobile, dlg.Email, profile.PresentAddress, profile.PermanentAddress,
            profile.EmergencyContactName, profile.EmergencyContactPhone,
            dlg.CompanyId, dlg.BranchId, dlg.DepartmentId, dlg.DesignationId,
            profile.ReportingManagerId, profile.LinkedUserId, dlg.BiometricId,
            profile.JoiningDate, profile.ConfirmationDate, profile.EmploymentType, profile.EmploymentStatus,
            profile.ProbationPeriodDays, profile.WorkLocation,
            dlg.NewPan, null, profile.UanNumber, profile.EsicNumber));

        _notifications.ShowSuccess($"Employee '{profile.EmployeeCode}' updated.");
        await LoadEmployeesAsync();
        await LoadSelectedProfileAsync();
    }

    private async Task ManageSelectedEmployeeLoginAsync()
    {
        if (SelectedEmployee is null) return;
        var uid = RequireCurrentUserId(_session);
        UserDetailDto? existingUser = null;
        if (SelectedEmployee.LinkedUserId.HasValue)
        {
            try { existingUser = await _userService.GetUserByIdAsync(uid, SelectedEmployee.LinkedUserId.Value); } catch { }
        }

        var dlg = new EmployeeLoginDialog(SelectedEmployee.FullName, Roles.ToList(), existingUser)
        {
            Owner = System.Windows.Application.Current.MainWindow
        };

        if (dlg.ShowDialog() != true || dlg.SelectedRoleId is null) return;

        if (existingUser is null)
        {
            var createdUser = await _userService.CreateUserAsync(uid, new CreateUserRequestDto(
                dlg.Username, SelectedEmployee.FullName, SelectedEmployee.Email, SelectedEmployee.Mobile,
                dlg.Password, true, [dlg.SelectedRoleId.Value]));

            await _employeeService.LinkUserAccountAsync(uid, SelectedEmployee.EmployeeId, createdUser.UserId);
            _notifications.ShowSuccess($"Login '{dlg.Username}' created and linked to '{SelectedEmployee.FullName}'.");
        }
        else
        {
            await _userService.ResetPasswordAsync(uid, new ResetPasswordRequestDto(existingUser.UserId, dlg.Password, dlg.ConfirmPassword));
            await _userService.AssignRolesAsync(uid, existingUser.UserId, [dlg.SelectedRoleId.Value]);
            _notifications.ShowSuccess($"Password & role updated for '{existingUser.Username}'.");
        }

        await LoadEmployeesAsync();
        await LoadSelectedProfileAsync();
    }

    private void OnErr(Exception ex) { ErrorMessage = ex.Message; _notifications.ShowError(ex.Message); IsBusy = false; }
}
