using System.Collections.ObjectModel;
using System.Windows.Input;
using AttendancePayroll.Application.DTOs;
using AttendancePayroll.Application.Interfaces;
using AttendancePayroll.Desktop.Services;
using AttendancePayroll.Desktop.Views.Dialogs;
using AttendancePayroll.Domain.Constants;
using AttendancePayroll.Domain.Enums;
using Microsoft.Win32;

namespace AttendancePayroll.Desktop.ViewModels.Enterprise;

public sealed class PayrollLoansViewModel : BaseViewModel
{
    private readonly IPayrollService _payrollService;
    private readonly IAttendanceService _attendanceService;
    private readonly ILoanService _loanService;
    private readonly IPayslipService _payslipService;
    private readonly IOrganizationService _orgService;
    private readonly IEmployeeService _empService;
    private readonly ISessionContext _session;
    private readonly NotificationService _notifications;

    private int _payrollYear = IndiaTime.Today.Year;
    private int _payrollMonth = IndiaTime.Today.Month;
    private PayrollRunDto? _selectedRun;
    private bool _isInitializing;
    private EmployeeListItemDto? _reviewFilterEmployee;
    private EmployeeListItemDto? _processFilterEmployee;
    private string _attendanceReviewSummary = "Select Year & Month and click 'Load Month Attendance' to review daily employee attendance before generating payroll.";

    // Salary Assignment form (PF, ESI, PT are optional and NOT mandatory)
    private EmployeeListItemDto? _selectedEmployee;
    private decimal _basicSalary = 25000m;
    private decimal _hraAmount = 10000m;
    private decimal _conveyance = 1600m;
    private decimal _medical = 1250m;
    private decimal _special = 7150m;
    private bool _isPfApplicable;
    private bool _isEsiApplicable;
    private bool _isPtApplicable;
    private string _stateForPt = string.Empty;

    // Loan form
    private decimal _loanAmount = 50000m;
    private decimal _loanInterest = 0m;
    private int _loanTenure = 10;

    // Payslip delete remark & year filter (AttendoHR < Year > pill)
    private string _payslipDeleteRemark = string.Empty;
    private int _payslipFilterYear = IndiaTime.Today.Year;

    // Statutory Config Editor
    private StatutoryConfigDto? _selectedStatutoryConfig;
    private Guid _statConfigId = Guid.Empty;
    private string _statConfigType = "EPF";
    private string _statStateCode = "ALL";
    private string _statVersionLabel = string.Empty;
    private DateTime _statEffectiveFrom = new(IndiaTime.Today.Year, 4, 1);
    private decimal _statEmpPercent;
    private decimal _statErPercent;
    private decimal _statWageCeiling;
    private string _statSlabsJson = "[]";
    private string _statNotes = string.Empty;
    private bool _statIsActive = true;

