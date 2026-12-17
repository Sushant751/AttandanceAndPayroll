using System.Collections.ObjectModel;
using System.Windows.Input;
using AttendancePayroll.Application.DTOs;
using AttendancePayroll.Application.Interfaces;
using AttendancePayroll.Desktop.Services;
using AttendancePayroll.Domain.Constants;
using Microsoft.Win32;

namespace AttendancePayroll.Desktop.ViewModels.Enterprise;

public sealed class ReportsOperationsViewModel : BaseViewModel
{
    private readonly IReportingService _reportingService;
    private readonly IAttendanceService _attendanceService;
    private readonly IPayrollService _payrollService;
    private readonly IBiometricService _biometricService;
    private readonly INotificationService _notificationService;
    private readonly IBackupRestoreService _backupService;
    private readonly ISessionContext _session;
    private readonly NotificationService _toasts;
    private readonly DialogService _dialogs;

    private string _selectedReport = "Monthly Payroll Register";
    private int _reportYear = DateTime.Today.Year;
    private int _reportMonth = DateTime.Today.Month;
    private string _reportPreviewSummary = "Select a report and click Export Excel or Export PDF.";

    public ReportsOperationsViewModel(
        IReportingService reportingService,
        IAttendanceService attendanceService,
        IPayrollService payrollService,
        IBiometricService biometricService,
        INotificationService notificationService,
        IBackupRestoreService backupService,
        ISessionContext session,
        NotificationService toasts,
        DialogService dialogs)
    {
        _reportingService = reportingService;
        _attendanceService = attendanceService;
        _payrollService = payrollService;
        _biometricService = biometricService;
        _notificationService = notificationService;
        _backupService = backupService;
        _session = session;
        _toasts = toasts;
        _dialogs = dialogs;

        RefreshCommand = new AsyncRelayCommand(InitializeAsync, () => !IsBusy, OnErr);
        ExportExcelCommand = new AuthorizedAsyncRelayCommand(_session, PermissionCodes.ReportExport, () => ExportReportAsync(true), onError: OnErr);
        ExportPdfCommand = new AuthorizedAsyncRelayCommand(_session, PermissionCodes.ReportExport, () => ExportReportAsync(false), onError: OnErr);
        MarkAllReadCommand = new AsyncRelayCommand(MarkAllReadAsync, () => !IsBusy, OnErr);
        CreateBackupCommand = new AuthorizedAsyncRelayCommand(_session, PermissionCodes.BackupCreate, CreateBackupAsync, onError: OnErr);
        RestoreBackupCommand = new AuthorizedAsyncRelayCommand(_session, PermissionCodes.BackupRestore, RestoreBackupAsync, onError: OnErr);
    }

    public IReadOnlyList<string> ReportTypes { get; } =
    [
        "Monthly Payroll Register",
        "India Statutory Register (EPF / ESI / PT / TDS)",
        "Daily Attendance Report",
        "Biometric Sync & Errors Report"
    ];

    public ObservableCollection<NotificationDto> Notifications { get; } = new();
    public ObservableCollection<BackupHistoryDto> Backups { get; } = new();

    public string SelectedReport { get => _selectedReport; set => SetProperty(ref _selectedReport, value); }
    public int ReportYear { get => _reportYear; set => SetProperty(ref _reportYear, value); }
    public int ReportMonth { get => _reportMonth; set => SetProperty(ref _reportMonth, value); }
    public string ReportPreviewSummary { get => _reportPreviewSummary; private set => SetProperty(ref _reportPreviewSummary, value); }

    private int _selectedTabIndex;
    public int SelectedTabIndex { get => _selectedTabIndex; set => SetProperty(ref _selectedTabIndex, value); }
    public bool CanViewReports => HasPerm(PermissionCodes.ReportView);
    public bool CanViewBackup => HasPerm(PermissionCodes.BackupCreate) || HasPerm(PermissionCodes.SystemBackup);
    private bool HasPerm(string code) => _session.CurrentUser is { } u && (u.IsDeveloperAdmin || u.Permissions.Contains(code));

    public ICommand RefreshCommand { get; }
    public ICommand ExportExcelCommand { get; }
    public ICommand ExportPdfCommand { get; }
    public ICommand MarkAllReadCommand { get; }
    public ICommand CreateBackupCommand { get; }
    public ICommand RestoreBackupCommand { get; }

    public override async Task InitializeAsync()
    {
        if (!_session.IsAuthenticated) return;
        IsBusy = true;
        try
        {
            var uid = RequireCurrentUserId(_session);
            OnPropertyChanged(nameof(CanViewReports));
            OnPropertyChanged(nameof(CanViewBackup));
            SelectedTabIndex = CanViewReports ? 0 : 1;
            Notifications.Clear();
            try { foreach (var n in await _notificationService.GetNotificationsAsync(uid)) Notifications.Add(n); } catch { }

            Backups.Clear();
            try { foreach (var b in await _backupService.GetBackupHistoryAsync(uid)) Backups.Add(b); } catch { }
        }
        catch (Exception ex) { OnErr(ex); }
        finally { IsBusy = false; }
    }

