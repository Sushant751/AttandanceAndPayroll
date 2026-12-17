using System.Windows;

namespace AttendancePayroll.Desktop.Views.Dialogs;

public partial class ChangePasswordDialog : Window
{
    public ChangePasswordDialog()
    {
        InitializeComponent();
    }

    public string CurrentPassword => CurrentPasswordBox.Password;
    public string NewPassword => NewPasswordBox.Password;
    public string ConfirmNewPassword => ConfirmPasswordBox.Password;

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(CurrentPassword) || string.IsNullOrEmpty(NewPassword))
        {
            ErrorText.Text = "All password fields are required.";
            ErrorText.Visibility = Visibility.Visible;
            return;
        }
        if (NewPassword != ConfirmNewPassword)
        {
            ErrorText.Text = "New password and confirmation do not match.";
            ErrorText.Visibility = Visibility.Visible;
            return;
        }
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
