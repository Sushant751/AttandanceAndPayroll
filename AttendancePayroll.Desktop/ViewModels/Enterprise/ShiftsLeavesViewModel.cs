using System.Collections.ObjectModel;
using System.Windows.Input;
using AttendancePayroll.Application.DTOs;
using AttendancePayroll.Application.Interfaces;
using AttendancePayroll.Desktop.Services;
using AttendancePayroll.Domain.Constants;
using AttendancePayroll.Domain.Enums;

namespace AttendancePayroll.Desktop.ViewModels.Enterprise;

public sealed class ShiftsLeavesViewModel : BaseViewModel
{
    private readonly IShiftService _shiftService;
    private readonly IHolidayLeaveService _leaveService;
    private readonly IOrganizationService _orgService;
    private readonly IEmployeeService _empService;
    private readonly ISessionContext _session;
    private readonly NotificationService _notifications;

    private string _shiftName = "General Shift";
    private string _shiftCode = "GEN";
    private ShiftType _shiftType = ShiftType.General;
    private string _startTimeText = "09:00";
    private string _endTimeText = "18:00";
    private bool _isOvernight;
    private int _graceMinutes = 15;
    private string _weeklyOffDays = "Sunday";

    private ShiftDefinitionDto? _selectedShift;
    private EmployeeListItemDto? _selectedEmployee;
    private LeaveTypeDto? _selectedLeaveType;
    private DateTime _leaveFrom = DateTime.Today;
    private DateTime _leaveTo = DateTime.Today;
    private string _leaveReason = string.Empty;
    private decimal _allocateDays = 12;

    private string _holidayName = string.Empty;
    private DateTime _holidayDate = DateTime.Today;
    private HolidayCalendarDto? _selectedCalendar;

    public ShiftsLeavesViewModel(
        IShiftService shiftService,
        IHolidayLeaveService leaveService,
        IOrganizationService orgService,
        IEmployeeService empService,
        ISessionContext session,
        NotificationService notifications)
    {
        _shiftService = shiftService;
        _leaveService = leaveService;
        _orgService = orgService;
        _empService = empService;
        _session = session;
        _notifications = notifications;

        RefreshCommand = new AsyncRelayCommand(InitializeAsync, () => !IsBusy, OnErr);
        SaveShiftCommand = new AuthorizedAsyncRelayCommand(_session, PermissionCodes.ShiftAdd, SaveShiftAsync, onError: OnErr);
        AssignShiftCommand = new AuthorizedAsyncRelayCommand(_session, PermissionCodes.ShiftAssign, AssignShiftAsync, onError: OnErr);
        AllocateLeaveCommand = new AuthorizedAsyncRelayCommand(_session, PermissionCodes.LeaveEdit, AllocateLeaveAsync, onError: OnErr);
        ApplyLeaveCommand = new AuthorizedAsyncRelayCommand(_session, PermissionCodes.LeaveAdd, ApplyLeaveAsync, onError: OnErr);
        ApproveLeaveCommand = new AuthorizedAsyncRelayCommand(_session, PermissionCodes.LeaveApprove, p => ReviewLeaveAsync(p, true), onError: OnErr);
        RejectLeaveCommand = new AuthorizedAsyncRelayCommand(_session, PermissionCodes.LeaveApprove, p => ReviewLeaveAsync(p, false), onError: OnErr);
        AddHolidayCommand = new AuthorizedAsyncRelayCommand(_session, PermissionCodes.HolidayManage, AddHolidayAsync, onError: OnErr);
    }

    public ObservableCollection<ShiftDefinitionDto> Shifts { get; } = new();
    public ObservableCollection<ShiftAssignmentDto> Assignments { get; } = new();
    public ObservableCollection<EmployeeListItemDto> Employees { get; } = new();
    public ObservableCollection<LeaveTypeDto> LeaveTypes { get; } = new();
    public ObservableCollection<LeaveBalanceDto> LeaveBalances { get; } = new();
    public ObservableCollection<LeaveApplicationDto> LeaveApplications { get; } = new();
    public ObservableCollection<HolidayCalendarDto> Calendars { get; } = new();
    public ObservableCollection<HolidayDto> Holidays { get; } = new();
    public IReadOnlyList<ShiftType> ShiftTypes { get; } = Enum.GetValues<ShiftType>();