    public PayrollLoansViewModel(
        IPayrollService payrollService,
        IAttendanceService attendanceService,
        ILoanService loanService,
        IPayslipService payslipService,
        IOrganizationService orgService,
        IEmployeeService empService,
        ISessionContext session,
        NotificationService notifications)
    {
        _payrollService = payrollService;
        _attendanceService = attendanceService;
        _loanService = loanService;
        _payslipService = payslipService;
        _orgService = orgService;
        _empService = empService;
        _session = session;
        _notifications = notifications;

        RefreshCommand = new AsyncRelayCommand(InitializeAsync, () => !IsBusy, OnErr);
        ReviewMonthAttendanceCommand = new AsyncRelayCommand(OpenAndLoadAttendanceReviewAsync, () => !IsBusy, OnErr);
        LoadAttendanceReviewCommand = new AsyncRelayCommand(LoadAttendanceReviewAsync, () => !IsBusy, OnErr);
        ClearAttendanceFilterCommand = new AsyncRelayCommand(async () => { ReviewFilterEmployee = null; await LoadAttendanceReviewAsync(); }, () => !IsBusy, OnErr);
        GoToPayrollRunsCommand = new RelayCommand(() => SelectedTabIndex = 2);
        SelectStepCommand = new RelayCommand(p => { if (p is string s && int.TryParse(s, out var idx)) SelectedTabIndex = idx; });
        ClearProcessEmployeeCommand = new RelayCommand(() => ProcessFilterEmployee = null);
        SaveSalaryCommand = new AuthorizedAsyncRelayCommand(_session, PermissionCodes.PayrollProcess, SaveSalaryAsync, onError: OnErr);
        ProcessPayrollCommand = new AuthorizedAsyncRelayCommand(_session, PermissionCodes.PayrollProcess, ProcessPayrollAsync, onError: OnErr);
        EditPayrollDetailCommand = new AuthorizedAsyncRelayCommand(_session, PermissionCodes.PayrollProcess, EditPayrollDetailAsync, onError: OnErr);
        ApprovePayrollCommand = new AuthorizedAsyncRelayCommand(_session, PermissionCodes.PayrollApprove, ApprovePayrollAsync, onError: OnErr);
        LockPayrollCommand = new AuthorizedAsyncRelayCommand(_session, PermissionCodes.PayrollLock, LockPayrollAsync, onError: OnErr);
        UnlockPayrollCommand = new AuthorizedAsyncRelayCommand(_session, PermissionCodes.PayrollReopen, UnlockPayrollAsync, onError: OnErr);
        GeneratePayslipsCommand = new AuthorizedAsyncRelayCommand(_session, PermissionCodes.PayslipGenerate, GeneratePayslipsAsync, onError: OnErr);
        GenerateSinglePayslipCommand = new AuthorizedAsyncRelayCommand(_session, PermissionCodes.PayslipGenerate, GenerateSinglePayslipAsync, onError: OnErr);
        ViewPayslipCommand = new AuthorizedAsyncRelayCommand(_session, PermissionCodes.PayslipView, ViewPayslipAsync, onError: OnErr);
        DownloadPayslipPdfCommand = new AuthorizedAsyncRelayCommand(_session, PermissionCodes.PayslipView, DownloadPayslipPdfAsync, onError: OnErr);
        DeletePayslipCommand = new AuthorizedAsyncRelayCommand(_session, PermissionCodes.PayslipGenerate, DeletePayslipAsync, onError: OnErr);
        PrevPayslipYearCommand = new AsyncRelayCommand(async () => { PayslipFilterYear--; await ReloadPayslipsAsync(); }, () => !IsBusy, OnErr);
        NextPayslipYearCommand = new AsyncRelayCommand(async () => { PayslipFilterYear++; await ReloadPayslipsAsync(); }, () => !IsBusy, OnErr);
        CreateLoanCommand = new AuthorizedAsyncRelayCommand(_session, PermissionCodes.LoanAdd, CreateLoanAsync, onError: OnErr);
        DisburseLoanCommand = new AuthorizedAsyncRelayCommand(_session, PermissionCodes.LoanApprove, DisburseLoanAsync, onError: OnErr);
        SaveStatutoryConfigCommand = new AuthorizedAsyncRelayCommand(_session, PermissionCodes.StatutoryConfigure, SaveStatutoryConfigAsync, onError: OnErr);
        NewStatutoryConfigCommand = new RelayCommand(ResetStatutoryEditor);
    }

    public ObservableCollection<EmployeeListItemDto> Employees { get; } = new();
    public ObservableCollection<AttendanceRecordDto> ReviewAttendanceRecords { get; } = new();
    public ObservableCollection<EmployeeSalaryAssignmentDto> SalaryAssignments { get; } = new();
    public ObservableCollection<PayrollRunDto> PayrollRuns { get; } = new();
    public ObservableCollection<PayrollDetailDto> PayrollDetails { get; } = new();
    public ObservableCollection<StatutoryConfigDto> StatutoryConfigs { get; } = new();
    public ObservableCollection<EmployeeLoanDto> Loans { get; } = new();
    public ObservableCollection<PayslipDto> Payslips { get; } = new();

