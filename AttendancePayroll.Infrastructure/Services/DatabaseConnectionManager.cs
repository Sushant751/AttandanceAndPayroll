using System.Text.Json;
using System.Text.Json.Nodes;
using AttendancePayroll.Application.Interfaces;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace AttendancePayroll.Infrastructure.Services;

public sealed class DatabaseConnectionManager : IDatabaseConnectionManager
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<DatabaseConnectionManager> _logger;

    public DatabaseConnectionManager(IConfiguration configuration, ILogger<DatabaseConnectionManager> logger)
    {
        _configuration = configuration;
        _logger = logger;
    }

    public DatabaseConnectionSettingsDto GetCurrentSettings()
    {
        var connStr = _configuration.GetConnectionString("DefaultConnection")
            ?? "Server=localhost;Database=AttendancePayrollDb;Trusted_Connection=True;TrustServerCertificate=True;";

        try
        {
            var builder = new SqlConnectionStringBuilder(connStr);
            return new DatabaseConnectionSettingsDto(
                Server: string.IsNullOrWhiteSpace(builder.DataSource) ? "localhost" : builder.DataSource,
                Database: string.IsNullOrWhiteSpace(builder.InitialCatalog) ? "AttendancePayrollDb" : builder.InitialCatalog,
                UseWindowsAuthentication: builder.IntegratedSecurity || string.IsNullOrWhiteSpace(builder.UserID),
                SqlUsername: builder.IntegratedSecurity ? null : builder.UserID,
                SqlPassword: null, // Never read back password into UI
                TrustServerCertificate: builder.TrustServerCertificate);
        }
        catch
        {
            return new DatabaseConnectionSettingsDto("localhost", "AttendancePayrollDb", true, null, null, true);
        }
    }

    public async Task<ConnectionTestResultDto> TestConnectionAsync(DatabaseConnectionSettingsDto settings, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(settings.Server))
            return new ConnectionTestResultDto(false, "SQL Server instance name is required.");

        if (string.IsNullOrWhiteSpace(settings.Database))
            return new ConnectionTestResultDto(false, "Database name is required.");

        if (!settings.UseWindowsAuthentication && string.IsNullOrWhiteSpace(settings.SqlUsername))
            return new ConnectionTestResultDto(false, "SQL Server username is required when using SQL Authentication.");

        try
        {
            // Connect to 'master' to verify server reachability even before AttendancePayrollDb is created
            var masterBuilder = BuildConnectionStringBuilder(settings, useMaster: true);
            masterBuilder.ConnectTimeout = 6;

            await using var conn = new SqlConnection(masterBuilder.ConnectionString);
            await conn.OpenAsync(ct);
            var version = conn.ServerVersion;
            return new ConnectionTestResultDto(
                true,
                $"Connected successfully to '{settings.Server}' (SQL Server {version}).",
                version);
        }
        catch (Exception ex)
        {
            _logger.LogWarning("SQL Server connection test failed for server {Server}: {Message}", settings.Server, ex.Message);
            return new ConnectionTestResultDto(false, $"Connection failed: {ex.Message}");
        }
    }

    public async Task SaveConnectionAsync(DatabaseConnectionSettingsDto settings, CancellationToken ct = default)
    {
        var builder = BuildConnectionStringBuilder(settings, useMaster: false);
        var connString = builder.ConnectionString;

        var configPath = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
        JsonObject root;

        if (File.Exists(configPath))
        {
            var json = await File.ReadAllTextAsync(configPath, ct);
            root = JsonNode.Parse(json)?.AsObject() ?? new JsonObject();
        }
        else
        {
            root = new JsonObject();
        }

        var connStrings = root["ConnectionStrings"]?.AsObject() ?? new JsonObject();
        connStrings["DefaultConnection"] = connString;
        root["ConnectionStrings"] = connStrings;

        var options = new JsonSerializerOptions { WriteIndented = true };
        await File.WriteAllTextAsync(configPath, root.ToJsonString(options), ct);

        // Update in-memory configuration immediately so subsequent DbContext scopes pick it up
        _configuration["ConnectionStrings:DefaultConnection"] = connString;
        if (_configuration is IConfigurationRoot configRoot)
        {
            configRoot.Reload();
        }

        _logger.LogInformation(
            "Updated SQL Server connection configuration for server '{Server}' and database '{Database}'.",
            settings.Server,
            settings.Database);
    }

    private static SqlConnectionStringBuilder BuildConnectionStringBuilder(DatabaseConnectionSettingsDto settings, bool useMaster)
    {
        var builder = new SqlConnectionStringBuilder
        {
            DataSource = settings.Server.Trim(),
            InitialCatalog = useMaster ? "master" : settings.Database.Trim(),
            TrustServerCertificate = settings.TrustServerCertificate
        };

        if (settings.UseWindowsAuthentication)
        {
            builder.IntegratedSecurity = true;
        }
        else
        {
            builder.IntegratedSecurity = false;
            builder.UserID = settings.SqlUsername?.Trim() ?? string.Empty;
            builder.Password = settings.SqlPassword ?? string.Empty;
        }

        return builder;
    }
}
