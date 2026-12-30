
using System.Security.Cryptography;
using System.Text.Json;
using AssetTrackingSystem.Models;
using Microsoft.EntityFrameworkCore;

namespace AssetTrackingSystem.Data;

/// <summary>
/// Imports the original JSON asset inventory into PostgreSQL.
/// The source JSON is read only and is never modified or deleted.
/// </summary>
public sealed class LegacyJsonAssetImporter
{
    private const string ExpectedSha256 =
        "E3B5310D3E39348ECF98AF4F44ED68A28D0E2F0CD5E0D270B4242D3D1467E530";

    private readonly ApplicationDbContext _dbContext;

    public LegacyJsonAssetImporter(ApplicationDbContext dbContext)
    {
        _dbContext = dbContext ??
            throw new ArgumentNullException(nameof(dbContext));
    }

    public async Task<LegacyAssetImportResult> ImportAsync(
        string? jsonFilePath = null,
        CancellationToken cancellationToken = default)
    {
        string sourcePath = Path.GetFullPath(
            jsonFilePath ??
            Path.Combine(AppContext.BaseDirectory, "assets.json"));

        if (!File.Exists(sourcePath))
        {
            throw new FileNotFoundException(
                "The legacy assets JSON file was not found.",
                sourcePath);
        }

        // Read the original file without modifying it.
        byte[] jsonBytes = await File.ReadAllBytesAsync(
            sourcePath,
            cancellationToken);

        string actualSha256 = Convert.ToHexString(
            SHA256.HashData(jsonBytes));

        if (!string.Equals(
                actualSha256,
                ExpectedSha256,
                StringComparison.Ordinal))
        {
            throw new InvalidDataException(
                "The legacy JSON SHA-256 does not match the verified original. " +
                $"Expected: {ExpectedSha256}. Actual: {actualSha256}. " +
                "Import cancelled.");
        }

        List<Asset> importedAssets;

        try
        {
            using JsonDocument document = JsonDocument.Parse(jsonBytes);

            if (document.RootElement.ValueKind != JsonValueKind.Array)
            {
                throw new InvalidDataException(
                    "The legacy JSON root must be an array.");
            }

            List<Office> officeRows = await _dbContext.Offices
                .Include(office => office.Currency)
                .AsNoTracking()
                .ToListAsync(cancellationToken);

            var offices = officeRows.ToDictionary(
                office => office.OfficeName,
                StringComparer.OrdinalIgnoreCase);

            importedAssets = new List<Asset>();

            foreach (JsonElement element in
                     document.RootElement.EnumerateArray())
            {
                importedAssets.Add(
                    CreateAssetFromJson(element, offices));
            }
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException(
                "The legacy asset file contains invalid JSON.",
                exception);
        }

        if (importedAssets.Count == 0)
        {
            throw new InvalidDataException(
                "The legacy JSON file contains no assets.");
        }

        int[] sourceIds = importedAssets
            .Select(asset => asset.AssetId)
            .ToArray();

        if (sourceIds.Any(id => id <= 0) ||
            sourceIds.Distinct().Count() != sourceIds.Length)
        {
            throw new InvalidDataException(
                "The legacy JSON contains invalid or duplicate asset IDs.");
        }

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                cancellationToken);