    public string ShiftName { get => _shiftName; set => SetProperty(ref _shiftName, value); }
    public string ShiftCode { get => _shiftCode; set => SetProperty(ref _shiftCode, value); }
    public ShiftType ShiftType { get => _shiftType; set => SetProperty(ref _shiftType, value); }
    public string StartTimeText { get => _startTimeText; set => SetProperty(ref _startTimeText, value); }
    public string EndTimeText { get => _endTimeText; set => SetProperty(ref _endTimeText, value); }
    public bool IsOvernight { get => _isOvernight; set => SetProperty(ref _isOvernight, value); }
    public int GraceMinutes { get => _graceMinutes; set => SetProperty(ref _graceMinutes, value); }
    public string WeeklyOffDays { get => _weeklyOffDays; set => SetProperty(ref _weeklyOffDays, value); }

    public ShiftDefinitionDto? SelectedShift { get => _selectedShift; set => SetProperty(ref _selectedShift, value); }
    public EmployeeListItemDto? SelectedEmployee { get => _selectedEmployee; set => SetProperty(ref _selectedEmployee, value); }
    public LeaveTypeDto? SelectedLeaveType { get => _selectedLeaveType; set => SetProperty(ref _selectedLeaveType, value); }
    public DateTime LeaveFrom { get => _leaveFrom; set => SetProperty(ref _leaveFrom, value); }
    public DateTime LeaveTo { get => _leaveTo; set => SetProperty(ref _leaveTo, value); }
    public string LeaveReason { get => _leaveReason; set => SetProperty(ref _leaveReason, value); }
    public decimal AllocateDays { get => _allocateDays; set => SetProperty(ref _allocateDays, value); }
    public string HolidayName { get => _holidayName; set => SetProperty(ref _holidayName, value); }
    public DateTime HolidayDate { get => _holidayDate; set => SetProperty(ref _holidayDate, value); }
    public HolidayCalendarDto? SelectedCalendar { get => _selectedCalendar; set => SetProperty(ref _selectedCalendar, value); }

    private int _selectedTabIndex;
    public int SelectedTabIndex { get => _selectedTabIndex; set => SetProperty(ref _selectedTabIndex, value); }
    public bool CanViewShifts => HasPerm(PermissionCodes.ShiftView);
    public bool CanManageLeaves => HasPerm(PermissionCodes.LeaveApprove) || HasPerm(PermissionCodes.LeaveEdit);
    public bool CanViewHolidays => HasPerm(PermissionCodes.HolidayView);
    private bool HasPerm(string code) => _session.CurrentUser is { } u && (u.IsDeveloperAdmin || u.Permissions.Contains(code));

    public ICommand RefreshCommand { get; }
    public ICommand SaveShiftCommand { get; }
    public ICommand AssignShiftCommand { get; }
    public ICommand AllocateLeaveCommand { get; }
    public ICommand ApplyLeaveCommand { get; }
    public ICommand ApproveLeaveCommand { get; }
    public ICommand RejectLeaveCommand { get; }
    public ICommand AddHolidayCommand { get; }

    public override async Task InitializeAsync()
    {
        if (!_session.IsAuthenticated) return;
        IsBusy = true;
        try
        {
            var uid = RequireCurrentUserId(_session);
            OnPropertyChanged(nameof(CanViewShifts));
            OnPropertyChanged(nameof(CanManageLeaves));
            OnPropertyChanged(nameof(CanViewHolidays));
            SelectedTabIndex = CanViewShifts ? 0 : 1;

            Shifts.Clear();
            if (CanViewShifts) { try { foreach (var s in await _shiftService.GetShiftsAsync(uid)) Shifts.Add(s); } catch { } }
            Assignments.Clear();
            if (CanViewShifts) { try { foreach (var a in await _shiftService.GetAssignmentsAsync(uid)) Assignments.Add(a); } catch { } }

            Employees.Clear();
            try
            {
                var allEmps = (await _empService.GetEmployeesAsync(uid, pageSize: 200)).Items;
                foreach (var e in allEmps)
                {
                    if (CanManageLeaves || e.LinkedUserId == uid)
                        Employees.Add(e);
                }
            }
            catch { }

            LeaveTypes.Clear(); try { foreach (var lt in await _leaveService.GetLeaveTypesAsync(uid)) LeaveTypes.Add(lt); } catch { }
            LeaveBalances.Clear(); try { foreach (var b in await _leaveService.GetLeaveBalancesAsync(uid, year: DateTime.Today.Year)) LeaveBalances.Add(b); } catch { }
            LeaveApplications.Clear(); try { foreach (var a in await _leaveService.GetLeaveApplicationsAsync(uid)) LeaveApplications.Add(a); } catch { }
            Calendars.Clear();
            if (CanViewHolidays) { try { foreach (var c in await _leaveService.GetCalendarsAsync(uid)) Calendars.Add(c); } catch { } }

            SelectedShift ??= Shifts.FirstOrDefault();
            SelectedEmployee = Employees.FirstOrDefault(e => e.LinkedUserId == uid) ?? Employees.FirstOrDefault();
            SelectedLeaveType ??= LeaveTypes.FirstOrDefault();
            SelectedCalendar ??= Calendars.FirstOrDefault();

            Holidays.Clear();
            if (CanViewHolidays && SelectedCalendar is not null)
                try { foreach (var h in await _leaveService.GetHolidaysAsync(uid, SelectedCalendar.HolidayCalendarId)) Holidays.Add(h); } catch { }
        }
        catch (Exception ex) { OnErr(ex); }
        finally { IsBusy = false; }
    }

