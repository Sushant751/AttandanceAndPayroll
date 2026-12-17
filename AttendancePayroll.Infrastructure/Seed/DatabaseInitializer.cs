using AttendancePayroll.Application.DTOs;
using AttendancePayroll.Application.Interfaces;
using AttendancePayroll.Domain.Constants;
using AttendancePayroll.Infrastructure.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AttendancePayroll.Infrastructure.Seed;

public sealed class DatabaseInitializer : IDatabaseInitializer
{
    private readonly AttendancePayrollDbContext _dbContext;
    private readonly SystemDataSeeder _seeder;
    private readonly ILogger<DatabaseInitializer> _logger;

    public DatabaseInitializer(
        AttendancePayrollDbContext dbContext,
        SystemDataSeeder seeder,
        ILogger<DatabaseInitializer> logger)
    {
        _dbContext = dbContext;
        _seeder = seeder;
        _logger = logger;
    }

    public async Task<DatabaseInitializationResult> InitializeAsync(CancellationToken ct = default)
    {
        try
        {
            _logger.LogInformation("Starting database initialization and EF Core migration check.");

            // Apply EF Core migrations safely (creates database if missing, never drops existing data)
            await _dbContext.Database.MigrateAsync(ct);

            // Seed protected system roles, permissions, and default settings idempotently inside the execution strategy
            var strategy = _dbContext.Database.CreateExecutionStrategy();
            await strategy.ExecuteAsync(async () =>
            {
                await using var transaction = await _dbContext.Database.BeginTransactionAsync(ct);
                await _seeder.SeedAsync(ct);
                await transaction.CommitAsync(ct);
            });

            var devAdminExists = await _dbContext.Users.AnyAsync(
                u => u.IsProtectedSystemAccount || u.UserRoles.Any(ur => ur.RoleId == SystemRoles.DeveloperAdminRoleId),
                ct);

            _logger.LogInformation(
                "Database initialization complete. First-run setup required: {RequiresSetup}",
                !devAdminExists);

            return new DatabaseInitializationResult(true, !devAdminExists);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Database initialization failed.");
            return new DatabaseInitializationResult(
                false,
                false,
                $"Database initialization failed: {ex.Message}");
        }
    }

    public async Task<DatabaseStatusDto> CheckConnectivityAsync(CancellationToken ct = default)
    {
        var provider = _dbContext.Database.ProviderName ?? "Unknown";
        var serverName = "(local)";
        var dbName = "AttendancePayrollDb";

        try
        {
            var connStr = _dbContext.Database.GetConnectionString();
            if (!string.IsNullOrWhiteSpace(connStr) && provider.Contains("SqlServer", StringComparison.OrdinalIgnoreCase))
            {
                var builder = new SqlConnectionStringBuilder(connStr);
                serverName = string.IsNullOrWhiteSpace(builder.DataSource) ? "(local)" : builder.DataSource;
                dbName = string.IsNullOrWhiteSpace(builder.InitialCatalog) ? "AttendancePayrollDb" : builder.InitialCatalog;
            }

            var canConnect = await _dbContext.Database.CanConnectAsync(ct);
            return new DatabaseStatusDto(canConnect, serverName, dbName, provider);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Database connectivity check failed.");
            return new DatabaseStatusDto(false, serverName, dbName, provider, ex.Message);
        }
    }
}
