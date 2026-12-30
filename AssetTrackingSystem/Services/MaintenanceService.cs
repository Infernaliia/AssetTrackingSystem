using System.Text.Json;
using AssetTrackingSystem.Data;
using AssetTrackingSystem.Models;
using Microsoft.EntityFrameworkCore;

namespace AssetTrackingSystem.Services;

/// <summary>
/// Creates and maintains asset maintenance records.
/// Maintenance history is retained even when an asset is archived.
/// </summary>
public sealed class MaintenanceService
{
    private const int MaximumDaysAhead = 3650;
    private const decimal MaximumCost = 9999999999999999.99m;

    private readonly ApplicationDbContext _dbContext;

    public MaintenanceService(ApplicationDbContext dbContext)
    {
        _dbContext = dbContext ??
            throw new ArgumentNullException(nameof(dbContext));
    }

    /// <summary>
    /// Records completed maintenance for an active asset.
    /// </summary>
    public async Task<MaintenanceRecord> CreateAsync(
        int assetId,
        DateOnly maintenanceDate,
        DateOnly? nextMaintenanceDate,
        string maintenanceType,
        string maintenanceNotes,
        decimal? cost = null,
        string? performedBy = null,
        CancellationToken cancellationToken = default)
    {
        ValidateId(assetId, nameof(assetId));

        MaintenanceInput input = ValidateInput(
            maintenanceDate,
            nextMaintenanceDate,
            maintenanceType,
            maintenanceNotes,
            cost,
            performedBy);

        Asset? asset = await _dbContext.Assets
            .FirstOrDefaultAsync(
                item => item.AssetId == assetId,
                cancellationToken);

        if (asset is null)
        {
            throw new KeyNotFoundException(
                $"Active asset {assetId} was not found. " +
                "Maintenance can only be recorded for active assets.");
        }

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                cancellationToken);

