using AttendancePayroll.Application;
using AttendancePayroll.Application.Interfaces;
using AttendancePayroll.Domain.Constants;
using AttendancePayroll.Infrastructure;
using AttendancePayroll.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace AttendancePayroll.Tests.Integration;

public sealed class SqlServerMigrationVerificationTests
{
    private const string LocalSqlServerConnection =
        "Server=localhost;Database=AttendancePayrollDb;Trusted_Connection=True;TrustServerCertificate=True;";

    [Fact]
    public async Task DatabaseInitializer_MigratesAndSeedsSqlServer_Idempotently()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = LocalSqlServerConnection
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging(b => b.SetMinimumLevel(LogLevel.Warning));
        services.AddApplication();
        services.AddInfrastructure(config);

        await using var provider = services.BuildServiceProvider();

        // Run initializer twice to prove idempotency and safety against repeated execution
        for (var attempt = 0; attempt < 2; attempt++)
        {
            using var scope = provider.CreateScope();
            var initializer = scope.ServiceProvider.GetRequiredService<IDatabaseInitializer>();

            var initResult = await initializer.InitializeAsync();
            Assert.True(initResult.Succeeded, initResult.ErrorMessage);

            var status = await initializer.CheckConnectivityAsync();
            Assert.True(status.IsConnected);
            Assert.Equal("AttendancePayrollDb", status.DatabaseName);

            var db = scope.ServiceProvider.GetRequiredService<AttendancePayrollDbContext>();
            var appliedMigrations = await db.Database.GetAppliedMigrationsAsync();
            Assert.Contains("20261217000001_InitialCreate", appliedMigrations);
            Assert.Contains("20261217000002_EnterpriseModulesPhase2To14", appliedMigrations);

            Assert.True(await db.LeaveTypes.CountAsync() >= 8);
            Assert.True(await db.SalaryComponents.CountAsync() >= 10);
            Assert.True(await db.StatutoryConfigurations.CountAsync() >= 4);

            var roleCount = await db.Roles.CountAsync();
            Assert.True(roleCount >= 3);
            Assert.True(await db.Roles.AnyAsync(r => r.RoleId == SystemRoles.DeveloperAdminRoleId));
            Assert.True(await db.Roles.AnyAsync(r => r.RoleId == SystemRoles.AdminRoleId));
            Assert.True(await db.Roles.AnyAsync(r => r.RoleId == SystemRoles.StaffRoleId));

            var permCount = await db.Permissions.CountAsync();
            Assert.True(permCount >= 40);

            var settingsCount = await db.SystemSettings.CountAsync();
            Assert.True(settingsCount >= 13);
        }
    }
}
