using AttendancePayroll.Application.DTOs;
using AttendancePayroll.Domain.Constants;
using AttendancePayroll.Domain.Enums;
using AttendancePayroll.Tests.Integration;

namespace AttendancePayroll.Tests.Authorization;

public sealed class PermissionResolutionTests
{
    [Fact]
    public async Task DeveloperAdmin_HasFullProtectedSystemAccess()
    {
        await using var env = await TestEnvironment.CreateAsync();
        var dev = await env.CreateDeveloperAdminAsync();

        Assert.True(await env.PermissionService.IsDeveloperAdminAsync(dev.UserId));
        Assert.True(await env.PermissionService.HasPermissionAsync(dev.UserId, PermissionCodes.SystemConfigure));
        Assert.True(await env.PermissionService.HasPermissionAsync(dev.UserId, PermissionCodes.RoleDelete));
        Assert.True(await env.PermissionService.CanAccessModuleAsync(dev.UserId, ModuleCodes.Users));
        Assert.True(await env.PermissionService.CanAccessModuleAsync(dev.UserId, ModuleCodes.Payroll));
        Assert.True(await env.PermissionService.CanAccessModuleAsync(dev.UserId, ModuleCodes.Biometric));
    }

    [Fact]
    public async Task DefaultDeny_AppliesWhenUserHasNoRoleGrantOrOverride()
    {
        await using var env = await TestEnvironment.CreateAsync();
        var dev = await env.CreateDeveloperAdminAsync();

        var staff = await env.UserService.CreateUserAsync(dev.UserId, new CreateUserRequestDto(
            "staff1", "Staff Member", "staff1@enterprise.local", null, "Staff@2026!", true, [SystemRoles.StaffRoleId]));

        Assert.True(await env.PermissionService.HasPermissionAsync(staff.UserId, PermissionCodes.DashboardView));
        Assert.False(await env.PermissionService.HasPermissionAsync(staff.UserId, PermissionCodes.UserAdd));
        Assert.False(await env.PermissionService.HasPermissionAsync(staff.UserId, PermissionCodes.SystemConfigure));
        Assert.False(await env.PermissionService.CanAccessModuleAsync(staff.UserId, ModuleCodes.Users));
    }

    [Fact]
    public async Task UserLevelAllowAndDeny_OverrideRolePermissionsCorrectly()
    {
        await using var env = await TestEnvironment.CreateAsync();
        var dev = await env.CreateDeveloperAdminAsync();

        var admin = await env.UserService.CreateUserAsync(dev.UserId, new CreateUserRequestDto(
            "admin1", "Org Admin", "admin1@enterprise.local", null, "Admin@2026!", true, [SystemRoles.AdminRoleId]));

        var allPerms = await env.PermissionManagementService.GetAllPermissionsAsync(dev.UserId);
        var userAddPerm = allPerms.Single(p => p.Code == PermissionCodes.UserAdd);
        var sysConfigPerm = allPerms.Single(p => p.Code == PermissionCodes.SystemConfigure);

        // Before override: Admin has USER.ADD via role, does NOT have SYSTEM.CONFIGURE
        Assert.True(await env.PermissionService.HasPermissionAsync(admin.UserId, PermissionCodes.UserAdd));
        Assert.False(await env.PermissionService.HasPermissionAsync(admin.UserId, PermissionCodes.SystemConfigure));

        // Apply explicit user Deny for USER.ADD and explicit user Allow for SYSTEM.CONFIGURE
        await env.PermissionManagementService.UpdateUserPermissionOverridesAsync(
            dev.UserId,
            new UpdateUserPermissionOverridesRequestDto(
                admin.UserId,
                [
                    new UserPermissionOverrideChangeDto(userAddPerm.PermissionId, PermissionOverrideState.Deny),
                    new UserPermissionOverrideChangeDto(sysConfigPerm.PermissionId, PermissionOverrideState.Allow)
                ]));

        // Explicit Deny must win over Role Allow; Explicit Allow must win over Role Deny
        Assert.False(await env.PermissionService.HasPermissionAsync(admin.UserId, PermissionCodes.UserAdd));
        Assert.True(await env.PermissionService.HasPermissionAsync(admin.UserId, PermissionCodes.SystemConfigure));
    }

    [Fact]
    public async Task PermissionCacheInvalidation_ReflectsRolePermissionChangesImmediately()
    {
        await using var env = await TestEnvironment.CreateAsync();
        var dev = await env.CreateDeveloperAdminAsync();

        var allPerms = await env.PermissionManagementService.GetAllPermissionsAsync(dev.UserId);
        var dashPerm = allPerms.Single(p => p.Code == PermissionCodes.DashboardView);
        var auditViewPerm = allPerms.Single(p => p.Code == PermissionCodes.AuditView);

        var customRole = await env.RoleService.CreateRoleAsync(dev.UserId, new CreateRoleRequestDto(
            "Auditor", "Audit reader role", true, [dashPerm.PermissionId]));

        var auditor = await env.UserService.CreateUserAsync(dev.UserId, new CreateUserRequestDto(
            "auditor1", "Audit User", "auditor@enterprise.local", null, "Audit@2026!", true, [customRole.RoleId]));

        // Populate cache
        Assert.False(await env.PermissionService.HasPermissionAsync(auditor.UserId, PermissionCodes.AuditView));

        // Grant AUDIT.VIEW to the custom role -> must invalidate auditor's permission cache
        await env.RoleService.AssignPermissionsAsync(dev.UserId, customRole.RoleId, [dashPerm.PermissionId, auditViewPerm.PermissionId]);

        Assert.True(await env.PermissionService.HasPermissionAsync(auditor.UserId, PermissionCodes.AuditView));
    }

    [Fact]
    public async Task MultipleRoles_UseUnionOfAllowedPermissions_WithExplicitDenyPrecedence()
    {
        await using var env = await TestEnvironment.CreateAsync();
        var dev = await env.CreateDeveloperAdminAsync();
        var allPerms = await env.PermissionManagementService.GetAllPermissionsAsync(dev.UserId);

        var pUserView = allPerms.Single(p => p.Code == PermissionCodes.UserView);
        var pAuditView = allPerms.Single(p => p.Code == PermissionCodes.AuditView);

        var roleA = await env.RoleService.CreateRoleAsync(dev.UserId, new CreateRoleRequestDto("RoleA", null, true, [pUserView.PermissionId]));
        var roleB = await env.RoleService.CreateRoleAsync(dev.UserId, new CreateRoleRequestDto("RoleB", null, true, [pAuditView.PermissionId]));

        var multiUser = await env.UserService.CreateUserAsync(dev.UserId, new CreateUserRequestDto(
            "multi", "Multi Role User", "multi@enterprise.local", null, "Multi@2026!", true, [roleA.RoleId, roleB.RoleId]));

        Assert.True(await env.PermissionService.HasPermissionAsync(multiUser.UserId, PermissionCodes.UserView));
        Assert.True(await env.PermissionService.HasPermissionAsync(multiUser.UserId, PermissionCodes.AuditView));

        // Explicit Deny overrides union
        await env.PermissionManagementService.UpdateUserPermissionOverridesAsync(
            dev.UserId,
            new UpdateUserPermissionOverridesRequestDto(
                multiUser.UserId,
                [new UserPermissionOverrideChangeDto(pAuditView.PermissionId, PermissionOverrideState.Deny)]));

        Assert.True(await env.PermissionService.HasPermissionAsync(multiUser.UserId, PermissionCodes.UserView));
        Assert.False(await env.PermissionService.HasPermissionAsync(multiUser.UserId, PermissionCodes.AuditView));
    }
}