    private async Task SaveShiftAsync()
    {
        var uid = RequireCurrentUserId(_session);
        var comp = (await _orgService.GetCompaniesAsync(uid)).FirstOrDefault();
        if (comp is null) { _notifications.ShowWarning("Create a Company in Organization first."); return; }

        if (!TimeSpan.TryParse(StartTimeText, out var start) || !TimeSpan.TryParse(EndTimeText, out var end))
        { _notifications.ShowWarning("Use HH:mm format for Start/End times."); return; }

        await _shiftService.SaveShiftAsync(uid, new SaveShiftRequestDto(
            null, comp.CompanyId, ShiftName, ShiftCode, ShiftType, start, end, null, null,
            8.0m, 4.0m, GraceMinutes, GraceMinutes, 15, IsOvernight, true, 30, WeeklyOffDays, true));

        _notifications.ShowSuccess($"Shift '{ShiftName}' saved.");
        await InitializeAsync();
    }

    private async Task AssignShiftAsync()
    {
        if (SelectedShift is null || SelectedEmployee is null) { _notifications.ShowWarning("Select both a shift and an employee."); return; }
        await _shiftService.AssignShiftAsync(RequireCurrentUserId(_session),
            new AssignShiftRequestDto(SelectedShift.ShiftId, SelectedEmployee.EmployeeId, null, null, DateTime.Today, null, "Assigned via UI"));
        _notifications.ShowSuccess($"Assigned '{SelectedShift.ShiftName}' to '{SelectedEmployee.FullName}'.");
        await InitializeAsync();
    }

    private async Task AllocateLeaveAsync()
    {
        if (SelectedEmployee is null || SelectedLeaveType is null) return;
        await _leaveService.AllocateLeaveBalanceAsync(RequireCurrentUserId(_session),
            SelectedEmployee.EmployeeId, SelectedLeaveType.LeaveTypeId, DateTime.Today.Year, AllocateDays, "Annual allocation");
        _notifications.ShowSuccess($"Allocated {AllocateDays} {SelectedLeaveType.Code} day(s) to '{SelectedEmployee.FullName}'.");
        await InitializeAsync();
    }

    private async Task ApplyLeaveAsync()
    {
        if (SelectedEmployee is null || SelectedLeaveType is null) return;
        await _leaveService.ApplyLeaveAsync(RequireCurrentUserId(_session),
            new ApplyLeaveRequestDto(SelectedEmployee.EmployeeId, SelectedLeaveType.LeaveTypeId, LeaveFrom, LeaveTo, false, LeaveReason));
        LeaveReason = string.Empty;
        _notifications.ShowSuccess("Leave application submitted.");
        await InitializeAsync();
    }

    private async Task ReviewLeaveAsync(object? param, bool approve)
    {
        if (param is not LeaveApplicationDto app) return;
        await _leaveService.ReviewLeaveAsync(RequireCurrentUserId(_session), app.LeaveApplicationId, approve, approve ? "Approved" : "Rejected");
        _notifications.ShowSuccess($"Leave application {(approve ? "approved" : "rejected")}.");
        await InitializeAsync();
    }

    private async Task AddHolidayAsync()
    {
        var uid = RequireCurrentUserId(_session);
        if (SelectedCalendar is null)
        {
            var comp = (await _orgService.GetCompaniesAsync(uid)).FirstOrDefault();
            if (comp is null) { _notifications.ShowWarning("Create a Company first."); return; }
            SelectedCalendar = await _leaveService.CreateCalendarAsync(uid, comp.CompanyId, null, $"Company Holidays {DateTime.Today.Year}", DateTime.Today.Year, "Sunday");
        }
        await _leaveService.AddHolidayAsync(uid, SelectedCalendar.HolidayCalendarId, HolidayName, HolidayDate, HolidayType.Company, false, null);
        HolidayName = string.Empty;
        _notifications.ShowSuccess("Holiday added.");
        await InitializeAsync();
    }

    private void OnErr(Exception ex) { ErrorMessage = ex.Message; _notifications.ShowError(ex.Message); IsBusy = false; }
}
