using AttendancePayroll.Application.Interfaces;
using AttendancePayroll.Desktop.Services;

namespace AttendancePayroll.Desktop.ViewModels;

public abstract class BaseViewModel : ObservableObject
{
    private bool _isBusy;
    private string? _errorMessage;

    public bool IsBusy
    {
        get => _isBusy;
        protected set => SetProperty(ref _isBusy, value);
    }

    public string? ErrorMessage
    {
        get => _errorMessage;
        protected set => SetProperty(ref _errorMessage, value);
    }

    public virtual Task InitializeAsync() => Task.CompletedTask;

    protected static Guid RequireCurrentUserId(ISessionContext sessionContext)
    {
        return sessionContext.CurrentUser?.UserId
            ?? throw new InvalidOperationException("No authenticated user session.");
    }
}
