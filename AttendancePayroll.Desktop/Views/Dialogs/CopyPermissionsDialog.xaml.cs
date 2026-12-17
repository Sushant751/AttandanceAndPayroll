using System.Windows;
using AttendancePayroll.Application.DTOs;

namespace AttendancePayroll.Desktop.Views.Dialogs;

public partial class CopyPermissionsDialog : Window
{
    public CopyPermissionsDialog(string targetRoleName, IReadOnlyList<RoleListItemDto> sourceRoles)
    {
        InitializeComponent();
        HeaderText.Text = $"Copy Permissions to '{targetRoleName}'";
        SourceRoleCombo.ItemsSource = sourceRoles;
        if (sourceRoles.Count > 0) SourceRoleCombo.SelectedIndex = 0;
    }

    public Guid? SelectedSourceRoleId => SourceRoleCombo.SelectedValue as Guid?;

    private void Copy_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedSourceRoleId is null) return;
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
