namespace AssetTrackingSystem.Data;

public static class DatabaseConnection
{
    public const string EnvironmentVariableName = "ASSET_TRACKING_CONNECTION";

    public static string GetRequiredConnectionString()
    {
        string? connectionString = Environment.GetEnvironmentVariable(EnvironmentVariableName);

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"Database connection is not configured. Set the {EnvironmentVariableName} environment variable. " +
                "Do not put database passwords in source files or commit them to GitHub.");
        }

        return connectionString;
    }
}
