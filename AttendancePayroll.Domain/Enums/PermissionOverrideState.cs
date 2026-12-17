namespace AttendancePayroll.Domain.Enums;

/// <summary>
/// Represents the explicit per-user permission override state.
/// </summary>
public enum PermissionOverrideState
{
    /// <summary>
    /// Inherit the effective permission from assigned roles (or default deny).
    /// </summary>
    Inherit = 0,

    /// <summary>
    /// Explicitly allow this permission for the user, overriding role-level absence.
    /// </summary>
    Allow = 1,

    /// <summary>
    /// Explicitly deny this permission for the user, overriding any role-level grant.
    /// </summary>
    Deny = 2
}
