using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace AttendancePayroll.Infrastructure.Data;

public sealed class AttendancePayrollDbContextFactory : IDesignTimeDbContextFactory<AttendancePayrollDbContext>
{
    public AttendancePayrollDbContext CreateDbContext(string[] args)
    {
        var basePath = Directory.GetCurrentDirectory();
        var desktopPath = Path.GetFullPath(Path.Combine(basePath, "..", "AttendancePayroll.Desktop"));
        var configPath = Directory.Exists(desktopPath) && File.Exists(Path.Combine(desktopPath, "appsettings.json"))
            ? desktopPath
            : basePath;

        var configuration = new ConfigurationBuilder()
            .SetBasePath(configPath)
            .AddJsonFile("appsettings.json", optional: true)
            .Build();

        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? "Server=localhost;Database=AttendancePayrollDb;Trusted_Connection=True;TrustServerCertificate=True;";

        var optionsBuilder = new DbContextOptionsBuilder<AttendancePayrollDbContext>();
        optionsBuilder.UseSqlServer(connectionString, sql =>
            sql.MigrationsAssembly(typeof(AttendancePayrollDbContext).Assembly.FullName));

        return new AttendancePayrollDbContext(optionsBuilder.Options);
    }
}
