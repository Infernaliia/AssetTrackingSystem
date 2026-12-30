
using System.Text.Json;
using AssetTrackingSystem.Data;
using AssetTrackingSystem.Models;
using Microsoft.EntityFrameworkCore;

namespace AssetTrackingSystem.Services;

public sealed class AssetService
{
    private readonly ApplicationDbContext _dbContext;

    public AssetService(ApplicationDbContext dbContext)
    {
        _dbContext = dbContext ??
            throw new ArgumentNullException(nameof(dbContext));
    }

    public async Task<List<Asset>> GetAllAsync(
    CancellationToken cancellationToken = default)
    {
        return await _dbContext.Assets
            .AsNoTracking()
            .Include(asset => asset.PurchaseCurrency)
            .Include(asset => asset.MaintenanceRecords)
            .OrderBy(asset => asset.AssetType)
            .ThenBy(asset => asset.PurchaseDate)
            .ThenBy(asset => asset.AssetId)
            .ToListAsync(cancellationToken);
    }

    public async Task<Asset?> GetByIdAsync(
    int assetId,
    CancellationToken cancellationToken = default)
    {
        if (assetId <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(assetId),
                "Asset ID must be greater than zero.");
        }

        return await _dbContext.Assets
            .AsNoTracking()
            .Include(asset => asset.PurchaseCurrency)
            .Include(asset => asset.MaintenanceRecords)
            .FirstOrDefaultAsync(
                asset => asset.AssetId == assetId,
                cancellationToken);
    }

    public async Task<Asset> CreateAsync(
        Asset asset,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(asset);

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                cancellationToken);

        try
        {
            Office office = await ValidateAssetAsync(
                asset,
                excludedAssetId: null,
                cancellationToken);

            asset.AssetId = 0;
            asset.AssetCategory = asset.GetAssetCategory();
            asset.PurchaseCurrencyId = office.CurrencyId;
            asset.ExchangeRateId = null;
            asset.IsActive = true;

            _dbContext.Assets.Add(asset);

            await _dbContext.SaveChangesAsync(cancellationToken);

            _dbContext.AssetAuditLogs.Add(
                CreateAuditEntry(
                    asset,
                    action: "Created",
                    oldValues: null,
                    newValues: SerializeSnapshot(asset)));

            await _dbContext.SaveChangesAsync(cancellationToken);

            await transaction.CommitAsync(cancellationToken);

            Asset.UpdateNextAssetId(asset.AssetId);

            return asset;
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public async Task<Asset> UpdateAsync(
        int assetId,
        Asset updatedAsset,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(updatedAsset);

        if (assetId <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(assetId),
                "Asset ID must be greater than zero.");
        }

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                cancellationToken);

        try
        {
            Asset? existingAsset = await _dbContext.Assets
                .FirstOrDefaultAsync(
                    asset => asset.AssetId == assetId,
                    cancellationToken);

            if (existingAsset is null)
            {
                throw new KeyNotFoundException(
                    $"No active asset exists with ID {assetId}.");
            }

            if (existingAsset.GetType() != updatedAsset.GetType())
            {
                throw new InvalidOperationException(
                    "An asset's subtype cannot be changed during an update.");
            }

            Office office = await ValidateAssetAsync(
                updatedAsset,
                excludedAssetId: assetId,
                cancellationToken);

            string oldValues = SerializeSnapshot(existingAsset);

            existingAsset.Brand = updatedAsset.Brand.Trim();
            existingAsset.Model = updatedAsset.Model.Trim();
            existingAsset.PurchaseDate = updatedAsset.PurchaseDate;
            existingAsset.PriceUSD = updatedAsset.PriceUSD;
            existingAsset.PriceLocal = updatedAsset.PriceLocal;
            existingAsset.Office = updatedAsset.Office.Trim();
            existingAsset.AssetType = updatedAsset.AssetType;
            existingAsset.AssetCategory = updatedAsset.GetAssetCategory();
            existingAsset.SerialNumber = updatedAsset.SerialNumber;
            existingAsset.WarrantyExpirationDate =
                updatedAsset.WarrantyExpirationDate;

            existingAsset.PurchaseCurrencyId = office.CurrencyId;
            existingAsset.ExchangeRateId = null;

            string newValues = SerializeSnapshot(existingAsset);

            _dbContext.AssetAuditLogs.Add(
                CreateAuditEntry(
                    existingAsset,
                    action: "Updated",
                    oldValues: oldValues,
                    newValues: newValues));

            await _dbContext.SaveChangesAsync(cancellationToken);

            await transaction.CommitAsync(cancellationToken);

            return existingAsset;
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    /// <summary>
    /// Performs a logical deletion. The asset and its related history
    /// remain in the database, but the asset disappears from active queries.
    /// </summary>
    public async Task DeleteAsync(
        int assetId,
        CancellationToken cancellationToken = default)
    {
        if (assetId <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(assetId),
                "Asset ID must be greater than zero.");
        }

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                cancellationToken);

        try
        {
            Asset? asset = await _dbContext.Assets
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    item => item.AssetId == assetId,
                    cancellationToken);

            if (asset is null)
            {
                throw new KeyNotFoundException(
                    $"No asset exists with ID {assetId}.");
            }

            if (!asset.IsActive)
            {
                throw new InvalidOperationException(
                    $"Asset {assetId} has already been archived.");
            }

            bool hasActiveAssignment =
                await _dbContext.AssetAssignments.AnyAsync(
                    assignment =>
                        assignment.AssetId == assetId &&
                        assignment.ReturnedAt == null,
                    cancellationToken);

            if (hasActiveAssignment)
            {
                throw new InvalidOperationException(
                    "The asset cannot be archived while it is assigned. " +
                    "Return the asset first.");
            }

            string oldValues = SerializeSnapshot(asset);

            asset.IsActive = false;

            string newValues = SerializeSnapshot(asset);

            _dbContext.AssetAuditLogs.Add(
                CreateAuditEntry(
                    asset,
                    action: "Archived",
                    oldValues: oldValues,
                    newValues: newValues));

            await _dbContext.SaveChangesAsync(cancellationToken);

            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    private async Task<Office> ValidateAssetAsync(
        Asset asset,
        int? excludedAssetId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(asset.Brand) ||
            asset.Brand.Trim().Length > 100)
        {
            throw new ArgumentException(
                "Brand must contain between 1 and 100 characters.");
        }

        if (string.IsNullOrWhiteSpace(asset.Model) ||
            asset.Model.Trim().Length > 120)
        {
            throw new ArgumentException(
                "Model must contain between 1 and 120 characters.");
        }

        if (asset.PurchaseDate == default ||
            asset.PurchaseDate.Date > DateTime.Today)
        {
            throw new ArgumentException(
                "Purchase date must be valid and cannot be in the future.");
        }

        if (asset.PriceUSD < 0 ||
            asset.PriceLocal < 0 ||
            asset.PriceUSD > 9999999999999999.99m ||
            asset.PriceLocal > 99999999999999.9999m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(asset),
                "Purchase price is negative or exceeds the supported database precision.");
        }

        string expectedAssetType = asset switch
        {
            Computer => "Computer",
            MobilePhone => "Mobile Phone",
            _ => throw new ArgumentException(
                "Unsupported asset subtype.")
        };

        if (!string.Equals(
                asset.AssetType,
                expectedAssetType,
                StringComparison.Ordinal))
        {
            throw new ArgumentException(
                $"Asset type must be '{expectedAssetType}'.");
        }

        string officeName = asset.Office?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(officeName) ||
            officeName.Length > 100)
        {
            throw new ArgumentException(
                "A valid office name is required.");
        }

        Office? office = await _dbContext.Offices
            .FirstOrDefaultAsync(
                item => item.OfficeName == officeName &&
                        item.IsActive,
                cancellationToken);

        if (office is null)
        {
            throw new ArgumentException(
                $"Office '{officeName}' does not exist or is inactive.");
        }

        if (asset.WarrantyExpirationDate.HasValue &&
            asset.WarrantyExpirationDate.Value <
            DateOnly.FromDateTime(asset.PurchaseDate))
        {
            throw new ArgumentException(
                "Warranty expiration cannot be before the purchase date.");
        }

        string? serialNumber = string.IsNullOrWhiteSpace(asset.SerialNumber)
            ? null
            : asset.SerialNumber.Trim();

        if (serialNumber?.Length > 100)
        {
            throw new ArgumentException(
                "Serial number cannot exceed 100 characters.");
        }

        if (serialNumber is not null)
        {
            bool serialAlreadyExists =
                await _dbContext.Assets
                    .IgnoreQueryFilters()
                    .AnyAsync(
                        item =>
                            item.SerialNumber == serialNumber &&
                            (!excludedAssetId.HasValue ||
                             item.AssetId != excludedAssetId.Value),
                        cancellationToken);

            if (serialAlreadyExists)
            {
                throw new InvalidOperationException(
                    $"Serial number '{serialNumber}' is already registered.");
            }
        }

        asset.Brand = asset.Brand.Trim();
        asset.Model = asset.Model.Trim();
        asset.Office = officeName;
        asset.SerialNumber = serialNumber;

        return office;
    }

    private static AssetAuditLog CreateAuditEntry(
        Asset asset,
        string action,
        string? oldValues,
        string? newValues)
    {
        string changedBy = Environment.UserName;

        if (string.IsNullOrWhiteSpace(changedBy))
        {
            changedBy = "application";
        }

        if (changedBy.Length > 160)
        {
            changedBy = changedBy[..160];
        }

        return new AssetAuditLog
        {
            AssetId = asset.AssetId,
            Action = action,
            ChangedAt = DateTimeOffset.UtcNow,
            ChangedBy = changedBy,
            OldValuesJson = oldValues,
            NewValuesJson = newValues
        };
    }

    private static string SerializeSnapshot(Asset asset)
    {
        var snapshot = new
        {
            asset.AssetId,
            Subtype = asset.GetType().Name,
            asset.AssetType,
            AssetCategory = asset.GetAssetCategory(),
            asset.Brand,
            asset.Model,
            asset.PurchaseDate,
            asset.PriceUSD,
            asset.PriceLocal,
            asset.Office,
            asset.PurchaseCurrencyId,
            CurrencyCode = asset.CurrencyCode,
            asset.SerialNumber,
            asset.WarrantyExpirationDate,
            asset.IsActive
        };

        return JsonSerializer.Serialize(snapshot);
    }
}
