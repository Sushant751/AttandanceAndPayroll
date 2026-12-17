using System.Windows;
using AttendancePayroll.Application.DTOs;
using AttendancePayroll.Domain.Constants;

namespace AttendancePayroll.Desktop.Views.Dialogs;

public partial class EmployeeLoginDialog : Window
{
    public EmployeeLoginDialog(string employeeName, IReadOnlyList<RoleListItemDto> roles, UserDetailDto? existingUser)
    {
        InitializeComponent();
        RoleCombo.ItemsSource = roles;

        if (existingUser is not null)
        {
            Title = "Reset Employee Login Password";
            HeaderText.Text = $"Update Login — {employeeName}";
            SubText.Text = "This employee already has a linked login. Enter a new password below to reset it.";
            UsernameBox.Text = existingUser.Username;
            UsernameBox.IsEnabled = false;
            RoleCombo.SelectedValue = existingUser.RoleIds.FirstOrDefault();
            SaveButton.Content = "Reset Password";
        }
        else
        {
            HeaderText.Text = $"Create Login — {employeeName}";
            var defaultStaff = roles.FirstOrDefault(r => r.RoleId == SystemRoles.StaffRoleId) ?? roles.FirstOrDefault();
            if (defaultStaff is not null) RoleCombo.SelectedValue = defaultStaff.RoleId;
            SaveButton.Content = "Create & Link Login";
        }
    }

    public string Username => UsernameBox.Text.Trim();
    public string Password => PasswordBox.Password;
    public string ConfirmPassword => ConfirmPasswordBox.Password;
    public Guid? SelectedRoleId => RoleCombo.SelectedValue as Guid?;

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(Username) || string.IsNullOrWhiteSpace(Password))
        {
            ErrorText.Text = "Username and Password are required.";
            ErrorText.Visibility = Visibility.Visible;
            return;
        }
        if (Password != ConfirmPassword)
        {
            ErrorText.Text = "Password and confirmation do not match.";
            ErrorText.Visibility = Visibility.Visible;
            return;
        }
        if (SelectedRoleId is null)
        {
            ErrorText.Text = "Please select a role.";
            ErrorText.Visibility = Visibility.Visible;
            return;
        }
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
