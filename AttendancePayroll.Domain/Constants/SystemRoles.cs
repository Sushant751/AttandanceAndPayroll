namespace AttendancePayroll.Domain.Constants;

public static class SystemRoles
{
    public const string DeveloperAdmin = "Developer Admin";
    public const string Admin = "Admin";
    public const string Staff = "Staff";

    public static readonly Guid DeveloperAdminRoleId = new("10000000-0000-0000-0000-000000000001");
    public static readonly Guid AdminRoleId = new("10000000-0000-0000-0000-000000000002");
    public static readonly Guid StaffRoleId = new("10000000-0000-0000-0000-000000000003");

    public static readonly IReadOnlySet<string> ProtectedRoleNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        DeveloperAdmin,
        Admin,
        Staff
    };

    public static bool IsProtectedRoleName(string? roleName) =>
        !string.IsNullOrWhiteSpace(roleName) && ProtectedRoleNames.Contains(roleName.Trim());
}
