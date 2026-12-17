using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using AttendancePayroll.Application.Interfaces;

namespace AttendancePayroll.Desktop.Services;

public abstract class ObservableObject : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return false;

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

public sealed class RelayCommand : ICommand
{
    private readonly Action<object?> _execute;
    private readonly Predicate<object?>? _canExecute;

    public RelayCommand(Action execute, Func<bool>? canExecute = null)
        : this(_ => execute(), canExecute is null ? null : _ => canExecute())
    {
    }

    public RelayCommand(Action<object?> execute, Predicate<object?>? canExecute = null)
    {
        _execute = execute;
        _canExecute = canExecute;
    }

    public event EventHandler? CanExecuteChanged
    {
        add => CommandManager.RequerySuggested += value;
        remove => CommandManager.RequerySuggested -= value;
    }

    public bool CanExecute(object? parameter) => _canExecute?.Invoke(parameter) ?? true;

    public void Execute(object? parameter) => _execute(parameter);

    public void RaiseCanExecuteChanged() => CommandManager.InvalidateRequerySuggested();
}

public sealed class AsyncRelayCommand : ICommand
{
    private readonly Func<object?, Task> _execute;
    private readonly Predicate<object?>? _canExecute;
    private readonly Action<Exception>? _onError;
    private bool _isExecuting;

    public AsyncRelayCommand(Func<Task> execute, Func<bool>? canExecute = null, Action<Exception>? onError = null)
        : this(_ => execute(), canExecute is null ? null : _ => canExecute(), onError)
    {
    }

    public AsyncRelayCommand(Func<object?, Task> execute, Predicate<object?>? canExecute = null, Action<Exception>? onError = null)
    {
        _execute = execute;
        _canExecute = canExecute;
        _onError = onError;
    }

    public event EventHandler? CanExecuteChanged
    {
        add => CommandManager.RequerySuggested += value;
        remove => CommandManager.RequerySuggested -= value;
    }

    public bool IsExecuting => _isExecuting;

    public bool CanExecute(object? parameter) => !_isExecuting && (_canExecute?.Invoke(parameter) ?? true);

    public async void Execute(object? parameter)
    {
        if (!CanExecute(parameter)) return;

        _isExecuting = true;
        RaiseCanExecuteChanged();
        try
        {
            await _execute(parameter);
        }
        catch (Exception ex)
        {
            if (_onError is not null)
                _onError(ex);
            else
                throw;
        }
        finally
        {
            _isExecuting = false;
            RaiseCanExecuteChanged();
        }
    }

    public void RaiseCanExecuteChanged() => CommandManager.InvalidateRequerySuggested();
}

/// <summary>
/// Command wrapper that enforces client-side permission checks in addition to server/service-side checks.
/// </summary>
public sealed class AuthorizedAsyncRelayCommand : ICommand
{
    private readonly ISessionContext _sessionContext;
    private readonly string _requiredPermission;
    private readonly AsyncRelayCommand _inner;

    public AuthorizedAsyncRelayCommand(
        ISessionContext sessionContext,
        string requiredPermission,
        Func<object?, Task> execute,
        Predicate<object?>? canExecute = null,
        Action<Exception>? onError = null)
    {
        _sessionContext = sessionContext;
        _requiredPermission = requiredPermission;
        _inner = new AsyncRelayCommand(
            execute,
            param => HasRequiredPermission() && (canExecute?.Invoke(param) ?? true),
            onError);
        _inner.CanExecuteChanged += (_, e) => CanExecuteChanged?.Invoke(this, e);
        _sessionContext.SessionChanged += (_, _) => RaiseCanExecuteChanged();
    }

    public AuthorizedAsyncRelayCommand(
        ISessionContext sessionContext,
        string requiredPermission,
        Func<Task> execute,
        Func<bool>? canExecute = null,
        Action<Exception>? onError = null)
        : this(sessionContext, requiredPermission, _ => execute(), canExecute is null ? null : _ => canExecute(), onError)
    {
    }

    public event EventHandler? CanExecuteChanged;

    private bool HasRequiredPermission()
    {
        var user = _sessionContext.CurrentUser;
        if (user is null) return false;
        return user.IsDeveloperAdmin || user.Permissions.Contains(_requiredPermission);
    }

    public bool CanExecute(object? parameter) => _inner.CanExecute(parameter);
    public void Execute(object? parameter) => _inner.Execute(parameter);
    public void RaiseCanExecuteChanged() => _inner.RaiseCanExecuteChanged();
}
