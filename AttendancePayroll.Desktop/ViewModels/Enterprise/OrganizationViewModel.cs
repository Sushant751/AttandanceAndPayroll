using System.Collections.ObjectModel;
using System.Windows.Input;
using AttendancePayroll.Application.DTOs;
using AttendancePayroll.Application.Interfaces;
using AttendancePayroll.Desktop.Services;
using AttendancePayroll.Domain.Constants;

namespace AttendancePayroll.Desktop.ViewModels.Enterprise;

public sealed class OrganizationViewModel : BaseViewModel
{
    private readonly IOrganizationService _orgService;
    private readonly ISessionContext _session;
    private readonly NotificationService _notifications;

    private string _companyName = string.Empty;
    private string _companyCode = string.Empty;
    private string _companyPan = string.Empty;
    private string _companyGst = string.Empty;
    private string _companyCity = string.Empty;
    private string _companyState = "Maharashtra";
    private string _financialYear = "2026-2027";

    private CompanyDto? _selectedCompany;
    private string _branchName = string.Empty;
    private string _branchCode = string.Empty;
    private string _branchCity = string.Empty;

    private BranchDto? _selectedBranch;
    private string _deptName = string.Empty;
    private string _deptCode = string.Empty;

    private DepartmentDto? _selectedDept;
    private string _desigName = string.Empty;
    private string _desigCode = string.Empty;
    private string _desigGrade = "G1";

    public OrganizationViewModel(IOrganizationService orgService, ISessionContext session, NotificationService notifications)
    {
        _orgService = orgService;
        _session = session;
        _notifications = notifications;

        RefreshCommand = new AsyncRelayCommand(InitializeAsync, () => !IsBusy, OnErr);
        AddCompanyCommand = new AuthorizedAsyncRelayCommand(_session, PermissionCodes.CompanyAdd, AddCompanyAsync, onError: OnErr);
        AddBranchCommand = new AuthorizedAsyncRelayCommand(_session, PermissionCodes.BranchAdd, AddBranchAsync, onError: OnErr);
        AddDepartmentCommand = new AuthorizedAsyncRelayCommand(_session, PermissionCodes.DepartmentAdd, AddDepartmentAsync, onError: OnErr);
        AddDesignationCommand = new AuthorizedAsyncRelayCommand(_session, PermissionCodes.DesignationAdd, AddDesignationAsync, onError: OnErr);
    }

    public ObservableCollection<CompanyDto> Companies { get; } = new();
    public ObservableCollection<BranchDto> Branches { get; } = new();
    public ObservableCollection<DepartmentDto> Departments { get; } = new();
    public ObservableCollection<DesignationDto> Designations { get; } = new();

    public string CompanyName { get => _companyName; set => SetProperty(ref _companyName, value); }
    public string CompanyCode { get => _companyCode; set => SetProperty(ref _companyCode, value); }
    public string CompanyPan { get => _companyPan; set => SetProperty(ref _companyPan, value); }
    public string CompanyGst { get => _companyGst; set => SetProperty(ref _companyGst, value); }
    public string CompanyCity { get => _companyCity; set => SetProperty(ref _companyCity, value); }
    public string CompanyState { get => _companyState; set => SetProperty(ref _companyState, value); }
    public string FinancialYear { get => _financialYear; set => SetProperty(ref _financialYear, value); }

    public CompanyDto? SelectedCompany { get => _selectedCompany; set => SetProperty(ref _selectedCompany, value); }
    public string BranchName { get => _branchName; set => SetProperty(ref _branchName, value); }
    public string BranchCode { get => _branchCode; set => SetProperty(ref _branchCode, value); }
    public string BranchCity { get => _branchCity; set => SetProperty(ref _branchCity, value); }

    public BranchDto? SelectedBranch { get => _selectedBranch; set => SetProperty(ref _selectedBranch, value); }
    public string DeptName { get => _deptName; set => SetProperty(ref _deptName, value); }
    public string DeptCode { get => _deptCode; set => SetProperty(ref _deptCode, value); }