    public int PayrollYear { get => _payrollYear; set => SetProperty(ref _payrollYear, value); }
    public int PayrollMonth { get => _payrollMonth; set => SetProperty(ref _payrollMonth, value); }
    public EmployeeListItemDto? ReviewFilterEmployee { get => _reviewFilterEmployee; set => SetProperty(ref _reviewFilterEmployee, value); }
    public EmployeeListItemDto? ProcessFilterEmployee { get => _processFilterEmployee; set => SetProperty(ref _processFilterEmployee, value); }
    public string AttendanceReviewSummary { get => _attendanceReviewSummary; private set => SetProperty(ref _attendanceReviewSummary, value); }
    public PayrollRunDto? SelectedRun
    {
        get => _selectedRun;
        set
        {
            if (SetProperty(ref _selectedRun, value))
            {
                NotifySelectedRunKpis();
                if (!_isInitializing) _ = LoadRunDetailsAsync();
            }
        }
    }

    private EmployeeSalaryAssignmentDto? _selectedSalaryAssignment;
    public EmployeeSalaryAssignmentDto? SelectedSalaryAssignment
    {
        get => _selectedSalaryAssignment;
        set
        {
            if (SetProperty(ref _selectedSalaryAssignment, value) && value is not null)
            {
                SelectedEmployee = Employees.FirstOrDefault(e => e.EmployeeId == value.EmployeeId) ?? SelectedEmployee;
                BasicSalary = value.BasicSalary;
                HraAmount = value.HraAmount;
                Conveyance = value.ConveyanceAmount;
                Medical = value.MedicalAllowance;
                Special = value.SpecialAllowance;
                IsPfApplicable = value.IsPfApplicable;
                IsEsiApplicable = value.IsEsiApplicable;
                IsPtApplicable = value.IsPtApplicable;
                StateForPt = value.StateForPt ?? string.Empty;
            }
        }
    }

    public EmployeeListItemDto? SelectedEmployee { get => _selectedEmployee; set => SetProperty(ref _selectedEmployee, value); }
    public decimal BasicSalary { get => _basicSalary; set { if (SetProperty(ref _basicSalary, value)) OnPropertyChanged(nameof(PreviewMonthlyGross)); } }
    public decimal HraAmount { get => _hraAmount; set { if (SetProperty(ref _hraAmount, value)) OnPropertyChanged(nameof(PreviewMonthlyGross)); } }
    public decimal Conveyance { get => _conveyance; set { if (SetProperty(ref _conveyance, value)) OnPropertyChanged(nameof(PreviewMonthlyGross)); } }
    public decimal Medical { get => _medical; set { if (SetProperty(ref _medical, value)) OnPropertyChanged(nameof(PreviewMonthlyGross)); } }
    public decimal Special { get => _special; set { if (SetProperty(ref _special, value)) OnPropertyChanged(nameof(PreviewMonthlyGross)); } }
    public decimal PreviewMonthlyGross => BasicSalary + HraAmount + Conveyance + Medical + Special;
    public bool IsPfApplicable { get => _isPfApplicable; set => SetProperty(ref _isPfApplicable, value); }
    public bool IsEsiApplicable { get => _isEsiApplicable; set => SetProperty(ref _isEsiApplicable, value); }
    public bool IsPtApplicable { get => _isPtApplicable; set => SetProperty(ref _isPtApplicable, value); }
    public string StateForPt { get => _stateForPt; set => SetProperty(ref _stateForPt, value); }

    // Attendance Review KPI Cards
    private int _reviewPresentCount;
    private int _reviewHalfDayCount;
    private int _reviewLeaveCount;
    private int _reviewAbsentCount;
    private int _reviewMissingCount;
    public int ReviewPresentCount { get => _reviewPresentCount; private set => SetProperty(ref _reviewPresentCount, value); }
    public int ReviewHalfDayCount { get => _reviewHalfDayCount; private set => SetProperty(ref _reviewHalfDayCount, value); }
    public int ReviewLeaveCount { get => _reviewLeaveCount; private set => SetProperty(ref _reviewLeaveCount, value); }
    public int ReviewAbsentCount { get => _reviewAbsentCount; private set => SetProperty(ref _reviewAbsentCount, value); }
    public int ReviewMissingCount { get => _reviewMissingCount; private set => SetProperty(ref _reviewMissingCount, value); }

