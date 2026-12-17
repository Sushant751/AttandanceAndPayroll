using System.Collections.ObjectModel;
using System.Windows.Input;
using AttendancePayroll.Application.DTOs;
using AttendancePayroll.Application.Interfaces;
using AttendancePayroll.Desktop.Services;
using AttendancePayroll.Domain.Constants;
using AttendancePayroll.Domain.Enums;

namespace AttendancePayroll.Desktop.ViewModels.Enterprise;

public sealed class BiometricAttendanceViewModel : BaseViewModel
{
    private readonly IBiometricService _biometricService;
    private readonly IAttendanceService _attendanceService;
    private readonly IOvertimeService _overtimeService;
    private readonly IOrganizationService _orgService;
    private readonly IEmployeeService _empService;
    private readonly ISessionContext _session;
    private readonly NotificationService _notifications;

    // Biometric device form
    private string _deviceName = string.Empty;
    private string _manufacturer = "ZKTeco";
    private string _model = "K40";
    private string _serialNumber = string.Empty;
    private string _ipAddress = "192.168.1.201";
    private int _port = 4370;
    private BranchDto? _selectedBranch;

    // Attendance / Punch form
    private EmployeeListItemDto? _selectedEmployee;
    private DateTime _fromDate = IndiaTime.Today.AddDays(-7);
    private DateTime _toDate = IndiaTime.Today;
    private DateTime _manualPunchDate = IndiaTime.Today;
    private string _manualPunchTime = "09:00";

    public BiometricAttendanceViewModel(
        IBiometricService biometricService,
        IAttendanceService attendanceService,
        IOvertimeService overtimeService,
        IOrganizationService orgService,
        IEmployeeService empService,
        ISessionContext session,
        NotificationService notifications)
    {
        _biometricService = biometricService;
        _attendanceService = attendanceService;
        _overtimeService = overtimeService;
        _orgService = orgService;
        _empService = empService;
        _session = session;
        _notifications = notifications;

        RefreshCommand = new AsyncRelayCommand(InitializeAsync, () => !IsBusy, OnErr);
        AddDeviceCommand = new AuthorizedAsyncRelayCommand(_session, PermissionCodes.BiometricAdd, AddDeviceAsync, onError: OnErr);
        TestDeviceCommand = new AuthorizedAsyncRelayCommand(_session, PermissionCodes.BiometricSync, TestDeviceAsync, onError: OnErr);
        SyncDeviceCommand = new AuthorizedAsyncRelayCommand(_session, PermissionCodes.BiometricSync, SyncDeviceAsync, onError: OnErr);
        RecordPunchCommand = new AuthorizedAsyncRelayCommand(_session, PermissionCodes.AttendanceAdd, RecordPunchAsync, onError: OnErr);
        ProcessRangeCommand = new AuthorizedAsyncRelayCommand(_session, PermissionCodes.AttendanceEdit, ProcessRangeAsync, onError: OnErr);
        ApproveOvertimeCommand = new AuthorizedAsyncRelayCommand(_session, PermissionCodes.OvertimeApprove, p => ReviewOtAsync(p, true), onError: OnErr);
        RejectOvertimeCommand = new AuthorizedAsyncRelayCommand(_session, PermissionCodes.OvertimeApprove, p => ReviewOtAsync(p, false), onError: OnErr);
    }

    public ObservableCollection<BiometricDeviceDto> Devices { get; } = new();
    public ObservableCollection<BiometricSyncResultDto> SyncLogs { get; } = new();
    public ObservableCollection<AttendanceRecordDto> AttendanceRecords { get; } = new();
    public ObservableCollection<OvertimeRecordDto> OvertimeRecords { get; } = new();
    public ObservableCollection<BranchDto> Branches { get; } = new();
    public ObservableCollection<EmployeeListItemDto> Employees { get; } = new();
    public IReadOnlyList<string> Manufacturers { get; } = ["ZKTeco", "Hikvision", "Simulated"];

    public string DeviceName { get => _deviceName; set => SetProperty(ref _deviceName, value); }
    public string Manufacturer { get => _manufacturer; set => SetProperty(ref _manufacturer, value); }
    public string Model { get => _model; set => SetProperty(ref _model, value); }
    public string SerialNumber { get => _serialNumber; set => SetProperty(ref _serialNumber, value); }
    public string IpAddress { get => _ipAddress; set => SetProperty(ref _ipAddress, value); }
    public int Port { get => _port; set => SetProperty(ref _port, value); }
    public BranchDto? SelectedBranch { get => _selectedBranch; set => SetProperty(ref _selectedBranch, value); }

    public EmployeeListItemDto? SelectedEmployee { get => _selectedEmployee; set => SetProperty(ref _selectedEmployee, value); }
    public DateTime FromDate { get => _fromDate; set => SetProperty(ref _fromDate, value); }
    public DateTime ToDate { get => _toDate; set => SetProperty(ref _toDate, value); }
    public DateTime ManualPunchDate { get => _manualPunchDate; set => SetProperty(ref _manualPunchDate, value); }
    public string ManualPunchTime { get => _manualPunchTime; set => SetProperty(ref _manualPunchTime, value); }

    private int _selectedTabIndex;
    public int SelectedTabIndex { get => _selectedTabIndex; set => SetProperty(ref _selectedTabIndex, value); }
    public bool CanViewBiometric => HasPerm(PermissionCodes.BiometricView);
    public bool CanManageAttendance => HasPerm(PermissionCodes.AttendanceAdd) || HasPerm(PermissionCodes.AttendanceEdit);
    public bool CanViewOvertime => HasPerm(PermissionCodes.OvertimeView);
    private bool HasPerm(string code) => _session.CurrentUser is { } u && (u.IsDeveloperAdmin || u.Permissions.Contains(code));

