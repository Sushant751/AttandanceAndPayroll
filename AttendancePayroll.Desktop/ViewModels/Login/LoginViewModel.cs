using System.Windows.Input;
using AttendancePayroll.Application.DTOs;
using AttendancePayroll.Application.Interfaces;
using AttendancePayroll.Desktop.Services;

namespace AttendancePayroll.Desktop.ViewModels.Login;

public sealed class LoginViewModel : BaseViewModel
{
    private readonly IAuthService _authService;
    private readonly UserPreferencesService _preferences;
    private readonly NotificationService _notifications;

    private string _username = string.Empty;
    private string _password = string.Empty;
    private bool _showPassword;
    private bool _rememberUsername;

    public event EventHandler<UserSessionDto>? LoginSucceeded;

    public LoginViewModel(
        IAuthService authService,
        UserPreferencesService preferences,
        NotificationService notifications)
    {
        _authService = authService;
        _preferences = preferences;
        _notifications = notifications;

        var savedUsername = _preferences.GetRememberedUsername();
        if (!string.IsNullOrWhiteSpace(savedUsername))
        {
            _username = savedUsername;
            _rememberUsername = true;
        }

        LoginCommand = new AsyncRelayCommand(LoginAsync, () => !IsBusy, OnError);
        ToggleShowPasswordCommand = new RelayCommand(() => ShowPassword = !ShowPassword);
    }

    public string Username { get => _username; set => SetProperty(ref _username, value); }
    public string Password { get => _password; set => SetProperty(ref _password, value); }
    public bool ShowPassword { get => _showPassword; set => SetProperty(ref _showPassword, value); }
    public bool RememberUsername { get => _rememberUsername; set => SetProperty(ref _rememberUsername, value); }

    public ICommand LoginCommand { get; }
    public ICommand ToggleShowPasswordCommand { get; }

    public void ResetForNextLogin()
    {
        Password = string.Empty;
        ErrorMessage = null;
        ShowPassword = false;
    }

    private async Task LoginAsync()
    {
        ErrorMessage = null;
        IsBusy = true;
        try
        {
            var result = await _authService.LoginAsync(new LoginRequestDto(Username, Password));
            Password = string.Empty;

            if (!result.Succeeded || result.Session is null)
            {
                ErrorMessage = result.ErrorMessage ?? "Invalid username or password.";
                return;
            }

            _preferences.SaveRememberedUsername(RememberUsername ? Username.Trim() : null);
            _notifications.ShowSuccess($"Welcome back, {result.Session.FullName}.");
            LoginSucceeded?.Invoke(this, result.Session);
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Authentication failed: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void OnError(Exception ex)
    {
        ErrorMessage = ex.Message;
        IsBusy = false;
    }
}
