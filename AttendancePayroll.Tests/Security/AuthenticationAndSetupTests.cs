using AttendancePayroll.Application.DTOs;
using AttendancePayroll.Domain.Constants;
using AttendancePayroll.Domain.Exceptions;
using AttendancePayroll.Infrastructure.Security;
using AttendancePayroll.Tests.Integration;

namespace AttendancePayroll.Tests.Security;

public sealed class AuthenticationAndSetupTests
{
    [Fact]
    public async Task FirstRunSetup_CreatesProtectedDeveloperAdmin_AndRecordsAuditLog()
    {
        await using var env = await TestEnvironment.CreateAsync();

        Assert.True(await env.AuthService.RequiresFirstRunSetupAsync());

        var devAdmin = await env.CreateDeveloperAdminAsync("sysdev", "StrongPass@123");

        Assert.False(await env.AuthService.RequiresFirstRunSetupAsync());
        Assert.Equal("sysdev", devAdmin.Username);
        Assert.True(devAdmin.IsProtectedSystemAccount);
        Assert.Contains(SystemRoles.DeveloperAdmin, devAdmin.RoleNames);

        var logs = await env.AuditLogService.GetAuditLogsAsync(devAdmin.UserId, new AuditLogFilterDto());
        Assert.Contains(logs.Items, l => l.Action == "DeveloperAdminCreated");
    }

    [Fact]
    public async Task FirstRunSetup_PreventsDuplicateDeveloperAdmin()
    {
        await using var env = await TestEnvironment.CreateAsync();
        await env.CreateDeveloperAdminAsync("dev1", "StrongPass@123");

        await Assert.ThrowsAsync<DomainException>(() =>
            env.AuthService.CompleteFirstRunSetupAsync(new FirstRunSetupRequestDto(
                "Second Dev", "dev2", "dev2@enterprise.local", "StrongPass@123", "StrongPass@123")));
    }

    [Fact]
    public async Task Login_WithValidPassword_SucceedsAndRecordsLoginHistory()
    {
        await using var env = await TestEnvironment.CreateAsync();
        var dev = await env.CreateDeveloperAdminAsync("devadmin", "Secure@2026!");

        var result = await env.AuthService.LoginAsync(new LoginRequestDto("devadmin", "Secure@2026!"));

        Assert.True(result.Succeeded);
        Assert.NotNull(result.Session);
        Assert.True(result.Session!.IsDeveloperAdmin);
        Assert.True(env.SessionContext.IsAuthenticated);

        var history = await env.LoginHistoryService.GetLoginHistoryAsync(dev.UserId, new LoginHistoryFilterDto(UserId: dev.UserId));
        Assert.Contains(history.Items, h => h.Success && h.Username == "devadmin");

        await env.AuthService.LogoutAsync();
        Assert.False(env.SessionContext.IsAuthenticated);
    }

    [Fact]
    public async Task Login_WithInvalidPassword_ReturnsGenericErrorAndDoesNotRevealAccountExistence()
    {
        await using var env = await TestEnvironment.CreateAsync();
        await env.CreateDeveloperAdminAsync("devadmin", "Secure@2026!");

        var wrongPass = await env.AuthService.LoginAsync(new LoginRequestDto("devadmin", "WrongPassword!"));
        var unknownUser = await env.AuthService.LoginAsync(new LoginRequestDto("nonexistent", "WrongPassword!"));

        Assert.False(wrongPass.Succeeded);
        Assert.False(unknownUser.Succeeded);
        Assert.Equal(wrongPass.ErrorMessage, unknownUser.ErrorMessage);
    }

    [Fact]
    public async Task Login_LocksAccountAfterFiveFailedAttempts_AndCanBeUnlockedByAdmin()
    {
        await using var env = await TestEnvironment.CreateAsync();
        var dev = await env.CreateDeveloperAdminAsync();

        var staff = await env.UserService.CreateUserAsync(dev.UserId, new CreateUserRequestDto(
            "jdoe", "John Doe", "jdoe@enterprise.local", null, "Staff@2026!", true, [SystemRoles.StaffRoleId]));

        LoginResultDto? lastResult = null;
        for (var i = 0; i < 5; i++)
        {
            lastResult = await env.AuthService.LoginAsync(new LoginRequestDto("jdoe", "WrongPass@123"));
        }

        Assert.NotNull(lastResult);
        Assert.False(lastResult!.Succeeded);
        Assert.True(lastResult.IsLockedOut);

        // Even with correct password, locked account cannot sign in
        var blocked = await env.AuthService.LoginAsync(new LoginRequestDto("jdoe", "Staff@2026!"));
        Assert.False(blocked.Succeeded);
        Assert.True(blocked.IsLockedOut);

        // Developer Admin unlocks the account
        await env.UserService.UnlockUserAsync(dev.UserId, staff.UserId);

        var successAfterUnlock = await env.AuthService.LoginAsync(new LoginRequestDto("jdoe", "Staff@2026!"));
        Assert.True(successAfterUnlock.Succeeded);
    }

    [Fact]
    public void PasswordHasher_UsesSaltedBCrypt_AndVerifiesCorrectly()
    {
        var hasher = new BcryptPasswordHasher();
        var hash1 = hasher.HashPassword("MySecret@2026");
        var hash2 = hasher.HashPassword("MySecret@2026");

        Assert.NotEqual("MySecret@2026", hash1);
        Assert.NotEqual(hash1, hash2); // Unique random salts
        Assert.True(hasher.VerifyPassword("MySecret@2026", hash1));
        Assert.False(hasher.VerifyPassword("WrongSecret@2026", hash1));
    }
}