    public ICommand RefreshCommand { get; }
    public ICommand AddDeviceCommand { get; }
    public ICommand TestDeviceCommand { get; }
    public ICommand SyncDeviceCommand { get; }
    public ICommand RecordPunchCommand { get; }
    public ICommand ProcessRangeCommand { get; }
    public ICommand ApproveOvertimeCommand { get; }
    public ICommand RejectOvertimeCommand { get; }

    public override async Task InitializeAsync()
    {
        if (!_session.IsAuthenticated) return;
        IsBusy = true;
        try
        {
            var uid = RequireCurrentUserId(_session);
            OnPropertyChanged(nameof(CanViewBiometric));
            OnPropertyChanged(nameof(CanManageAttendance));
            OnPropertyChanged(nameof(CanViewOvertime));
            SelectedTabIndex = CanViewBiometric ? 0 : 1;

            Branches.Clear(); try { foreach (var b in await _orgService.GetBranchesAsync(uid)) Branches.Add(b); } catch { }
            Employees.Clear(); try { foreach (var e in (await _empService.GetEmployeesAsync(uid, pageSize: 200)).Items) Employees.Add(e); } catch { }
            SelectedBranch ??= Branches.FirstOrDefault();
            SelectedEmployee ??= Employees.FirstOrDefault();

            Devices.Clear();
            try { foreach (var d in await _biometricService.GetDevicesAsync(uid)) Devices.Add(d); } catch { }
            SyncLogs.Clear();
            try { foreach (var s in await _biometricService.GetSyncLogsAsync(uid)) SyncLogs.Add(s); } catch { }

            if (ToDate < IndiaTime.Today) ToDate = IndiaTime.Today;
            AttendanceRecords.Clear();
            try { foreach (var r in await _attendanceService.GetDailyAttendanceAsync(uid, FromDate, ToDate)) AttendanceRecords.Add(r); } catch { }

            OvertimeRecords.Clear();
            try { foreach (var o in await _overtimeService.GetOvertimeRecordsAsync(uid, FromDate, ToDate)) OvertimeRecords.Add(o); } catch { }
        }
        catch (Exception ex) { OnErr(ex); }
        finally { IsBusy = false; }
    }

    private async Task AddDeviceAsync()
    {
        if (SelectedBranch is null) { _notifications.ShowWarning("Create a Branch in Organization first."); return; }
        var connType = Manufacturer == "Simulated" ? BiometricConnectionType.Simulated : BiometricConnectionType.LanTcpIp;
        await _biometricService.SaveDeviceAsync(RequireCurrentUserId(_session), new SaveBiometricDeviceRequestDto(
            null, DeviceName, Manufacturer, Model, SerialNumber, IpAddress, Port, connType, null, SelectedBranch.BranchId, "Main Entrance", 5, true));
        DeviceName = SerialNumber = string.Empty;
        _notifications.ShowSuccess("Biometric device registered.");
        await InitializeAsync();
    }

    private async Task TestDeviceAsync(object? param)
    {
        if (param is not BiometricDeviceDto dev) return;
        var (ok, _, msg) = await _biometricService.TestConnectionAsync(RequireCurrentUserId(_session), dev.DeviceId);
        if (ok) _notifications.ShowSuccess(msg); else _notifications.ShowWarning(msg);
        await InitializeAsync();
    }

    private async Task SyncDeviceAsync(object? param)
    {
        if (param is not BiometricDeviceDto dev) return;
        var res = await _biometricService.SyncDeviceAsync(RequireCurrentUserId(_session), dev.DeviceId);
        if (res.Succeeded)
            _notifications.ShowSuccess($"Synced '{res.DeviceName}': {res.EventsProcessed} processed, {res.DuplicatesSkipped} duplicates skipped.");
        else
            _notifications.ShowError(res.ErrorMessage ?? "Sync failed.");
        await InitializeAsync();
    }

    private async Task RecordPunchAsync()
    {
        if (SelectedEmployee is null || !TimeSpan.TryParse(ManualPunchTime, out var t))
        { _notifications.ShowWarning("Select an employee and enter HH:mm time (IST)."); return; }

        var punchIst = ManualPunchDate.Date.Add(t);
        var punchUtc = IndiaTime.ToUtc(punchIst);
        await _attendanceService.RecordManualPunchAsync(RequireCurrentUserId(_session),
            new ManualPunchRequestDto(SelectedEmployee.EmployeeId, punchUtc, null, "Manual UI entry"));
        _notifications.ShowSuccess($"Punch recorded for '{SelectedEmployee.FullName}' at {punchIst:dd-MM-yyyy hh:mm tt} IST.");
        await InitializeAsync();
    }

    private async Task ProcessRangeAsync()
    {
        var count = await _attendanceService.ProcessDateRangeAsync(RequireCurrentUserId(_session), FromDate, ToDate);
        _notifications.ShowSuccess($"Calculated {count} daily attendance record(s).");
        await InitializeAsync();
    }

    private async Task ReviewOtAsync(object? param, bool approve)
    {
        if (param is not OvertimeRecordDto ot) return;
        await _overtimeService.ReviewOvertimeAsync(RequireCurrentUserId(_session), ot.OvertimeId, approve, approve ? "Approved" : "Rejected");
        _notifications.ShowSuccess($"Overtime {(approve ? "approved" : "rejected")}.");
        await InitializeAsync();
    }

    private void OnErr(Exception ex) { ErrorMessage = ex.Message; _notifications.ShowError(ex.Message); IsBusy = false; }
}
