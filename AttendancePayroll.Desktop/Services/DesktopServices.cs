using System.Collections.ObjectModel;
using System.IO;
using System.Text.Json;
using System.Windows;
using Microsoft.Win32;

namespace AttendancePayroll.Desktop.Services;

public enum NotificationSeverity
{
    Info,
    Success,
    Warning,
    Error
}

public sealed record NotificationItem(
    Guid Id,
    string Title,
    string Message,
    NotificationSeverity Severity,
    DateTime Timestamp);

public sealed class NotificationService : ObservableObject
{
    public ObservableCollection<NotificationItem> Notifications { get; } = new();

    public void ShowSuccess(string message, string title = "Success") => Show(title, message, NotificationSeverity.Success);
    public void ShowError(string message, string title = "Error") => Show(title, message, NotificationSeverity.Error);
    public void ShowWarning(string message, string title = "Warning") => Show(title, message, NotificationSeverity.Warning);
    public void ShowInfo(string message, string title = "Information") => Show(title, message, NotificationSeverity.Info);

    public void Dismiss(Guid id)
    {
        var existing = Notifications.FirstOrDefault(n => n.Id == id);
        if (existing is not null) Notifications.Remove(existing);
    }

    private void Show(string title, string message, NotificationSeverity severity)
    {
        var item = new NotificationItem(Guid.NewGuid(), title, message, severity, DateTime.Now);
        System.Windows.Application.Current?.Dispatcher.InvokeAsync(async () =>
        {
            Notifications.Add(item);
            while (Notifications.Count > 4)
                Notifications.RemoveAt(0);

            await Task.Delay(severity == NotificationSeverity.Error ? 6000 : 4000);
            Dismiss(item.Id);
        });
    }
}

public sealed class DialogService
{
    public bool Confirm(string title, string message)
    {
        var result = MessageBox.Show(
            message,
            title,
            MessageBoxButton.YesNo,
            MessageBoxImage.Question,
            MessageBoxResult.No);

        return result == MessageBoxResult.Yes;
    }

    public void ShowInfo(string title, string message) =>
        MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Information);

    public void ShowError(string title, string message) =>
        MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Error);

    public string? PickExcelSavePath(string defaultFileName)
    {
        var dlg = new SaveFileDialog
        {
            Title = "Export to Excel",
            Filter = "Excel Workbook (*.xlsx)|*.xlsx",
            DefaultExt = ".xlsx",
            FileName = defaultFileName
        };

        return dlg.ShowDialog() == true ? dlg.FileName : null;
    }
}

public sealed class ThemeService
{
    private string _currentTheme = "Light";
    public string CurrentTheme => _currentTheme;

    public void ApplyTheme(string themeName)
    {
        var normalized = string.Equals(themeName, "Dark", StringComparison.OrdinalIgnoreCase) ? "Dark" : "Light";
        _currentTheme = normalized;

        var app = System.Windows.Application.Current;
        if (app is null) return;

        app.Dispatcher.Invoke(() =>
        {
            app.ThemeMode = normalized == "Dark" ? ThemeMode.Dark : ThemeMode.Light;

            var merged = app.Resources.MergedDictionaries;
            var existingTheme = merged.FirstOrDefault(d =>
                d.Source is not null &&
                (d.Source.OriginalString.Contains("LightTheme.xaml", StringComparison.OrdinalIgnoreCase) ||
                 d.Source.OriginalString.Contains("DarkTheme.xaml", StringComparison.OrdinalIgnoreCase)));

            var newUri = new Uri($"Themes/{normalized}Theme.xaml", UriKind.Relative);
            var newDict = new ResourceDictionary { Source = newUri };

            if (existingTheme is not null)
            {
                var idx = merged.IndexOf(existingTheme);
                merged[idx] = newDict;
            }
            else
            {
                merged.Insert(0, newDict);
            }
        });
    }

    public void ToggleTheme() => ApplyTheme(_currentTheme == "Dark" ? "Light" : "Dark");
}

/// <summary>
/// Persists only non-sensitive UI preferences (such as remembered username). Never stores passwords.
/// </summary>
public sealed class UserPreferencesService
{
    private readonly string _filePath;

    public UserPreferencesService()
    {
        var dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "AttendancePayroll");
        Directory.CreateDirectory(dir);
        _filePath = Path.Combine(dir, "preferences.json");
    }

    public string? GetRememberedUsername()
    {
        try
        {
            if (!File.Exists(_filePath)) return null;
            var json = File.ReadAllText(_filePath);
            var data = JsonSerializer.Deserialize<UserPreferencesModel>(json);
            return data?.RememberedUsername;
        }
        catch
        {
            return null;
        }
    }

    public void SaveRememberedUsername(string? username)
    {
        try
        {
            var data = new UserPreferencesModel { RememberedUsername = username };
            File.WriteAllText(_filePath, JsonSerializer.Serialize(data));
        }
        catch
        {
            // Non-critical UI preference
        }
    }

    private sealed class UserPreferencesModel
    {
        public string? RememberedUsername { get; set; }
    }
}
