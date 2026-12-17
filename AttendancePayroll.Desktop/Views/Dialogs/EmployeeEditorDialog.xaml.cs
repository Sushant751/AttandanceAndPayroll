using System.Windows;
using AttendancePayroll.Application.DTOs;

namespace AttendancePayroll.Desktop.Views.Dialogs;

public partial class EmployeeEditorDialog : Window
{
    public EmployeeEditorDialog(
        EmployeeProfileDto profile,
        IReadOnlyList<CompanyDto> companies,
        IReadOnlyList<BranchDto> branches,
        IReadOnlyList<DepartmentDto> departments,
        IReadOnlyList<DesignationDto> designations)
    {
        InitializeComponent();
        HeaderText.Text = $"Edit Employee — {profile.EmployeeCode}";

        FirstNameBox.Text = profile.FirstName;
        LastNameBox.Text = profile.LastName;
        EmailBox.Text = profile.Email;
        MobileBox.Text = profile.Mobile;
        BioIdBox.Text = profile.BiometricDeviceUserId ?? string.Empty;

        CompanyCombo.ItemsSource = companies;
        CompanyCombo.SelectedValue = profile.CompanyId;
        BranchCombo.ItemsSource = branches;
        BranchCombo.SelectedValue = profile.BranchId;
        DeptCombo.ItemsSource = departments;
        DeptCombo.SelectedValue = profile.DepartmentId;
        DesigCombo.ItemsSource = designations;
        DesigCombo.SelectedValue = profile.DesignationId;
    }

    public string FirstName => FirstNameBox.Text.Trim();
    public string LastName => LastNameBox.Text.Trim();
    public string Email => EmailBox.Text.Trim();
    public string Mobile => MobileBox.Text.Trim();
    public string? BiometricId => string.IsNullOrWhiteSpace(BioIdBox.Text) ? null : BioIdBox.Text.Trim();
    public string? NewPan => string.IsNullOrWhiteSpace(PanBox.Text) ? null : PanBox.Text.Trim();
    public Guid CompanyId => CompanyCombo.SelectedValue is Guid g ? g : Guid.Empty;
    public Guid BranchId => BranchCombo.SelectedValue is Guid g ? g : Guid.Empty;
    public Guid DepartmentId => DeptCombo.SelectedValue is Guid g ? g : Guid.Empty;
    public Guid DesignationId => DesigCombo.SelectedValue is Guid g ? g : Guid.Empty;

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(FirstName) || string.IsNullOrWhiteSpace(LastName) || string.IsNullOrWhiteSpace(Email))
        {
            ErrorText.Text = "First Name, Last Name, and Email are required.";
            ErrorText.Visibility = Visibility.Visible;
            return;
        }
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
