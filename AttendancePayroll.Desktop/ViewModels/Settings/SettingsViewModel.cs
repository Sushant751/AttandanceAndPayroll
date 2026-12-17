using System.Collections.ObjectModel;
using System.Windows.Input;
using AttendancePayroll.Application.DTOs;
using AttendancePayroll.Application.Interfaces;
using AttendancePayroll.Desktop.Services;
using AttendancePayroll.Domain.Constants;
using AttendancePayroll.Domain.Enums;

namespace AttendancePayroll.Desktop.ViewModels.Settings;

public sealed class EditableSettingItem : ObservableObject
{
    private string _settingValue;

    public EditableSettingItem(SystemSettingDto dto)
    {
        SettingKey = dto.SettingKey;
        Category = dto.Category;
        DisplayName = dto.DisplayName;
        Description = dto.Description ?? string.Empty;
        ValueType = dto.ValueType;
        IsReadOnly = dto.IsReadOnly;
        _settingValue = dto.SettingValue;
    }

    public string SettingKey { get; }
    public string Category { get; }
    public string DisplayName { get; }
    public string Description { get; }
    public SettingValueType ValueType { get; }
    public bool IsReadOnly { get; }
    public bool IsBoolean => ValueType == SettingValueType.Boolean;
    public bool IsThemeSetting => SettingKey == SettingKeys.Theme;
    public bool IsStandardText => !IsBoolean && !IsThemeSetting;
    public IReadOnlyList<string> ThemeOptions { get; } = ["Light", "Dark"];

    public string SettingValue
    {
        get => _settingValue;
        set
        {
            if (SetProperty(ref _settingValue, value))
                OnPropertyChanged(nameof(BoolValue));
        }
    }

    public bool BoolValue
    {
        get => bool.TryParse(_settingValue, out var b) && b;
        set => SettingValue = value ? "true" : "false";
    }
}

public sealed class SettingsViewModel : BaseViewModel
{
    private readonly ISettingsService _settingsService;
    private readonly ISessionContext _sessionContext;
    private readonly ThemeService _themeService;
    private readonly NotificationService _notifications;

    private DatabaseStatusDto? _databaseStatus;

    public event EventHandler? SettingsSaved;

    public SettingsViewModel(
        ISettingsService settingsService,
        ISessionContext sessionContext,
        ThemeService themeService,
        NotificationService notifications)
    {
        _settingsService = settingsService;
        _sessionContext = sessionContext;
        _themeService = themeService;
        _notifications = notifications;

        RefreshCommand = new AsyncRelayCommand(InitializeAsync, () => !IsBusy, HandleError);
        TestConnectionCommand = new AsyncRelayCommand(CheckDatabaseAsync, () => !IsBusy, HandleError);
        SaveSettingsCommand = new AuthorizedAsyncRelayCommand(_sessionContext, PermissionCodes.SystemConfigure, SaveSettingsAsync, onError: HandleError);
    }

    public ObservableCollection<EditableSettingItem> Settings { get; } = new();

    public DatabaseStatusDto? DatabaseStatus
    {
        get => _databaseStatus;
        private set
        {
            if (SetProperty(ref _databaseStatus, value))
            {
                OnPropertyChanged(nameof(DatabaseStatusLabel));
                OnPropertyChanged(nameof(IsDatabaseConnected));
            }
        }
    }

    public bool IsDatabaseConnected => DatabaseStatus?.IsConnected == true;
    public string DatabaseStatusLabel => IsDatabaseConnected ? "Connected" : "Disconnected";
    public bool CanConfigure => _sessionContext.CurrentUser is { } u && (u.IsDeveloperAdmin || u.Permissions.Contains(PermissionCodes.SystemConfigure));

    public ICommand RefreshCommand { get; }
    public ICommand TestConnectionCommand { get; }
    public ICommand SaveSettingsCommand { get; }

    public override async Task InitializeAsync()
    {
        if (!_sessionContext.IsAuthenticated) return;

        IsBusy = true;
        ErrorMessage = null;
        OnPropertyChanged(nameof(CanConfigure));
        try
        {
            var items = await _settingsService.GetAllSettingsAsync(RequireCurrentUserId(_sessionContext));
            Settings.Clear();
            foreach (var dto in items) Settings.Add(new EditableSettingItem(dto));

            await CheckDatabaseAsync();
        }
        catch (Exception ex)
        {
            HandleError(ex);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task CheckDatabaseAsync()
    {
        DatabaseStatus = await _settingsService.GetDatabaseStatusAsync();
    }

    private async Task SaveSettingsAsync()
    {
        IsBusy = true;
        ErrorMessage = null;
        try
        {
            var updates = Settings
                .Where(s => !s.IsReadOnly)
                .Select(s => new UpdateSettingItemDto(s.SettingKey, s.SettingValue))
                .ToList();

            await _settingsService.UpdateSettingsAsync(RequireCurrentUserId(_sessionContext), updates);

            var themeSetting = Settings.FirstOrDefault(s => s.SettingKey == SettingKeys.Theme);
            if (themeSetting is not null)
                _themeService.ApplyTheme(themeSetting.SettingValue);

            _notifications.ShowSuccess("System settings saved successfully.");
            SettingsSaved?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception ex)
        {
            HandleError(ex);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void HandleError(Exception ex)
    {
        ErrorMessage = ex.Message;
        _notifications.ShowError(ex.Message);
        IsBusy = false;
    }
}
