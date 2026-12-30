using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace AssetTrackingSystem.Data;

public sealed class ApplicationDbContextFactory : IDesignTimeDbContextFactory<ApplicationDbContext>
{
    public ApplicationDbContext CreateDbContext(string[] args)
    {
        // EF migrations can be scaffolded without a live database connection.
        // Update-Database and application execution require the real environment variable.
        string? configuredConnectionString = Environment.GetEnvironmentVariable(DatabaseConnection.EnvironmentVariableName);
        string connectionString = string.IsNullOrWhiteSpace(configuredConnectionString)
            ? "Host=localhost;Port=5432;Database=asset_tracking_system;Username=asset_tracking_app;Password=design-time-placeholder"
            : configuredConnectionString;

        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(connectionString)
            .Options;

        return new ApplicationDbContext(options);
    }
}
