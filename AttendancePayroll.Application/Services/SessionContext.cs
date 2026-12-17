using AttendancePayroll.Application.DTOs;
using AttendancePayroll.Application.Interfaces;

namespace AttendancePayroll.Application.Services;

public sealed class SessionContext : ISessionContext
{
    private readonly object _lock = new();
    private UserSessionDto? _currentUser;
    private DateTime _lastActivityAtUtc = DateTime.UtcNow;

    public UserSessionDto? CurrentUser
    {
        get { lock (_lock) return _currentUser; }
    }

    public bool IsAuthenticated
    {
        get { lock (_lock) return _currentUser is not null; }
    }

    public DateTime LastActivityAtUtc
    {
        get { lock (_lock) return _lastActivityAtUtc; }
    }

    public event EventHandler? SessionChanged;
    public event EventHandler? SessionExpired;

    public void SetSession(UserSessionDto session)
    {
        lock (_lock)
        {
            _currentUser = session;
            _lastActivityAtUtc = DateTime.UtcNow;
        }
        SessionChanged?.Invoke(this, EventArgs.Empty);
    }

    public void UpdatePermissions(IReadOnlySet<string> permissions)
    {
        lock (_lock)
        {
            if (_currentUser is null) return;
            _currentUser = _currentUser with { Permissions = permissions };
        }
        SessionChanged?.Invoke(this, EventArgs.Empty);
    }

    public void ClearSession()
    {
        lock (_lock)
        {
            _currentUser = null;
        }
        SessionChanged?.Invoke(this, EventArgs.Empty);
    }

    public void TouchActivity()
    {
        lock (_lock)
        {
            _lastActivityAtUtc = DateTime.UtcNow;
        }
    }

    public bool CheckAndRaiseExpiration(int timeoutMinutes)
    {
        if (timeoutMinutes <= 0) return false;

        bool expired;
        lock (_lock)
        {
            if (_currentUser is null) return false;
            expired = (DateTime.UtcNow - _lastActivityAtUtc).TotalMinutes >= timeoutMinutes;
        }

        if (expired)
        {
            SessionExpired?.Invoke(this, EventArgs.Empty);
        }

        return expired;
    }
}