    public DepartmentDto? SelectedDept { get => _selectedDept; set => SetProperty(ref _selectedDept, value); }
    public string DesigName { get => _desigName; set => SetProperty(ref _desigName, value); }
    public string DesigCode { get => _desigCode; set => SetProperty(ref _desigCode, value); }
    public string DesigGrade { get => _desigGrade; set => SetProperty(ref _desigGrade, value); }

    public bool IsSuperAdmin => _session.CurrentUser?.IsDeveloperAdmin == true;

    public ICommand RefreshCommand { get; }
    public ICommand AddCompanyCommand { get; }
    public ICommand AddBranchCommand { get; }
    public ICommand AddDepartmentCommand { get; }
    public ICommand AddDesignationCommand { get; }

    public override async Task InitializeAsync()
    {
        if (!_session.IsAuthenticated) return;
        IsBusy = true;
        try
        {
            var uid = RequireCurrentUserId(_session);
            OnPropertyChanged(nameof(IsSuperAdmin));
            Companies.Clear();
            foreach (var c in await _orgService.GetCompaniesAsync(uid)) Companies.Add(c);
            SelectedCompany ??= Companies.FirstOrDefault();

            Branches.Clear();
            foreach (var b in await _orgService.GetBranchesAsync(uid)) Branches.Add(b);
            SelectedBranch ??= Branches.FirstOrDefault();

            Departments.Clear();
            foreach (var d in await _orgService.GetDepartmentsAsync(uid)) Departments.Add(d);
            SelectedDept ??= Departments.FirstOrDefault();

            Designations.Clear();
            foreach (var g in await _orgService.GetDesignationsAsync(uid)) Designations.Add(g);
        }
        catch (Exception ex) { OnErr(ex); }
        finally { IsBusy = false; }
    }

    private async Task AddCompanyAsync()
    {
        var dto = await _orgService.SaveCompanyAsync(RequireCurrentUserId(_session), new SaveCompanyRequestDto(
            null, CompanyName, CompanyCode, null, CompanyPan, null, CompanyGst, null, CompanyState, CompanyCity, null, null, null, null, FinancialYear, true));
        CompanyName = CompanyCode = CompanyPan = CompanyGst = CompanyCity = string.Empty;
        _notifications.ShowSuccess($"Company '{dto.CompanyName}' saved.");
        await InitializeAsync();
    }

    private async Task AddBranchAsync()
    {
        if (SelectedCompany is null) { _notifications.ShowWarning("Create and select a company first."); return; }
        var dto = await _orgService.SaveBranchAsync(RequireCurrentUserId(_session), new SaveBranchRequestDto(
            null, SelectedCompany.CompanyId, BranchName, BranchCode, null, CompanyState, BranchCity, null, null, null, true));
        BranchName = BranchCode = BranchCity = string.Empty;
        _notifications.ShowSuccess($"Branch '{dto.BranchName}' saved.");
        await InitializeAsync();
    }

    private async Task AddDepartmentAsync()
    {
        if (SelectedBranch is null) { _notifications.ShowWarning("Create and select a branch first."); return; }
        var dto = await _orgService.SaveDepartmentAsync(RequireCurrentUserId(_session), new SaveDepartmentRequestDto(
            null, SelectedBranch.BranchId, DeptName, DeptCode, null, true));
        DeptName = DeptCode = string.Empty;
        _notifications.ShowSuccess($"Department '{dto.DepartmentName}' saved.");
        await InitializeAsync();
    }

    private async Task AddDesignationAsync()
    {
        if (SelectedDept is null) { _notifications.ShowWarning("Create and select a department first."); return; }
        var dto = await _orgService.SaveDesignationAsync(RequireCurrentUserId(_session), new SaveDesignationRequestDto(
            null, SelectedDept.DepartmentId, DesigName, DesigCode, DesigGrade, null, true));
        DesigName = DesigCode = string.Empty;
        _notifications.ShowSuccess($"Designation '{dto.DesignationName}' saved.");
        await InitializeAsync();
    }

    private void OnErr(Exception ex) { ErrorMessage = ex.Message; _notifications.ShowError(ex.Message); IsBusy = false; }
}
