using System.Windows;
using AttendancePayroll.Application.DTOs;

namespace AttendancePayroll.Desktop.Views.Dialogs;

public partial class UserEditorDialog : Window
{
    private readonly List<RoleCheckItem> _roleItems;
    private readonly bool _isEdit;

    public UserEditorDialog(IReadOnlyList<RoleListItemDto> availableRoles, UserDetailDto? existingUser)
    {
        InitializeComponent();
        _isEdit = existingUser is not null;

        var assignedIds = existingUser?.RoleIds.ToHashSet() ?? [];
        _roleItems = availableRoles
            .Select(r => new RoleCheckItem(r.RoleId, r.Name, assignedIds.Contains(r.RoleId)))
            .ToList();
        RolesList.ItemsSource = _roleItems;

        if (_isEdit && existingUser is not null)
        {
            Title = "Edit User";
            TitleText.Text = $"Edit User — {existingUser.Username}";
            UsernameBox.Text = existingUser.Username;
            UsernameBox.IsEnabled = false;
            FullNameBox.Text = existingUser.FullName;
            EmailBox.Text = existingUser.Email;
            MobileBox.Text = existingUser.Mobile ?? string.Empty;
            ActiveCheckBox.IsChecked = existingUser.IsActive;
            PasswordSection.Visibility = Visibility.Collapsed;
        }
    }

    public string Username => UsernameBox.Text.Trim();
    public string FullName => FullNameBox.Text.Trim();
    public string Email => EmailBox.Text.Trim();
    public string? Mobile => string.IsNullOrWhiteSpace(MobileBox.Text) ? null : MobileBox.Text.Trim();
    public string Password => PasswordBox.Password;
    public bool IsActiveUser => ActiveCheckBox.IsChecked == true;
    public IReadOnlyList<Guid> SelectedRoleIds => _roleItems.Where(r => r.IsSelected).Select(r => r.RoleId).ToList();

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(Username) || string.IsNullOrWhiteSpace(FullName) || string.IsNullOrWhiteSpace(Email))
        {
            ShowError("Username, Full Name, and Email are required.");
            return;
        }
        if (!_isEdit && string.IsNullOrWhiteSpace(Password))
        {
            ShowError("Initial password is required.");
            return;
        }
        if (SelectedRoleIds.Count == 0)
        {
            ShowError("Please select at least one role.");
            return;
        }

        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;

    private void ShowError(string msg)
    {
        ErrorText.Text = msg;
        ErrorText.Visibility = Visibility.Visible;
    }

    private sealed class RoleCheckItem(Guid roleId, string name, bool isSelected)
    {
        public Guid RoleId { get; } = roleId;
        public string Name { get; } = name;
        public bool IsSelected { get; set; } = isSelected;
    }
}