    private async Task ExportReportAsync(bool asExcel)
    {
        var uid = RequireCurrentUserId(_session);
        var (headers, rows) = await BuildReportDataAsync(uid);

        var ext = asExcel ? "xlsx" : "pdf";
        var filter = asExcel ? "Excel Workbook (*.xlsx)|*.xlsx" : "PDF Document (*.pdf)|*.pdf";
        var dlg = new SaveFileDialog { Filter = filter, FileName = $"{SelectedReport.Replace(" ", "_").Replace("/", "-")}_{ReportYear}{ReportMonth:D2}.{ext}" };
        if (dlg.ShowDialog() != true) return;

        if (asExcel)
            await _reportingService.ExportTableToExcelAsync(uid, SelectedReport, headers, rows, dlg.FileName);
        else
            await _reportingService.ExportTableToPdfAsync(uid, SelectedReport, $"Period: {ReportYear}-{ReportMonth:D2}", headers, rows, dlg.FileName);

        ReportPreviewSummary = $"Exported {rows.Count} row(s) to {System.IO.Path.GetFileName(dlg.FileName)}.";
        _toasts.ShowSuccess(ReportPreviewSummary);
    }

    private async Task<(IReadOnlyList<string> Headers, IReadOnlyList<string[]> Rows)> BuildReportDataAsync(Guid uid)
    {
        if (SelectedReport.StartsWith("Monthly Payroll") || SelectedReport.StartsWith("India Statutory"))
        {
            var runs = await _payrollService.GetPayrollRunsAsync(uid, ReportYear);
            var run = runs.FirstOrDefault(r => r.Month == ReportMonth);
            if (run is null) return (["Message"], [["No payroll run found for selected period."]]);

            var details = await _payrollService.GetPayrollDetailsAsync(uid, run.PayrollRunId);
            if (SelectedReport.StartsWith("India Statutory"))
            {
                return (
                    ["Code", "Employee", "Gross", "PF(Emp)", "PF(Er)", "ESI(Emp)", "ESI(Er)", "PT", "TDS"],
                    details.Select(d => new[] { d.EmployeeCode, d.EmployeeName, $"{d.GrossEarnings:N2}", $"{d.PfEmployee:N2}", $"{d.PfEmployer:N2}", $"{d.EsiEmployee:N2}", $"{d.EsiEmployer:N2}", $"{d.ProfessionalTax:N2}", $"{d.TdsAmount:N2}" }).ToList()
                );
            }

            return (
                ["Code", "Employee", "Dept", "PayDays", "Gross", "Deductions", "NetSalary"],
                details.Select(d => new[] { d.EmployeeCode, d.EmployeeName, d.DepartmentName, $"{d.PayableDays:0.##}", $"{d.GrossEarnings:N2}", $"{d.TotalDeductions:N2}", $"{d.NetSalary:N2}" }).ToList()
            );
        }

        if (SelectedReport.StartsWith("Daily Attendance"))
        {
            var start = new DateTime(ReportYear, ReportMonth, 1);
            var end = start.AddMonths(1).AddDays(-1);
            var recs = await _attendanceService.GetDailyAttendanceAsync(uid, start, end);
            return (
                ["Date", "Code", "Employee", "Shift", "WorkedHrs", "LateMin", "OT", "Status"],
                recs.Select(r => new[] { r.AttendanceDate.ToString("yyyy-MM-dd"), r.EmployeeCode, r.EmployeeName, r.ShiftName, $"{r.NetWorkedHours:0.##}", r.LateMinutes.ToString(), $"{r.OvertimeHours:0.##}", r.Status.ToString() }).ToList()
            );
        }

        var logs = await _biometricService.GetSyncLogsAsync(uid);
        return (
            ["Completed", "Device", "Success", "Fetched", "Processed", "Duplicates", "Unmapped", "Error"],
            logs.Select(l => new[] { l.CompletedAtUtc.ToString("yyyy-MM-dd HH:mm"), l.DeviceName, l.Succeeded.ToString(), l.EventsFetched.ToString(), l.EventsProcessed.ToString(), l.DuplicatesSkipped.ToString(), l.UnmappedUsersCount.ToString(), l.ErrorMessage ?? "" }).ToList()
        );
    }

    private async Task MarkAllReadAsync()
    {
        await _notificationService.MarkAllAsReadAsync(RequireCurrentUserId(_session));
        _toasts.ShowInfo("All notifications marked as read.");
        await InitializeAsync();
    }

    private async Task CreateBackupAsync()
    {
        var b = await _backupService.CreateBackupAsync(RequireCurrentUserId(_session), null, "Manual verified backup");
        _toasts.ShowSuccess($"Backup verified: {System.IO.Path.GetFileName(b.BackupFilePath)}");
        await InitializeAsync();
    }

    private async Task RestoreBackupAsync()
    {
        var dlg = new OpenFileDialog { Filter = "SQL Server Backup (*.bak)|*.bak", Title = "Select Verified Backup to Restore" };
        if (dlg.ShowDialog() != true) return;

        if (!_dialogs.Confirm("Confirm Database Restore",
                $"WARNING: Restoring '{System.IO.Path.GetFileName(dlg.FileName)}' will overwrite the active database (a safety backup will be taken first).\n\nProceed?"))
            return;

        await _backupService.RestoreBackupAsync(RequireCurrentUserId(_session), dlg.FileName, confirmedExplicitly: true);
        _toasts.ShowSuccess("Database restored successfully.");
    }

    private void OnErr(Exception ex) { ErrorMessage = ex.Message; _toasts.ShowError(ex.Message); IsBusy = false; }
}