    // Selected Run KPI Cards
    public int SelectedRunEmployees => SelectedRun?.TotalEmployees ?? 0;
    public decimal SelectedRunGross => SelectedRun?.TotalGross ?? 0m;
    public decimal SelectedRunDeductions => SelectedRun?.TotalDeductions ?? 0m;
    public decimal SelectedRunNet => SelectedRun?.TotalNetPay ?? 0m;
    public string SelectedRunStatus => SelectedRun?.Status.ToString() ?? "No Run Selected";
    public string SalaryCountSummary => $"{SalaryAssignments.Count} configured";

    private void NotifySelectedRunKpis()
    {
        OnPropertyChanged(nameof(SelectedRunEmployees));
        OnPropertyChanged(nameof(SelectedRunGross));
        OnPropertyChanged(nameof(SelectedRunDeductions));
        OnPropertyChanged(nameof(SelectedRunNet));
        OnPropertyChanged(nameof(SelectedRunStatus));
    }

    public decimal LoanAmount { get => _loanAmount; set => SetProperty(ref _loanAmount, value); }
    public decimal LoanInterest { get => _loanInterest; set => SetProperty(ref _loanInterest, value); }
    public int LoanTenure { get => _loanTenure; set => SetProperty(ref _loanTenure, value); }
    public string PayslipDeleteRemark { get => _payslipDeleteRemark; set => SetProperty(ref _payslipDeleteRemark, value); }
    public int PayslipFilterYear { get => _payslipFilterYear; set => SetProperty(ref _payslipFilterYear, value); }
    public string PayslipsCountLabel => $"{Payslips.Count} Payslip{(Payslips.Count == 1 ? "" : "s")} in {PayslipFilterYear}";

    private int _selectedTabIndex;
    public int SelectedTabIndex { get => _selectedTabIndex; set => SetProperty(ref _selectedTabIndex, value); }
    public bool CanViewPayroll => HasPerm(PermissionCodes.PayrollView);
    public bool CanViewLoans => HasPerm(PermissionCodes.LoanView);
    public bool CanManagePayslips => HasPerm(PermissionCodes.PayslipGenerate);
    public bool CanConfigureStatutory => HasPerm(PermissionCodes.StatutoryConfigure);

    public IReadOnlyList<string> StatutoryTypes { get; } = ["EPF", "ESI", "PT", "TDS", "LWF"];
    public StatutoryConfigDto? SelectedStatutoryConfig
    {
        get => _selectedStatutoryConfig;
        set
        {
            if (SetProperty(ref _selectedStatutoryConfig, value) && value is not null)
            {
                _statConfigId = value.ConfigId;
                StatConfigType = value.ConfigType;
                StatStateCode = value.StateCode;
                StatVersionLabel = value.VersionLabel;
                StatEffectiveFrom = value.EffectiveFrom;
                StatEmpPercent = value.EmployeeRatePercent;
                StatErPercent = value.EmployerRatePercent;
                StatWageCeiling = value.WageCeiling;
                StatSlabsJson = value.SlabsJson;
                StatNotes = value.Notes ?? string.Empty;
                StatIsActive = value.IsActive;
            }
        }
    }
    public string StatConfigType { get => _statConfigType; set => SetProperty(ref _statConfigType, value); }
    public string StatStateCode { get => _statStateCode; set => SetProperty(ref _statStateCode, value); }
    public string StatVersionLabel { get => _statVersionLabel; set => SetProperty(ref _statVersionLabel, value); }
    public DateTime StatEffectiveFrom { get => _statEffectiveFrom; set => SetProperty(ref _statEffectiveFrom, value); }
    public decimal StatEmpPercent { get => _statEmpPercent; set => SetProperty(ref _statEmpPercent, value); }
    public decimal StatErPercent { get => _statErPercent; set => SetProperty(ref _statErPercent, value); }
    public decimal StatWageCeiling { get => _statWageCeiling; set => SetProperty(ref _statWageCeiling, value); }
    public string StatSlabsJson { get => _statSlabsJson; set => SetProperty(ref _statSlabsJson, value); }
    public string StatNotes { get => _statNotes; set => SetProperty(ref _statNotes, value); }
    public bool StatIsActive { get => _statIsActive; set => SetProperty(ref _statIsActive, value); }
    private bool HasPerm(string code) => _session.CurrentUser is { } u && (u.IsDeveloperAdmin || u.Permissions.Contains(code));

