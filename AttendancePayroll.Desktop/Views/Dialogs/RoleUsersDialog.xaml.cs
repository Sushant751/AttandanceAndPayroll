using System.Windows;
using AttendancePayroll.Application.DTOs;

namespace AttendancePayroll.Desktop.Views.Dialogs;

public partial class RoleUsersDialog : Window
{
    public RoleUsersDialog(string roleName, IReadOnlyList<RoleUserSummaryDto> users)
    {
        InitializeComponent();
        HeaderText.Text = $"Users Assigned to '{roleName}' ({users.Count})";
        UsersGrid.ItemsSource = users;
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
