
using AssetTrackingSystem.Data;
using AssetTrackingSystem.Models;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace AssetTrackingSystem.Services;

/// <summary>
/// Provides a read-only verification and display of PostgreSQL assets.
/// </summary>
public static class DatabaseAssetViewer
{
    private const string RequiredDatabase = "asset_tracking_system";
    private const string RequiredUser = "asset_tracking_app";

    private const string RequiredMigration =
        "20261229202159_InitialPostgreSqlSchema";

    public static async Task DisplayAsync(
        string connectionString,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var connection =
                new NpgsqlConnectionStringBuilder(connectionString);

            if (!string.Equals(
                    connection.Database,
                    RequiredDatabase,
                    StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"Expected database '{RequiredDatabase}'.");
            }

            if (!string.Equals(
                    connection.Username,
                    RequiredUser,
                    StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"Expected database user '{RequiredUser}'.");
            }

            var options =
                new DbContextOptionsBuilder<ApplicationDbContext>()
                    .UseNpgsql(connection.ConnectionString)
                    .Options;

            await using var dbContext =
                new ApplicationDbContext(options);

            await dbContext.Database.OpenConnectionAsync(
                cancellationToken);

            try
            {
                await using var command =
                    dbContext.Database.GetDbConnection().CreateCommand();

                command.CommandText =
                    "SELECT current_database(), current_user;";

                await using var reader =
                    await command.ExecuteReaderAsync(cancellationToken);

                if (!await reader.ReadAsync(cancellationToken))
                {
                    throw new InvalidOperationException(
                        "Could not verify the PostgreSQL connection.");
                }

                string actualDatabase = reader.GetString(0);
                string actualUser = reader.GetString(1);

                if (actualDatabase != RequiredDatabase ||
                    actualUser != RequiredUser)
                {
                    throw new InvalidOperationException(
                        "PostgreSQL returned an unexpected database identity.");
                }

                Console.WriteLine(
                    $"Connected database: {actualDatabase}");

                Console.WriteLine(
                    $"Connected user: {actualUser}");
            }
            finally
            {
                await dbContext.Database.CloseConnectionAsync();
            }

            var migrations =
                await dbContext.Database.GetAppliedMigrationsAsync(
                    cancellationToken);

            if (!migrations.Contains(
                    RequiredMigration,
                    StringComparer.Ordinal))
            {
                throw new InvalidOperationException(
                    "The required initial database migration is missing.");
            }

            var service = new AssetService(dbContext);

            List<Asset> assets = await service.GetAllAsync(
                cancellationToken);

            Console.WriteLine();
            Console.WriteLine("===== POSTGRESQL ASSET INVENTORY =====");
            Console.WriteLine($"Total assets: {assets.Count}");
            Console.WriteLine();

            foreach (Asset asset in assets)
            {
                Console.WriteLine("----------------------------------------");
                Console.WriteLine($"Asset ID: {asset.AssetId}");
                Console.WriteLine($"Subtype: {asset.GetType().Name}");
                Console.WriteLine($"Asset Type: {asset.AssetType}");
                Console.WriteLine($"Category: {asset.GetAssetCategory()}");
                Console.WriteLine($"Brand: {asset.Brand}");
                Console.WriteLine($"Model: {asset.Model}");
                Console.WriteLine(
                    $"Purchase Date: {asset.PurchaseDate:yyyy-MM-dd}");

                Console.WriteLine(
                    $"Purchase Price USD: {asset.PriceUSD:F2}");

                Console.WriteLine(
                    $"Purchase Price Local: {asset.PriceLocal:F4}");

                Console.WriteLine($"Office: {asset.Office}");

                Console.WriteLine(
                    $"Currency: {asset.PurchaseCurrency?.Code ?? "Unknown"}");

                Console.WriteLine(
                    $"Serial Number: {asset.SerialNumber ?? "Not registered"}");

                Console.WriteLine(
                    $"Warranty Expiration: " +
                    $"{asset.WarrantyExpirationDate?.ToString("yyyy-MM-dd") ?? "Not registered"}");
            }

            Console.WriteLine("----------------------------------------");
            Console.WriteLine("Database asset query completed successfully.");
            Console.WriteLine("No database records were modified.");
        }
        catch (OperationCanceledException)
        {
            Console.WriteLine("Database asset query was cancelled.");
        }
        catch (Exception exception)
        {
            Console.WriteLine(
                $"Unable to display PostgreSQL assets: {exception.Message}");
        }
    }
}