        try
        {
            MaintenanceRecord record = new()
            {
                AssetId = assetId,
                Asset = asset,
                MaintenanceDate = input.MaintenanceDate,
                NextMaintenanceDate = input.NextMaintenanceDate,
                MaintenanceType = input.MaintenanceType,
                MaintenanceNotes = input.MaintenanceNotes,
                Cost = input.Cost,
                PerformedBy = input.PerformedBy,
                CreatedAt = DateTimeOffset.UtcNow
            };

            _dbContext.MaintenanceRecords.Add(record);
            await _dbContext.SaveChangesAsync(cancellationToken);

            _dbContext.AssetAuditLogs.Add(
                CreateAuditEntry(
                    record,
                    action: "MaintenanceRecorded",
                    oldValues: null,
                    newValues: SerializeSnapshot(record)));

            await _dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return record;
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    /// <summary>
    /// Returns one record, including records associated with archived assets.
    /// </summary>
    public async Task<MaintenanceRecord?> GetByIdAsync(
        int maintenanceRecordId,
        CancellationToken cancellationToken = default)
    {
        ValidateId(maintenanceRecordId, nameof(maintenanceRecordId));

        return await _dbContext.MaintenanceRecords
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Include(record => record.Asset)
            .FirstOrDefaultAsync(
                record => record.MaintenanceRecordId == maintenanceRecordId,
                cancellationToken);
    }

    /// <summary>
    /// Updates the details of an existing maintenance record.
    /// The record remains associated with its original asset.
    /// </summary>
    public async Task<MaintenanceRecord> UpdateAsync(
        int maintenanceRecordId,
        DateOnly maintenanceDate,
        DateOnly? nextMaintenanceDate,
        string maintenanceType,
        string maintenanceNotes,
        decimal? cost = null,
        string? performedBy = null,
        CancellationToken cancellationToken = default)
    {
        ValidateId(maintenanceRecordId, nameof(maintenanceRecordId));

        MaintenanceInput input = ValidateInput(
            maintenanceDate,
            nextMaintenanceDate,
            maintenanceType,
            maintenanceNotes,
            cost,
            performedBy);

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                cancellationToken);

        try
        {
            MaintenanceRecord? record =
                await _dbContext.MaintenanceRecords
                    .IgnoreQueryFilters()
                    .Include(item => item.Asset)
                    .FirstOrDefaultAsync(
                        item => item.MaintenanceRecordId == maintenanceRecordId,
                        cancellationToken);

            if (record is null)
            {
                throw new KeyNotFoundException(
                    $"Maintenance record {maintenanceRecordId} was not found.");
            }

            string oldValues = SerializeSnapshot(record);

            record.MaintenanceDate = input.MaintenanceDate;
            record.NextMaintenanceDate = input.NextMaintenanceDate;
            record.MaintenanceType = input.MaintenanceType;
            record.MaintenanceNotes = input.MaintenanceNotes;
            record.Cost = input.Cost;
            record.PerformedBy = input.PerformedBy;

            _dbContext.AssetAuditLogs.Add(
                CreateAuditEntry(
                    record,
                    action: "MaintenanceUpdated",
                    oldValues,
                    newValues: SerializeSnapshot(record)));

            await _dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return record;
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    /// <summary>
    /// Returns the complete maintenance history for an asset, including
    /// history attached to an archived asset.
    /// </summary>
    public async Task<List<MaintenanceRecord>> GetHistoryForAssetAsync(
        int assetId,
        CancellationToken cancellationToken = default)
    {
        ValidateId(assetId, nameof(assetId));

        bool assetExists = await _dbContext.Assets
            .IgnoreQueryFilters()
            .AnyAsync(
                asset => asset.AssetId == assetId,
                cancellationToken);

        if (!assetExists)
        {
            throw new KeyNotFoundException(
                $"Asset {assetId} was not found.");
        }

        return await _dbContext.MaintenanceRecords
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(record => record.AssetId == assetId)
            .Include(record => record.Asset)
            .OrderByDescending(record => record.MaintenanceDate)
            .ThenByDescending(record => record.MaintenanceRecordId)
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Returns upcoming maintenance within the requested horizon and all
    /// overdue maintenance. Archived assets are excluded from this work list.
    /// </summary>
    public async Task<List<MaintenanceRecord>> GetUpcomingOrOverdueAsync(
        DateOnly today,
        int daysAhead = 30,
        CancellationToken cancellationToken = default)
    {
        if (today == default)
        {
            throw new ArgumentException(
                "A valid reference date is required.",
                nameof(today));
        }

        if (daysAhead < 0 || daysAhead > MaximumDaysAhead)
        {
            throw new ArgumentOutOfRangeException(
                nameof(daysAhead),
                $"Days ahead must be between 0 and {MaximumDaysAhead}.");
        }

        DateOnly throughDate;

        try
        {
            throughDate = today.AddDays(daysAhead);
        }
        catch (ArgumentOutOfRangeException)
        {
            throw new ArgumentOutOfRangeException(
                nameof(daysAhead),
                "The requested maintenance horizon exceeds the supported date range.");
        }

        return await _dbContext.MaintenanceRecords
            .AsNoTracking()
            .Where(record =>
                record.NextMaintenanceDate.HasValue &&
                record.NextMaintenanceDate.Value <= throughDate &&
                record.Asset.IsActive &&
                !_dbContext.MaintenanceRecords.Any(newer =>
                    newer.AssetId == record.AssetId &&
                    (
                        newer.MaintenanceDate > record.MaintenanceDate ||
                        (
                            newer.MaintenanceDate == record.MaintenanceDate &&
                            newer.MaintenanceRecordId > record.MaintenanceRecordId
                        )
                    )))
            .Include(record => record.Asset)
            .OrderBy(record => record.NextMaintenanceDate)
            .ThenBy(record => record.AssetId)
            .ThenBy(record => record.MaintenanceRecordId)
            .ToListAsync(cancellationToken);
    }

    private static AssetAuditLog CreateAuditEntry(
        MaintenanceRecord record,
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
            AssetId = record.AssetId,
            Action = action,
            ChangedAt = DateTimeOffset.UtcNow,
            ChangedBy = changedBy,
            OldValuesJson = oldValues,
            NewValuesJson = newValues
        };
    }

    private static string SerializeSnapshot(MaintenanceRecord record)
    {
        var snapshot = new
        {
            record.MaintenanceRecordId,
            record.AssetId,
            record.MaintenanceDate,
            record.NextMaintenanceDate,
            record.MaintenanceType,
            record.MaintenanceNotes,
            record.Cost,
            record.PerformedBy,
            record.CreatedAt
        };

        return JsonSerializer.Serialize(snapshot);
    }

    private static MaintenanceInput ValidateInput(
        DateOnly maintenanceDate,
        DateOnly? nextMaintenanceDate,
        string maintenanceType,
        string maintenanceNotes,
        decimal? cost,
        string? performedBy)
    {
        DateOnly today = DateOnly.FromDateTime(DateTime.Today);

        if (maintenanceDate == default || maintenanceDate > today)
        {
            throw new ArgumentException(
                "Maintenance date must be valid and cannot be in the future.",
                nameof(maintenanceDate));
        }

        if (nextMaintenanceDate.HasValue &&
            nextMaintenanceDate.Value < maintenanceDate)
        {
            throw new ArgumentException(
                "Next maintenance date cannot be before the maintenance date.",
                nameof(nextMaintenanceDate));
        }

        if (string.IsNullOrWhiteSpace(maintenanceType) ||
            maintenanceType.Trim().Length > 80)
        {
            throw new ArgumentException(
                "Maintenance type must contain between 1 and 80 characters.",
                nameof(maintenanceType));
        }

        if (string.IsNullOrWhiteSpace(maintenanceNotes) ||
            maintenanceNotes.Trim().Length > 4000)
        {
            throw new ArgumentException(
                "Maintenance notes must contain between 1 and 4000 characters.",
                nameof(maintenanceNotes));
        }

        if (cost.HasValue &&
            (cost.Value < 0 || cost.Value > MaximumCost ||
             decimal.Round(cost.Value, 2) != cost.Value))
        {
            throw new ArgumentOutOfRangeException(
                nameof(cost),
                "Maintenance cost must be non-negative and support at most two decimal places.");
        }

        string? normalizedPerformedBy =
            string.IsNullOrWhiteSpace(performedBy)
                ? null
                : performedBy.Trim();

        if (normalizedPerformedBy?.Length > 160)
        {
            throw new ArgumentException(
                "Performed-by value cannot exceed 160 characters.",
                nameof(performedBy));
        }

        return new MaintenanceInput(
            maintenanceDate,
            nextMaintenanceDate,
            maintenanceType.Trim(),
            maintenanceNotes.Trim(),
            cost,
            normalizedPerformedBy);
    }

    private static void ValidateId(int id, string parameterName)
    {
        if (id <= 0)
        {
            throw new ArgumentOutOfRangeException(
                parameterName,
                "ID must be greater than zero.");
        }
    }

    private sealed record MaintenanceInput(
        DateOnly MaintenanceDate,
        DateOnly? NextMaintenanceDate,
        string MaintenanceType,
        string MaintenanceNotes,
        decimal? Cost,
        string? PerformedBy);
}