    public ICommand RefreshCommand { get; }
    public ICommand ReviewMonthAttendanceCommand { get; }
    public ICommand LoadAttendanceReviewCommand { get; }
    public ICommand ClearAttendanceFilterCommand { get; }
    public ICommand GoToPayrollRunsCommand { get; }
    public ICommand SelectStepCommand { get; }
    public ICommand ClearProcessEmployeeCommand { get; }
    public ICommand SaveSalaryCommand { get; }
    public ICommand ProcessPayrollCommand { get; }
    public ICommand EditPayrollDetailCommand { get; }
    public ICommand ApprovePayrollCommand { get; }
    public ICommand LockPayrollCommand { get; }
    public ICommand UnlockPayrollCommand { get; }
    public ICommand GeneratePayslipsCommand { get; }
    public ICommand GenerateSinglePayslipCommand { get; }
    public ICommand ViewPayslipCommand { get; }
    public ICommand DownloadPayslipPdfCommand { get; }
    public ICommand DeletePayslipCommand { get; }
    public ICommand PrevPayslipYearCommand { get; }
    public ICommand NextPayslipYearCommand { get; }
    public ICommand CreateLoanCommand { get; }
    public ICommand DisburseLoanCommand { get; }
    public ICommand SaveStatutoryConfigCommand { get; }
    public ICommand NewStatutoryConfigCommand { get; }

    public override async Task InitializeAsync()
    {
        if (!_session.IsAuthenticated) return;
        IsBusy = true;
        _isInitializing = true;
        try
        {
            var uid = RequireCurrentUserId(_session);
            OnPropertyChanged(nameof(CanViewPayroll));
            OnPropertyChanged(nameof(CanViewLoans));
            OnPropertyChanged(nameof(CanManagePayslips));
            OnPropertyChanged(nameof(CanConfigureStatutory));
            if (!CanViewPayroll) SelectedTabIndex = 3;
            else if (SelectedTabIndex == 0 && SalaryAssignments.Count > 0) SelectedTabIndex = 2;

            Employees.Clear(); try { foreach (var e in (await _empService.GetEmployeesAsync(uid, pageSize: 200)).Items) Employees.Add(e); } catch { }
            SelectedEmployee ??= Employees.FirstOrDefault();

            SalaryAssignments.Clear();
            try { foreach (var s in await _payrollService.GetSalaryAssignmentsAsync(uid)) SalaryAssignments.Add(s); } catch { }
            OnPropertyChanged(nameof(SalaryCountSummary));

            var previousRunId = SelectedRun?.PayrollRunId;
            PayrollRuns.Clear();
            try { foreach (var r in await _payrollService.GetPayrollRunsAsync(uid)) PayrollRuns.Add(r); } catch { }
            SelectedRun = (previousRunId.HasValue ? PayrollRuns.FirstOrDefault(r => r.PayrollRunId == previousRunId.Value) : null)
                ?? PayrollRuns.FirstOrDefault();

            StatutoryConfigs.Clear();
            try { foreach (var sc in await _payrollService.GetStatutoryConfigsAsync(uid)) StatutoryConfigs.Add(sc); } catch { }

            Loans.Clear();
            try { foreach (var l in await _loanService.GetLoansAsync(uid)) Loans.Add(l); } catch { }

            Payslips.Clear();
            try { foreach (var p in await _payslipService.GetPayslipsAsync(uid, year: PayslipFilterYear)) Payslips.Add(p); } catch { }
            OnPropertyChanged(nameof(PayslipsCountLabel));

            await LoadRunDetailsAsync();

            if (CanViewPayroll)
            {
                await LoadAttendanceReviewAsync();
            }
        }
        catch (Exception ex) { OnErr(ex); }
        finally { _isInitializing = false; IsBusy = false; }
    }

    private async Task OpenAndLoadAttendanceReviewAsync()
    {
        SelectedTabIndex = 1;
        await LoadAttendanceReviewAsync();
    }

