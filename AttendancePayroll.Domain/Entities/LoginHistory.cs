namespace AttendancePayroll.Domain.Entities;

public class LoginHistory
{
    public Guid LoginHistoryId { get; set; }
    public Guid? UserId { get; set; }
    public string AttemptedUsername { get; set; } = string.Empty;
    public DateTime LoginTimeUtc { get; set; }
    public DateTime? LogoutTimeUtc { get; set; }
    public bool Success { get; set; }
    public string? FailureReason { get; set; }
    public string MachineName { get; set; } = string.Empty;

    public User? User { get; set; }
}
