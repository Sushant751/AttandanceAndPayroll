namespace AttendancePayroll.Domain.Entities;

public class AuditLog
{
    public Guid AuditId { get; set; }
    public Guid? UserId { get; set; }
    public string? Username { get; set; }
    public string Action { get; set; } = string.Empty;
    public string Module { get; set; } = string.Empty;
    public string EntityName { get; set; } = string.Empty;
    public string? EntityId { get; set; }
    public string? OldValues { get; set; }
    public string? NewValues { get; set; }
    public string Description { get; set; } = string.Empty;
    public string MachineName { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }

    public User? User { get; set; }
}