    private async Task LoadAttendanceReviewAsync()
    {
        ReviewAttendanceRecords.Clear();
        if (!_session.IsAuthenticated || PayrollYear < 2000 || PayrollMonth is < 1 or > 12) return;
        try
        {
            var from = new DateTime(PayrollYear, PayrollMonth, 1);
            var to = from.AddMonths(1).AddDays(-1);
            var list = await _attendanceService.GetDailyAttendanceAsync(
                RequireCurrentUserId(_session), from, to, ReviewFilterEmployee?.EmployeeId);

            foreach (var rec in list) ReviewAttendanceRecords.Add(rec);

            ReviewPresentCount = list.Count(r => r.Status == AttendanceStatus.Present);
            ReviewHalfDayCount = list.Count(r => r.Status == AttendanceStatus.HalfDay);
            ReviewLeaveCount = list.Count(r => r.Status == AttendanceStatus.Leave);
            ReviewAbsentCount = list.Count(r => r.Status == AttendanceStatus.Absent);
            ReviewMissingCount = list.Count(r => r.IsMissingPunch);
            var scope = ReviewFilterEmployee is null ? "All Employees" : ReviewFilterEmployee.FullName;
            AttendanceReviewSummary = $"{from:MMMM yyyy} ({scope})  •  Total Daily Records: {list.Count}";
        }
        catch (Exception ex)
        {
            AttendanceReviewSummary = $"Could not load attendance: {ex.Message}";
        }
    }

    private async Task LoadRunDetailsAsync()
    {
        PayrollDetails.Clear();
        if (SelectedRun is null || !_session.IsAuthenticated) return;
        try
        {
            foreach (var d in await _payrollService.GetPayrollDetailsAsync(RequireCurrentUserId(_session), SelectedRun.PayrollRunId))
                PayrollDetails.Add(d);
        }
        catch { }
    }

    private async Task SaveSalaryAsync()
    {
        if (SelectedEmployee is null) { _notifications.ShowWarning("Select an employee first."); return; }
        await _payrollService.SaveSalaryAssignmentAsync(RequireCurrentUserId(_session), new SaveEmployeeSalaryRequestDto(
            SelectedEmployee.EmployeeId, "G1", new DateTime(IndiaTime.Today.Year, IndiaTime.Today.Month, 1),
            BasicSalary, HraAmount, Conveyance, Medical, Special, 0m,
            IsPfApplicable, IsEsiApplicable, IsPtApplicable,
            IsPtApplicable && !string.IsNullOrWhiteSpace(StateForPt) ? StateForPt.Trim() : null));
        _notifications.ShowSuccess($"Salary structure assigned to '{SelectedEmployee.FullName}' (PF: {(IsPfApplicable ? "Yes" : "No")}, ESI: {(IsEsiApplicable ? "Yes" : "No")}, PT: {(IsPtApplicable ? "Yes" : "No")}).");
        await InitializeAsync();
    }

    private async Task ProcessPayrollAsync()
    {
        var uid = RequireCurrentUserId(_session);
        var comp = (await _orgService.GetCompaniesAsync(uid)).FirstOrDefault();
        if (comp is null) { _notifications.ShowWarning("Create a Company first."); return; }

        var existingEmps = await _payrollService.GetExistingUnlockedPayrollEmployeesAsync(
            uid, comp.CompanyId, PayrollYear, PayrollMonth, ProcessFilterEmployee?.EmployeeId);

        var replaceExisting = false;
        if (existingEmps.Count > 0)
        {
            var empList = string.Join("\n• ", existingEmps.Take(10));
            if (existingEmps.Count > 10) empList += $"\n• ...and {existingEmps.Count - 10} more";

            var confirm = System.Windows.MessageBox.Show(
                $"Payroll for {PayrollYear}-{PayrollMonth:D2} is already processed (unlocked) for:\n\n• {empList}\n\nDo you want to delete the existing unlocked payroll record(s) and re-process?",
                "Payroll Already Processed — Delete & Re-process?",
                System.Windows.MessageBoxButton.YesNo,
                System.Windows.MessageBoxImage.Question);

            if (confirm != System.Windows.MessageBoxResult.Yes) return;
            replaceExisting = true;
        }

        var run = await _payrollService.ProcessMonthlyPayrollAsync(
            uid, comp.CompanyId, null, PayrollYear, PayrollMonth, ProcessFilterEmployee?.EmployeeId, replaceExisting);
        var targetLabel = ProcessFilterEmployee is null ? $"{run.TotalEmployees} employee(s)" : ProcessFilterEmployee.FullName;
        _notifications.ShowSuccess($"Processed payroll {run.Year}-{run.Month:D2} for {targetLabel}: Net Pay ₹{run.TotalNetPay:N2}.");
        await InitializeAsync();
        SelectedRun = PayrollRuns.FirstOrDefault(r => r.PayrollRunId == run.PayrollRunId);
    }

