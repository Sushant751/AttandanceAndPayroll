using System.IO.Compression;
using AttendancePayroll.Application.DTOs;
using AttendancePayroll.Application.Services;
using AttendancePayroll.Domain.Constants;
using AttendancePayroll.Domain.Enums;
using AttendancePayroll.Domain.Exceptions;
using AttendancePayroll.Tests.Integration;

namespace AttendancePayroll.Tests.Unit;

public sealed class UserRoleAndPrivilegeEscalationTests
{
    [Fact]
    public async Task CreateUser_PreventsDuplicateUsername_CaseInsensitive()
    {
        await using var env = await TestEnvironment.CreateAsync();
        var dev = await env.CreateDeveloperAdminAsync();

        await env.UserService.CreateUserAsync(dev.UserId, new CreateUserRequestDto(
            "Alice.Smith", "Alice Smith", "alice@enterprise.local", null, "Alice@2026!", true, [SystemRoles.StaffRoleId]));

        await Assert.ThrowsAsync<ValidationException>(() =>
            env.UserService.CreateUserAsync(dev.UserId, new CreateUserRequestDto(
                "alice.smith", "Alice Duplicate", "alice2@enterprise.local", null, "Alice@2026!", true, [SystemRoles.StaffRoleId])));
    }

    [Fact]
    public async Task ProtectedRoles_CannotBeDeletedOrModifiedByAdmin()
    {
        await using var env = await TestEnvironment.CreateAsync();
        var dev = await env.CreateDeveloperAdminAsync();

        var admin = await env.UserService.CreateUserAsync(dev.UserId, new CreateUserRequestDto(
            "orgadmin", "Org Admin", "orgadmin@enterprise.local", null, "Admin@2026!", true, [SystemRoles.AdminRoleId]));

        // Even Developer Admin cannot delete protected system roles
        await Assert.ThrowsAsync<UnauthorizedOperationException>(() =>
            env.RoleService.DeleteRoleAsync(dev.UserId, SystemRoles.AdminRoleId));
        await Assert.ThrowsAsync<UnauthorizedOperationException>(() =>
            env.RoleService.DeleteRoleAsync(dev.UserId, SystemRoles.DeveloperAdminRoleId));

        // Admin cannot edit protected Staff role
        await Assert.ThrowsAsync<UnauthorizedOperationException>(() =>
            env.RoleService.UpdateRoleAsync(admin.UserId, new UpdateRoleRequestDto(SystemRoles.StaffRoleId, "Staff", "Hacked", true)));
    }

    [Fact]
    public async Task CustomRole_AssignedToActiveUser_CannotBeDeleted()
    {
        await using var env = await TestEnvironment.CreateAsync();
        var dev = await env.CreateDeveloperAdminAsync();

        var role = await env.RoleService.CreateRoleAsync(dev.UserId, new CreateRoleRequestDto("HR Coordinator", "HR ops", true));
        var user = await env.UserService.CreateUserAsync(dev.UserId, new CreateUserRequestDto(
            "hr1", "HR User", "hr1@enterprise.local", null, "HrUser@2026!", true, [role.RoleId]));

        await Assert.ThrowsAsync<DomainException>(() => env.RoleService.DeleteRoleAsync(dev.UserId, role.RoleId));

        // Reassign user to Staff, then deletion succeeds
        await env.UserService.AssignRolesAsync(dev.UserId, user.UserId, [SystemRoles.StaffRoleId]);
        await env.RoleService.DeleteRoleAsync(dev.UserId, role.RoleId);
    }

    [Fact]
    public async Task Admin_CannotModifyDeveloperAdmin_OrEscalatePrivileges()
    {
        await using var env = await TestEnvironment.CreateAsync();
        var dev = await env.CreateDeveloperAdminAsync();

        var admin = await env.UserService.CreateUserAsync(dev.UserId, new CreateUserRequestDto(
            "adminuser", "Admin User", "admin@enterprise.local", null, "Admin@2026!", true, [SystemRoles.AdminRoleId]));

        var staff = await env.UserService.CreateUserAsync(dev.UserId, new CreateUserRequestDto(
            "staffuser", "Staff User", "staff@enterprise.local", null, "Staff@2026!", true, [SystemRoles.StaffRoleId]));

        // 1. Admin cannot modify Developer Admin
        await Assert.ThrowsAsync<UnauthorizedOperationException>(() =>
            env.UserService.UpdateUserAsync(admin.UserId, new UpdateUserRequestDto(dev.UserId, "Tampered", "x@y.com", null, true, [SystemRoles.DeveloperAdminRoleId])));

        // 2. Admin cannot assign Developer Admin role to anyone
        await Assert.ThrowsAsync<UnauthorizedOperationException>(() =>
            env.UserService.AssignRolesAsync(admin.UserId, staff.UserId, [SystemRoles.DeveloperAdminRoleId]));

        // 3. Admin does not have SYSTEM.CONFIGURE -> cannot grant it to a custom role
        var allPerms = await env.PermissionManagementService.GetAllPermissionsAsync(dev.UserId);
        var sysConfigPerm = allPerms.Single(p => p.Code == PermissionCodes.SystemConfigure);

        var customRole = await env.RoleService.CreateRoleAsync(admin.UserId, new CreateRoleRequestDto("CustomAdminRole", null, true));
        await Assert.ThrowsAsync<UnauthorizedOperationException>(() =>
            env.RoleService.AssignPermissionsAsync(admin.UserId, customRole.RoleId, [sysConfigPerm.PermissionId]));

        // 4. Admin cannot grant SYSTEM.CONFIGURE via user-level override either
        await Assert.ThrowsAsync<UnauthorizedOperationException>(() =>
            env.PermissionManagementService.UpdateUserPermissionOverridesAsync(
                admin.UserId,
                new UpdateUserPermissionOverridesRequestDto(
                    staff.UserId,
                    [new UserPermissionOverrideChangeDto(sysConfigPerm.PermissionId, PermissionOverrideState.Allow)])));
    }

    [Fact]
    public async Task AuditLog_SanitizesSensitiveFields_AndExportsValidXlsx()
    {
        await using var env = await TestEnvironment.CreateAsync();
        var dev = await env.CreateDeveloperAdminAsync();

        await env.AuditLogService.LogAsync(
            dev.UserId, dev.Username, "SecurityTest", ModuleCodes.Settings, "Test", "1",
            new { Password = "SuperSecretPassword123!", NormalField = "SafeValue" },
            new { ApiSecret = "TopSecretToken", Setting = "Light" },
            "Sanitization check");

        var logs = await env.AuditLogService.GetAuditLogsAsync(dev.UserId, new AuditLogFilterDto(Action: "SecurityTest"));
        var entry = Assert.Single(logs.Items);
        Assert.DoesNotContain("SuperSecretPassword123!", entry.OldValues ?? string.Empty);
        Assert.Contains("[REDACTED]", entry.OldValues ?? string.Empty);
        Assert.DoesNotContain("TopSecretToken", entry.NewValues ?? string.Empty);
        Assert.Contains("SafeValue", entry.OldValues ?? string.Empty);

        var tempFile = Path.Combine(Path.GetTempPath(), $"audit_export_test_{Guid.NewGuid():N}.xlsx");
        try
        {
            await env.AuditLogService.ExportToExcelAsync(dev.UserId, new AuditLogFilterDto(), tempFile);
            Assert.True(File.Exists(tempFile));

            using var zip = ZipFile.OpenRead(tempFile);
            Assert.NotNull(zip.GetEntry("xl/workbook.xml"));
            Assert.NotNull(zip.GetEntry("xl/worksheets/sheet1.xml"));
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }
}
