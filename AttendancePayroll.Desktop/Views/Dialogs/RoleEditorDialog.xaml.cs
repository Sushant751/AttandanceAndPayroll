using System.Windows;
using AttendancePayroll.Application.DTOs;

namespace AttendancePayroll.Desktop.Views.Dialogs;

public partial class RoleEditorDialog : Window
{
    public RoleEditorDialog(RoleListItemDto? existingRole)
    {
        InitializeComponent();
        if (existingRole is not null)
        {
            Title = "Edit Role";
            HeaderText.Text = $"Edit Role — {existingRole.Name}";
            RoleNameBox.Text = existingRole.Name;
            if (existingRole.IsProtected || existingRole.IsSystemRole)
                RoleNameBox.IsEnabled = false;
            DescriptionBox.Text = existingRole.Description ?? string.Empty;
            ActiveCheckBox.IsChecked = existingRole.IsActive;
        }
    }

    public string RoleName => RoleNameBox.Text.Trim();
    public string? Description => string.IsNullOrWhiteSpace(DescriptionBox.Text) ? null : DescriptionBox.Text.Trim();
    public bool IsActiveRole => ActiveCheckBox.IsChecked == true;

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(RoleName))
        {
            ErrorText.Text = "Role name is required.";
            ErrorText.Visibility = Visibility.Visible;
            return;
        }
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
