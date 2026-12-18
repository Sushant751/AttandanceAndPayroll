using System.Globalization;
using System.Windows;
using AttendancePayroll.Application.DTOs;

namespace AttendancePayroll.Desktop.Views.Dialogs;

public partial class EditPayrollDetailDialog : Window
{
    private readonly Guid _detailId;
    public UpdatePayrollDetailRequestDto? Result { get; private set; }

    public EditPayrollDetailDialog(PayrollDetailDto detail)
    {
        InitializeComponent();
        _detailId = detail.PayrollDetailId;

        HeaderText.Text = $"Edit Payroll — {detail.EmployeeName} ({detail.EmployeeCode})";
        SubHeaderText.Text = $"Working Days: {detail.WorkingDays:0.##}  •  Current Gross: ₹{detail.GrossEarnings:N2}  •  Net: ₹{detail.NetSalary:N2}";

        PayableDaysBox.Text = detail.PayableDays.ToString("0.##", CultureInfo.InvariantCulture);
        BonusBox.Text = detail.BonusAmount.ToString("0.##", CultureInfo.InvariantCulture);
        ArrearsBox.Text = detail.ArrearsAmount.ToString("0.##", CultureInfo.InvariantCulture);
        PfBox.Text = detail.PfEmployee.ToString("0.##", CultureInfo.InvariantCulture);
        EsiBox.Text = detail.EsiEmployee.ToString("0.##", CultureInfo.InvariantCulture);
        PtBox.Text = detail.ProfessionalTax.ToString("0.##", CultureInfo.InvariantCulture);
        TdsBox.Text = detail.TdsAmount.ToString("0.##", CultureInfo.InvariantCulture);
        LoanBox.Text = detail.LoanDeduction.ToString("0.##", CultureInfo.InvariantCulture);
    }

    private void OnSave(object sender, RoutedEventArgs e)
    {
        if (!TryDec(PayableDaysBox.Text, out var payableDays) ||
            !TryDec(BonusBox.Text, out var bonus) ||
            !TryDec(ArrearsBox.Text, out var arrears) ||
            !TryDec(PfBox.Text, out var pf) ||
            !TryDec(EsiBox.Text, out var esi) ||
            !TryDec(PtBox.Text, out var pt) ||
            !TryDec(TdsBox.Text, out var tds) ||
            !TryDec(LoanBox.Text, out var loan))
        {
            MessageBox.Show("Please enter valid numeric values in all fields.", "Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        Result = new UpdatePayrollDetailRequestDto(
            _detailId, payableDays, bonus, arrears, pf, esi, pt, tds, loan, RemarksBox.Text?.Trim());
        DialogResult = true;
    }

    private void OnCancel(object sender, RoutedEventArgs e) => DialogResult = false;

    private static bool TryDec(string? text, out decimal value)
    {
        if (string.IsNullOrWhiteSpace(text)) { value = 0m; return true; }
        return decimal.TryParse(text.Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out value) && value >= 0m;
    }
}