    private async Task EditPayrollDetailAsync(object? param)
    {
        if (param is not PayrollDetailDto detail) return;
        var dlg = new EditPayrollDetailDialog(detail) { Owner = System.Windows.Application.Current.MainWindow };
        if (dlg.ShowDialog() != true || dlg.Result is null) return;

        var updated = await _payrollService.UpdatePayrollDetailAsync(RequireCurrentUserId(_session), dlg.Result);
        _notifications.ShowSuccess($"Updated payroll for '{updated.EmployeeName}': Net ₹{updated.NetSalary:N2}.");
        await InitializeAsync();
    }

    private async Task GenerateSinglePayslipAsync(object? param)
    {
        if (param is not PayrollDetailDto detail) return;
        var ps = await _payslipService.GeneratePayslipForEmployeeAsync(RequireCurrentUserId(_session), detail.PayrollDetailId);
        _notifications.ShowSuccess($"Generated payslip '{ps.PayslipNumber}' for '{ps.EmployeeName}'.");
        await InitializeAsync();
        SelectedTabIndex = 3;
    }

    private async Task ApprovePayrollAsync(object? param)
    {
        var run = param as PayrollRunDto ?? SelectedRun;
        if (run is null) return;
        await _payrollService.ApprovePayrollAsync(RequireCurrentUserId(_session), run.PayrollRunId);
        _notifications.ShowSuccess("Payroll approved.");
        await InitializeAsync();
    }

    private async Task LockPayrollAsync(object? param)
    {
        var run = param as PayrollRunDto ?? SelectedRun;
        if (run is null) return;
        await _payrollService.LockPayrollAsync(RequireCurrentUserId(_session), run.PayrollRunId);
        _notifications.ShowSuccess("Payroll locked and loan EMIs recorded.");
        await InitializeAsync();
    }

    private async Task UnlockPayrollAsync(object? param)
    {
        var run = param as PayrollRunDto ?? SelectedRun;
        if (run is null) return;
        await _payrollService.ReopenPayrollAsync(RequireCurrentUserId(_session), run.PayrollRunId, "Unlocked by Admin for revision");
        _notifications.ShowSuccess($"Payroll {run.Year}-{run.Month:D2} unlocked (reopened).");
        await InitializeAsync();
    }

    private async Task GeneratePayslipsAsync(object? param)
    {
        var run = param as PayrollRunDto ?? SelectedRun;
        if (run is null) return;
        var list = await _payslipService.GeneratePayslipsForRunAsync(RequireCurrentUserId(_session), run.PayrollRunId);
        _notifications.ShowSuccess($"Generated {list.Count} payslip(s). Opening Payslips tab...");
        await InitializeAsync();
        SelectedTabIndex = 3;
    }

    private async Task ReloadPayslipsAsync()
    {
        if (!_session.IsAuthenticated) return;
        Payslips.Clear();
        foreach (var p in await _payslipService.GetPayslipsAsync(RequireCurrentUserId(_session), year: PayslipFilterYear))
            Payslips.Add(p);
        OnPropertyChanged(nameof(PayslipsCountLabel));
    }

    private async Task ViewPayslipAsync(object? param)
    {
        if (param is not PayslipDto ps) return;
        var detail = await _payslipService.GetPayslipDetailAsync(RequireCurrentUserId(_session), ps.PayslipId);
        var dlg = new PayslipViewerDialog(detail) { Owner = System.Windows.Application.Current.MainWindow };
        if (dlg.ShowDialog() == true && dlg.DownloadPdfRequested)
        {
            await DownloadPayslipPdfAsync(ps);
        }
    }

