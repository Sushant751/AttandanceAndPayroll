using System.Windows;
using AttendancePayroll.Application.DTOs;

namespace AttendancePayroll.Desktop.Views.Dialogs;

public partial class UserHistoryDialog : Window
{
    public UserHistoryDialog(string username, IReadOnlyList<LoginHistoryDto> logins, IReadOnlyList<AuditLogDto> audits)
    {
        InitializeComponent();
        HeaderText.Text = $"History — {username}";
        LoginGrid.ItemsSource = logins;
        AuditGrid.ItemsSource = audits;
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
