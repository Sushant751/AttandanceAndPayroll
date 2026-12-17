using System.Windows.Input;
using AttendancePayroll.Application.DTOs;
using AttendancePayroll.Application.Interfaces;
using AttendancePayroll.Desktop.Services;
using AttendancePayroll.Domain.Constants;
using AttendancePayroll.Domain.Exceptions;
using Microsoft.Extensions.DependencyInjection;

namespace AttendancePayroll.Desktop.ViewModels.Setup;

public sealed class FirstRunSetupViewModel : BaseViewModel
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IDatabaseConnectionManager _connectionManager;
    private readonly ThemeService _themeService;
    private readonly NotificationService _notifications;

    // Wizard navigation state (1 = Database, 2 = Organization & Theme, 3 = Developer Admin, 4 = Complete)
    private int _currentStep = 1;

    // Step 1: SQL Server Connection
    private string _serverName = "localhost";
    private string _databaseName = "AttendancePayrollDb";
    private bool _useWindowsAuth = true;
    private string _sqlUsername = string.Empty;
    private string _sqlPassword = string.Empty;
    private bool _trustServerCertificate = true;
    private bool _isDatabaseReady;
    private string _connectionStatusMessage = string.Empty;
    private bool _isConnectionSuccess;

    // Step 2: Organization & Theme
    private string _companyName = "Enterprise Organization";
    private string _applicationName = "Attendance & Payroll Management System";
    private string _selectedTheme = "Light";
    private string _selectedDateFormat = "yyyy-MM-dd";
    private string _sessionTimeoutMinutes = "30";

    // Step 3: Developer Admin Account
    private string _fullName = string.Empty;
    private string _username = string.Empty;
    private string _email = string.Empty;
    private string _password = string.Empty;
    private string _confirmPassword = string.Empty;
    private bool _showPassword;
    private string _passwordPolicySummary = "Minimum 8 characters with uppercase, lowercase, number, and special character.";

    // Step 4: Summary
    private string _createdUsername = string.Empty;
    private string _createdEmail = string.Empty;
    private bool _alreadyHasDeveloperAdmin;

    public event EventHandler<string?>? SetupCompleted;

    public FirstRunSetupViewModel(
        IServiceScopeFactory scopeFactory,
        IDatabaseConnectionManager connectionManager,
        ThemeService themeService,
        NotificationService notifications)
    {
        _scopeFactory = scopeFactory;
        _connectionManager = connectionManager;
        _themeService = themeService;
        _notifications = notifications;

        TestConnectionCommand = new AsyncRelayCommand(TestConnectionAsync, () => !IsBusy, OnError);
        NextStepCommand = new AsyncRelayCommand(NextStepAsync, () => !IsBusy, OnError);
        PreviousStepCommand = new RelayCommand(PreviousStep, () => !IsBusy && CurrentStep > 1 && CurrentStep < 4);
        FinishCommand = new RelayCommand(FinishSetup);
        ToggleShowPasswordCommand = new RelayCommand(() => ShowPassword = !ShowPassword);
    }

    public IReadOnlyList<string> ServerPresets { get; } = ["localhost", @"localhost\SQLEXPRESS", @"(localdb)\MSSQLLocalDB"];
    public IReadOnlyList<string> ThemeOptions { get; } = ["Light", "Dark"];
    public IReadOnlyList<string> DateFormatOptions { get; } = ["yyyy-MM-dd", "dd/MM/yyyy", "MM/dd/yyyy", "dd-MMM-yyyy"];

    public int CurrentStep
    {
        get => _currentStep;
        private set
        {
            if (SetProperty(ref _currentStep, value))
            {
                OnPropertyChanged(nameof(IsStep1));
                OnPropertyChanged(nameof(IsStep2));
                OnPropertyChanged(nameof(IsStep3));
                OnPropertyChanged(nameof(IsStep4));
                OnPropertyChanged(nameof(StepTitle));
                OnPropertyChanged(nameof(StepSubtitle));
                OnPropertyChanged(nameof(NextButtonText));
                OnPropertyChanged(nameof(ShowBackButton));
                OnPropertyChanged(nameof(ShowNextButton));
                ((RelayCommand)PreviousStepCommand).RaiseCanExecuteChanged();
            }
        }
    }

    public bool IsStep1 => CurrentStep == 1;
    public bool IsStep2 => CurrentStep == 2;
    public bool IsStep3 => CurrentStep == 3;
    public bool IsStep4 => CurrentStep == 4;
    public bool ShowBackButton => CurrentStep is 2 or 3;
    public bool ShowNextButton => CurrentStep is 1 or 2 or 3;

    public string StepTitle => CurrentStep switch
    {
        1 => "Step 1 of 4 — SQL Server Database",
        2 => "Step 2 of 4 — Organization & Appearance",
        3 => "Step 3 of 4 — Create Protected Developer Admin",
        _ => "Step 4 of 4 — Setup Complete"
    };

    public string StepSubtitle => CurrentStep switch
    {
        1 => "Connect to your local Microsoft SQL Server instance and initialize the AttendancePayrollDb schema.",
        2 => "Personalize your organization name, application title, Fluent UI theme, and session policy.",
        3 => "Create the sole protected Developer Admin account. No hardcoded credentials exist in this system.",
        _ => "Your enterprise Attendance & Payroll system is initialized and ready for sign-in."
    };

    public string NextButtonText => CurrentStep switch
    {
        1 => "Initialize Database & Next →",
        2 => "Next: Developer Admin →",
        3 => "Create Developer Admin & Finish",
        _ => "Proceed to Sign In"
    };

    // Step 1 Properties
    public string ServerName { get => _serverName; set => SetProperty(ref _serverName, value); }
    public string DatabaseName { get => _databaseName; set => SetProperty(ref _databaseName, value); }
    public bool UseWindowsAuth
    {
        get => _useWindowsAuth;
        set
        {
            if (SetProperty(ref _useWindowsAuth, value))
                OnPropertyChanged(nameof(UseSqlAuth));
        }
    }
    public bool UseSqlAuth => !UseWindowsAuth;
    public string SqlUsername { get => _sqlUsername; set => SetProperty(ref _sqlUsername, value); }
    public string SqlPassword { get => _sqlPassword; set => SetProperty(ref _sqlPassword, value); }
    public bool TrustServerCertificate { get => _trustServerCertificate; set => SetProperty(ref _trustServerCertificate, value); }
    public bool IsDatabaseReady { get => _isDatabaseReady; private set => SetProperty(ref _isDatabaseReady, value); }
    public string ConnectionStatusMessage { get => _connectionStatusMessage; private set => SetProperty(ref _connectionStatusMessage, value); }
    public bool IsConnectionSuccess { get => _isConnectionSuccess; private set => SetProperty(ref _isConnectionSuccess, value); }

    // Step 2 Properties
    public string CompanyName { get => _companyName; set => SetProperty(ref _companyName, value); }
    public string ApplicationName { get => _applicationName; set => SetProperty(ref _applicationName, value); }
    public string SelectedTheme
    {
        get => _selectedTheme;
        set
        {
            if (SetProperty(ref _selectedTheme, value))
            {
                _themeService.ApplyTheme(value);
            }
        }
    }
    public string SelectedDateFormat { get => _selectedDateFormat; set => SetProperty(ref _selectedDateFormat, value); }
    public string SessionTimeoutMinutes { get => _sessionTimeoutMinutes; set => SetProperty(ref _sessionTimeoutMinutes, value); }

    // Step 3 Properties
    public string FullName { get => _fullName; set => SetProperty(ref _fullName, value); }
    public string Username { get => _username; set => SetProperty(ref _username, value); }
    public string Email { get => _email; set => SetProperty(ref _email, value); }
    public string Password { get => _password; set => SetProperty(ref _password, value); }
    public string ConfirmPassword { get => _confirmPassword; set => SetProperty(ref _confirmPassword, value); }
    public bool ShowPassword { get => _showPassword; set => SetProperty(ref _showPassword, value); }
    public string PasswordPolicySummary { get => _passwordPolicySummary; private set => SetProperty(ref _passwordPolicySummary, value); }

    // Step 4 Summary Properties
    public string CreatedUsername { get => _createdUsername; private set => SetProperty(ref _createdUsername, value); }
    public string CreatedEmail { get => _createdEmail; private set => SetProperty(ref _createdEmail, value); }

    public ICommand TestConnectionCommand { get; }
    public ICommand NextStepCommand { get; }
    public ICommand PreviousStepCommand { get; }
    public ICommand FinishCommand { get; }
    public ICommand ToggleShowPasswordCommand { get; }

    public override async Task InitializeAsync()
    {
        ErrorMessage = null;
        CurrentStep = 1;

        var current = _connectionManager.GetCurrentSettings();
        ServerName = current.Server;
        DatabaseName = current.Database;
        UseWindowsAuth = current.UseWindowsAuthentication;
        SqlUsername = current.SqlUsername ?? string.Empty;
        TrustServerCertificate = current.TrustServerCertificate;

        await TestConnectionAsync();
    }

    private DatabaseConnectionSettingsDto BuildConnectionDto() =>
        new(ServerName, DatabaseName, UseWindowsAuth, SqlUsername, SqlPassword, TrustServerCertificate);

    private async Task TestConnectionAsync()
    {
        ErrorMessage = null;
        IsBusy = true;
        try
        {
            var result = await _connectionManager.TestConnectionAsync(BuildConnectionDto());
            IsConnectionSuccess = result.Succeeded;
            ConnectionStatusMessage = result.Message;
            if (!result.Succeeded)
            {
                ErrorMessage = result.Message;
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task NextStepAsync()
    {
        ErrorMessage = null;

        if (CurrentStep == 1)
        {
            await ExecuteStep1InitializeDatabaseAsync();
        }
        else if (CurrentStep == 2)
        {
            if (string.IsNullOrWhiteSpace(CompanyName))
            {
                ErrorMessage = "Company Name is required.";
                return;
            }
            if (string.IsNullOrWhiteSpace(ApplicationName))
            {
                ErrorMessage = "Application Name is required.";
                return;
            }
            if (!int.TryParse(SessionTimeoutMinutes, out var timeout) || timeout < 1 || timeout > 1440)
            {
                ErrorMessage = "Session Timeout must be between 1 and 1440 minutes.";
                return;
            }

            if (_alreadyHasDeveloperAdmin)
            {
                // Database already had a Developer Admin (e.g. reconnecting to existing DB)
                CreatedUsername = "(Existing Developer Admin)";
                CreatedEmail = "Configured in database";
                CurrentStep = 4;
            }
            else
            {
                CurrentStep = 3;
            }
        }
        else if (CurrentStep == 3)
        {
            await ExecuteStep3CreateDeveloperAdminAsync();
        }
    }

    private async Task ExecuteStep1InitializeDatabaseAsync()
    {
        IsBusy = true;
        try
        {
            var dto = BuildConnectionDto();
            var test = await _connectionManager.TestConnectionAsync(dto);
            IsConnectionSuccess = test.Succeeded;
            ConnectionStatusMessage = test.Message;

            if (!test.Succeeded)
            {
                ErrorMessage = test.Message;
                return;
            }

            await _connectionManager.SaveConnectionAsync(dto);
            SqlPassword = string.Empty;

            using var scope = _scopeFactory.CreateScope();
            var initializer = scope.ServiceProvider.GetRequiredService<IDatabaseInitializer>();
            var initResult = await initializer.InitializeAsync();

            if (!initResult.Succeeded)
            {
                ErrorMessage = initResult.ErrorMessage ?? "Database migration failed.";
                return;
            }

            IsDatabaseReady = true;
            _alreadyHasDeveloperAdmin = !initResult.RequiresFirstRunSetup;

            // Load existing settings & password policy from initialized DB
            var settingsService = scope.ServiceProvider.GetRequiredService<ISettingsService>();
            var company = await settingsService.GetSettingValueAsync(SettingKeys.CompanyName);
            var appName = await settingsService.GetSettingValueAsync(SettingKeys.ApplicationName);
            var theme = await settingsService.GetSettingValueAsync(SettingKeys.Theme);
            var dateFmt = await settingsService.GetSettingValueAsync(SettingKeys.DateFormat);
            var timeout = await settingsService.GetSettingValueAsync(SettingKeys.SessionTimeoutMinutes);

            if (!string.IsNullOrWhiteSpace(company)) CompanyName = company;
            if (!string.IsNullOrWhiteSpace(appName)) ApplicationName = appName;
            if (!string.IsNullOrWhiteSpace(theme)) SelectedTheme = theme;
            if (!string.IsNullOrWhiteSpace(dateFmt)) SelectedDateFormat = dateFmt;
            if (!string.IsNullOrWhiteSpace(timeout)) SessionTimeoutMinutes = timeout;

            var policy = await settingsService.GetPasswordPolicyAsync();
            var rules = new List<string> { $"At least {policy.MinLength} characters" };
            if (policy.RequireUppercase) rules.Add("1 uppercase");
            if (policy.RequireLowercase) rules.Add("1 lowercase");
            if (policy.RequireDigit) rules.Add("1 digit");
            if (policy.RequireSpecialChar) rules.Add("1 special character");
            PasswordPolicySummary = "Password policy: " + string.Join(", ", rules) + ".";

            _notifications.ShowSuccess($"Database '{DatabaseName}' initialized and ready.");
            CurrentStep = 2;
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Database setup failed: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task ExecuteStep3CreateDeveloperAdminAsync()
    {
        IsBusy = true;
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var authService = scope.ServiceProvider.GetRequiredService<IAuthService>();
            var settingsService = scope.ServiceProvider.GetRequiredService<ISettingsService>();

            var request = new FirstRunSetupRequestDto(FullName, Username, Email, Password, ConfirmPassword);
            var created = await authService.CompleteFirstRunSetupAsync(request);

            // Persist Step 2 Organization & Theme settings under the newly created Developer Admin
            var settingUpdates = new List<UpdateSettingItemDto>
            {
                new(SettingKeys.CompanyName, CompanyName.Trim()),
                new(SettingKeys.ApplicationName, ApplicationName.Trim()),
                new(SettingKeys.Theme, SelectedTheme),
                new(SettingKeys.DateFormat, SelectedDateFormat),
                new(SettingKeys.SessionTimeoutMinutes, SessionTimeoutMinutes.Trim())
            };
            await settingsService.UpdateSettingsAsync(created.UserId, settingUpdates);

            Password = string.Empty;
            ConfirmPassword = string.Empty;

            CreatedUsername = created.Username;
            CreatedEmail = created.Email;

            _notifications.ShowSuccess($"Developer Admin '{created.Username}' created successfully.");
            CurrentStep = 4;
        }
        catch (DomainException ex)
        {
            ErrorMessage = ex.Message;
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Failed to complete setup: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void PreviousStep()
    {
        ErrorMessage = null;
        if (CurrentStep > 1 && CurrentStep < 4)
            CurrentStep--;
    }

    private void FinishSetup()
    {
        var usernameToPrefill = _alreadyHasDeveloperAdmin ? null : CreatedUsername;
        SetupCompleted?.Invoke(this, usernameToPrefill);
    }

    private void OnError(Exception ex)
    {
        ErrorMessage = ex.Message;
        IsBusy = false;
    }
}
