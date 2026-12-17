using System.Windows;

namespace AttendancePayroll.Desktop.Views.Dialogs;

public partial class ResetPasswordDialog : Window
{
    public ResetPasswordDialog(string username)
    {
        InitializeComponent();
        HeaderText.Text = $"Reset Password — {username}";
    }

    public string NewPassword => NewPasswordBox.Password;
    public string ConfirmPassword => ConfirmPasswordBox.Password;

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(NewPassword))
        {
            ErrorText.Text = "New password is required.";
            ErrorText.Visibility = Visibility.Visible;
            return;
        }
        if (NewPassword != ConfirmPassword)
        {
            ErrorText.Text = "Passwords do not match.";
            ErrorText.Visibility = Visibility.Visible;
            return;
        }
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
