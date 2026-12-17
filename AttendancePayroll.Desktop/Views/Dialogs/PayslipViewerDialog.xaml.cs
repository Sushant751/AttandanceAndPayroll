using System.Globalization;
using System.Windows;
using AttendancePayroll.Application.DTOs;
using AttendancePayroll.Domain.Constants;

namespace AttendancePayroll.Desktop.Views.Dialogs;

public partial class PayslipViewerDialog : Window
{
    public bool DownloadPdfRequested { get; private set; }

    public PayslipViewerDialog(PayslipDetailViewDto slip)
    {
        InitializeComponent();

        var monthName = new DateTime(slip.Year, slip.Month, 1).ToString("MMMM yyyy", CultureInfo.InvariantCulture);
        CompanyNameText.Text = slip.CompanyName;
        CompanyAddressText.Text = slip.CompanyAddress;
        SlipMonthTitleText.Text = $"SALARY PAYSLIP — {monthName.ToUpperInvariant()}";
        PayslipNumberText.Text = $"Slip #: {slip.PayslipNumber}";

        EmployeeNameText.Text = slip.EmployeeName;
        EmployeeCodeText.Text = slip.EmployeeCode;
        DepartmentText.Text = slip.DepartmentName;
        DesignationText.Text = slip.DesignationName;

        WorkingDaysText.Text = slip.WorkingDays.ToString("0.##", CultureInfo.InvariantCulture);
        PayableDaysText.Text = slip.PayableDays.ToString("0.##", CultureInfo.InvariantCulture);
        UnpaidDaysText.Text = slip.UnpaidDays.ToString("0.##", CultureInfo.InvariantCulture);
        OvertimeHoursText.Text = $"{slip.OvertimeHours:0.##} hrs";

        EarningsGrid.ItemsSource = slip.Earnings;
        DeductionsGrid.ItemsSource = slip.Deductions;

        GrossTotalText.Text = $"₹ {slip.GrossSalary:N2}";
        DeductionsTotalText.Text = $"₹ {slip.TotalDeductions:N2}";
        NetSalaryText.Text = $"₹ {slip.NetSalary:N2}";
        AmountInWordsText.Text = $"In Words: {slip.AmountInWords}";
        GeneratedAtText.Text = $"Generated on {IndiaTime.FromUtc(slip.GeneratedAtUtc):dd-MM-yyyy hh:mm tt} IST";
    }

    private void OnDownloadPdfClick(object sender, RoutedEventArgs e)
    {
        DownloadPdfRequested = true;
        DialogResult = true;
    }

    private void OnCloseClick(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}