    private async Task DownloadPayslipPdfAsync(object? param)
    {
        if (param is not PayslipDto ps) return;
        var dlg = new SaveFileDialog { Filter = "PDF Document (*.pdf)|*.pdf", FileName = $"{ps.PayslipNumber}.pdf" };
        if (dlg.ShowDialog() != true) return;
        await _payslipService.ExportPayslipPdfAsync(RequireCurrentUserId(_session), ps.PayslipId, dlg.FileName);
        _notifications.ShowSuccess($"Payslip PDF exported to {System.IO.Path.GetFileName(dlg.FileName)}.");
    }

    private async Task DeletePayslipAsync(object? param)
    {
        if (param is not PayslipDto ps) return;
        if (string.IsNullOrWhiteSpace(PayslipDeleteRemark) || PayslipDeleteRemark.Trim().Length < 3)
        {
            _notifications.ShowWarning("Please enter a deletion remark (at least 3 characters) above before deleting a payslip.");
            return;
        }

        var confirm = System.Windows.MessageBox.Show(
            $"Delete payslip '{ps.PayslipNumber}' for '{ps.EmployeeName}' ({ps.Year}-{ps.Month:D2})?\n\nRemark: {PayslipDeleteRemark.Trim()}\n\nThis action will be recorded in the Audit Log.",
            "Confirm Payslip Deletion",
            System.Windows.MessageBoxButton.YesNo,
            System.Windows.MessageBoxImage.Warning);

        if (confirm != System.Windows.MessageBoxResult.Yes) return;

        await _payslipService.DeletePayslipAsync(RequireCurrentUserId(_session), ps.PayslipId, PayslipDeleteRemark.Trim());
        PayslipDeleteRemark = string.Empty;
        _notifications.ShowSuccess($"Payslip '{ps.PayslipNumber}' deleted and logged in Audit Logs.");
        await InitializeAsync();
    }

    private async Task CreateLoanAsync()
    {
        if (SelectedEmployee is null) return;
        await _loanService.CreateLoanAsync(RequireCurrentUserId(_session),
            new CreateLoanRequestDto(SelectedEmployee.EmployeeId, LoanType.PersonalLoan, LoanAmount, LoanInterest, LoanTenure, "Employee loan"));
        _notifications.ShowSuccess("Loan application created.");
        await InitializeAsync();
    }

    private async Task DisburseLoanAsync(object? param)
    {
        if (param is not EmployeeLoanDto loan) return;
        await _loanService.ApproveAndDisburseLoanAsync(RequireCurrentUserId(_session), loan.LoanId);
        _notifications.ShowSuccess("Loan approved and disbursed.");
        await InitializeAsync();
    }

    private void ResetStatutoryEditor()
    {
        SelectedStatutoryConfig = null;
        _statConfigId = Guid.Empty;
        StatConfigType = "EPF";
        StatStateCode = "ALL";
        StatVersionLabel = string.Empty;
        StatEffectiveFrom = new DateTime(IndiaTime.Today.Year, 4, 1);
        StatEmpPercent = 0m;
        StatErPercent = 0m;
        StatWageCeiling = 0m;
        StatSlabsJson = "[]";
        StatNotes = string.Empty;
        StatIsActive = true;
    }

    private async Task SaveStatutoryConfigAsync()
    {
        if (string.IsNullOrWhiteSpace(StatConfigType) || string.IsNullOrWhiteSpace(StatVersionLabel))
        {
            _notifications.ShowWarning("Statutory Type and Version Label are required.");
            return;
        }

        var saved = await _payrollService.SaveStatutoryConfigAsync(RequireCurrentUserId(_session), new StatutoryConfigDto(
            _statConfigId, StatConfigType, StatStateCode, StatVersionLabel, StatEffectiveFrom, null,
            StatEmpPercent, StatErPercent, StatWageCeiling, StatSlabsJson, StatNotes, StatIsActive));
        _notifications.ShowSuccess($"Saved statutory configuration '{saved.ConfigType} ({saved.VersionLabel})'.");
        await InitializeAsync();
    }

    private void OnErr(Exception ex) { ErrorMessage = ex.Message; _notifications.ShowError(ex.Message); IsBusy = false; }
}
