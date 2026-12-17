using AttendancePayroll.Domain.Enums;

namespace AttendancePayroll.Domain.Entities;

public class UserPermission
{
    public Guid UserId { get; set; }
    public Guid PermissionId { get; set; }
    public PermissionOverrideState OverrideState { get; set; } = PermissionOverrideState.Inherit;
    public DateTime UpdatedAtUtc { get; set; }
    public Guid? UpdatedBy { get; set; }

    public User User { get; set; } = null!;
    public Permission Permission { get; set; } = null!;
}