        try
        {
            // Include archived records when checking for duplicate imports.
            List<Asset> existingSourceAssets =
                await _dbContext.Assets
                    .IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(asset => sourceIds.Contains(asset.AssetId))
                    .ToListAsync(cancellationToken);

            if (existingSourceAssets.Count > 0)
            {
                bool allSourceAssetsAlreadyMatch =
                    existingSourceAssets.Count == importedAssets.Count &&
                    importedAssets.All(source =>
                        existingSourceAssets.Any(existing =>
                            AssetsMatch(source, existing)));

                if (!allSourceAssetsAlreadyMatch)
                {
                    throw new InvalidOperationException(
                        "One or more legacy asset IDs already exist, " +
                        "but the database records do not match the source. " +
                        "Import cancelled.");
                }

                await SynchronizeAssetIdentitySequenceAsync(
                    cancellationToken);

                await transaction.CommitAsync(cancellationToken);

                Asset.UpdateNextAssetId(sourceIds.Max());

                return new LegacyAssetImportResult(
                    AlreadyImported: true,
                    ImportedCount: 0,
                    SourceAssetCount: importedAssets.Count,
                    SourcePath: sourcePath,
                    Sha256: actualSha256);
            }

            // Include archived records when checking whether the table
            // already contains unrelated assets.
            bool databaseContainsOtherAssets =
                await _dbContext.Assets
                    .IgnoreQueryFilters()
                    .AnyAsync(cancellationToken);

            if (databaseContainsOtherAssets)
            {
                throw new InvalidOperationException(
                    "The Assets table already contains unrelated records. " +
                    "Import cancelled to prevent an unintended data merge.");
            }

            _dbContext.Assets.AddRange(importedAssets);

            await _dbContext.SaveChangesAsync(cancellationToken);

            await SynchronizeAssetIdentitySequenceAsync(
                cancellationToken);

            await transaction.CommitAsync(cancellationToken);

            Asset.UpdateNextAssetId(sourceIds.Max());

            return new LegacyAssetImportResult(
                AlreadyImported: false,
                ImportedCount: importedAssets.Count,
                SourceAssetCount: importedAssets.Count,
                SourcePath: sourcePath,
                Sha256: actualSha256);
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    /// <summary>
    /// Synchronizes the PostgreSQL identity sequence with the largest
    /// existing AssetId without unnecessarily consuming another sequence value.
    /// </summary>
    private async Task SynchronizeAssetIdentitySequenceAsync(
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT setval(
                pg_get_serial_sequence('"Assets"', 'AssetId'),
                COALESCE(
                    (SELECT MAX("AssetId") FROM "Assets"),
                    1
                ),
                EXISTS(
                    SELECT 1 FROM "Assets"
                )
            );
            """;

        await _dbContext.Database.ExecuteSqlRawAsync(
            sql,
            cancellationToken);
    }

    /// <summary>
    /// Converts one legacy JSON record into its correct derived asset type.
    /// </summary>
    private static Asset CreateAssetFromJson(
        JsonElement element,
        IReadOnlyDictionary<string, Office> offices)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException(
                "Every legacy asset must be a JSON object.");
        }

        string discriminator = ReadRequiredString(element, "$type");
        string brand = ReadRequiredString(element, "Brand");
        string model = ReadRequiredString(element, "Model");
        string officeName = ReadRequiredString(element, "Office");
        string assetType = ReadRequiredString(element, "AssetType");
        string currencyCode = ReadRequiredString(element, "CurrencyCode");

        if (!element.TryGetProperty(
                "AssetId",
                out JsonElement idElement) ||
            !idElement.TryGetInt32(out int assetId) ||
            assetId <= 0)
        {
            throw new InvalidDataException(
                "Every asset must have a positive integer AssetId.");
        }

        if (!element.TryGetProperty(
                "PurchaseDate",
                out JsonElement dateElement) ||
            !dateElement.TryGetDateTime(out DateTime purchaseDate))
        {
            throw new InvalidDataException(
                $"Asset {assetId} has an invalid PurchaseDate.");
        }

        if (!element.TryGetProperty(
                "PriceUSD",
                out JsonElement usdElement) ||
            !usdElement.TryGetDecimal(out decimal priceUsd) ||
            priceUsd < 0)
        {
            throw new InvalidDataException(
                $"Asset {assetId} has an invalid or negative PriceUSD.");
        }

        if (!element.TryGetProperty(
                "PriceLocal",
                out JsonElement localElement) ||
            !localElement.TryGetDecimal(out decimal priceLocal) ||
            priceLocal < 0)
        {
            throw new InvalidDataException(
                $"Asset {assetId} has an invalid or negative PriceLocal.");
        }

        if (!offices.TryGetValue(
                officeName,
                out Office? office))
        {
            throw new InvalidDataException(
                $"Asset {assetId} refers to unknown office '{officeName}'.");
        }

        if (office.Currency is null)
        {
            throw new InvalidDataException(
                $"Office '{officeName}' has no associated currency.");
        }

        if (!string.Equals(
                office.Currency.Code,
                currencyCode,
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException(
                $"Asset {assetId} currency '{currencyCode}' does not match " +
                $"office '{officeName}' currency '{office.Currency.Code}'.");
        }

        Asset asset = discriminator switch
        {
            "Computer" => new Computer(
                brand,
                model,
                purchaseDate,
                priceUsd,
                officeName,
                assetType),

            "MobilePhone" => new MobilePhone(
                brand,
                model,
                purchaseDate,
                priceUsd,
                officeName,
                assetType),

            _ => throw new InvalidDataException(
                $"Asset {assetId} has unsupported subtype '{discriminator}'.")
        };

        string expectedAssetType = asset switch
        {
            Computer => "Computer",
            MobilePhone => "Mobile Phone",
            _ => throw new InvalidDataException(
                $"Asset {assetId} has an unsupported model type.")
        };

        if (!string.Equals(
                assetType,
                expectedAssetType,
                StringComparison.Ordinal))
        {
            throw new InvalidDataException(
                $"Asset {assetId} AssetType does not match its subtype.");
        }

        // Preserve original IDs and historical purchase prices.
        // Never recalculate historical local prices using current exchange rates.
        asset.AssetId = assetId;
        asset.PriceUSD = priceUsd;
        asset.PriceLocal = priceLocal;

        asset.AssetCategory = asset.GetAssetCategory();
        asset.PurchaseCurrencyId = office.CurrencyId;
        asset.ExchangeRateId = null;

        // These fields were not present in the original JSON records.
        asset.SerialNumber = null;
        asset.WarrantyExpirationDate = null;

        return asset;
    }

    private static string ReadRequiredString(
        JsonElement element,
        string propertyName)
    {
        if (!element.TryGetProperty(
                propertyName,
                out JsonElement property) ||
            property.ValueKind != JsonValueKind.String)
        {
            throw new InvalidDataException(
                $"Required JSON property is missing or invalid: {propertyName}.");
        }

        string? value = property.GetString();

        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidDataException(
                $"JSON property '{propertyName}' cannot be empty.");
        }

        return value.Trim();
    }

    /// <summary>
    /// Compares the imported source record with an existing database record.
    /// IsActive is deliberately not compared: an archived asset remains
    /// a previously imported asset.
    /// </summary>
    private static bool AssetsMatch(Asset source, Asset existing)
    {
        return source.GetType() == existing.GetType()
            && source.AssetId == existing.AssetId
            && source.Brand == existing.Brand
            && source.Model == existing.Model
            && source.PurchaseDate.Date == existing.PurchaseDate.Date
            && source.PriceUSD == existing.PriceUSD
            && source.PriceLocal == existing.PriceLocal
            && source.Office == existing.Office
            && source.AssetType == existing.AssetType
            && source.AssetCategory == existing.AssetCategory
            && source.PurchaseCurrencyId == existing.PurchaseCurrencyId
            && source.SerialNumber == existing.SerialNumber
            && source.WarrantyExpirationDate == existing.WarrantyExpirationDate;
    }
}

/// <summary>
/// Result returned by the legacy JSON import operation.
/// </summary>
public sealed record LegacyAssetImportResult(
    bool AlreadyImported,
    int ImportedCount,
    int SourceAssetCount,
    string SourcePath,
    string Sha256);
