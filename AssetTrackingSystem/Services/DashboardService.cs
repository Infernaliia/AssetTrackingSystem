using AssetTrackingSystem.Data;
using Microsoft.EntityFrameworkCore;

namespace AssetTrackingSystem.Services;

public sealed class DashboardService
{
    private const int AssetLifetimeYears = 3;
    private const int ExpirationWarningMonths = 6;

    private readonly ApplicationDbContext _dbContext;

    public DashboardService(ApplicationDbContext dbContext)
    {
        _dbContext = dbContext ??
            throw new ArgumentNullException(nameof(dbContext));
    }

    public async Task<DashboardStatistics> GetStatisticsAsync(
        CancellationToken cancellationToken = default)
    {
        DateTime today = DateTime.Today;
        DateTime expirationWindowEnd =
            today.AddMonths(ExpirationWarningMonths);

        // Query active assets from PostgreSQL.
        // The global IsActive query filter excludes archived assets.
        var activeAssets = await _dbContext.Assets
            .AsNoTracking()
            .Select(asset => new
            {
                asset.AssetId,
                asset.PurchaseDate,
                asset.PriceUSD,
                asset.AssetType
            })
            .ToListAsync(cancellationToken);

        int activeAssetCount = activeAssets.Count;

        // Count archived assets separately.
        int archivedAssetCount =
            await _dbContext.Assets
                .IgnoreQueryFilters()
                .AsNoTracking()
                .CountAsync(
                    asset => !asset.IsActive,
                    cancellationToken);

        // Total assets includes active and archived records.
        int totalAssetCount =
            activeAssetCount + archivedAssetCount;

        // Count all employees and active employees separately.
        int totalEmployeeCount =
            await _dbContext.Employees
                .AsNoTracking()
                .CountAsync(cancellationToken);

        int activeEmployeeCount =
            await _dbContext.Employees
                .AsNoTracking()
                .CountAsync(
                    employee => employee.IsActive,
                    cancellationToken);

        // All active asset purchase prices are stored in USD.
        // This avoids adding amounts denominated in different currencies.
        decimal totalCompanyAssetValueUsd =
            activeAssets.Sum(asset => asset.PriceUSD);

        // Calculate expected end-of-life using the existing
        // three-year asset lifecycle.
        int assetsCloseToExpiration = activeAssets.Count(asset =>
        {
            DateTime endOfLife =
                asset.PurchaseDate.Date.AddYears(AssetLifetimeYears);

            return endOfLife >= today &&
                   endOfLife <= expirationWindowEnd;
        });

        // Report already expired assets separately.
        int expiredAssets = activeAssets.Count(asset =>
        {
            DateTime endOfLife =
                asset.PurchaseDate.Date.AddYears(AssetLifetimeYears);

            return endOfLife < today;
        });

        // Count distinct assets with an active assignment.
        // Inactive employees and archived assets are excluded.
        int assetsAssignedToEmployees =
            await _dbContext.AssetAssignments
                .AsNoTracking()
                .Where(assignment =>
                    assignment.ReturnedAt == null &&
                    assignment.Asset.IsActive &&
                    assignment.Employee.IsActive)
                .Select(assignment => assignment.AssetId)
                .Distinct()
                .CountAsync(cancellationToken);

        // Group the active inventory by asset type.
        List<AssetTypeStatistic> assetTypeBreakdown =
            activeAssets
                .GroupBy(asset =>
                    string.IsNullOrWhiteSpace(asset.AssetType)
                        ? "Unspecified"
                        : asset.AssetType.Trim(),
                    StringComparer.OrdinalIgnoreCase)
                .Select(group => new AssetTypeStatistic(
                    group.Key,
                    group.Count()))
                .OrderByDescending(item => item.AssetCount)
                .ThenBy(
                    item => item.AssetType,
                    StringComparer.OrdinalIgnoreCase)
                .ToList();

        // Return every tied most-common asset type.
        int mostCommonAssetTypeCount =
            assetTypeBreakdown.Count == 0
                ? 0
                : assetTypeBreakdown[0].AssetCount;

        IReadOnlyList<string> mostCommonAssetTypes =
            assetTypeBreakdown
                .Where(item =>
                    item.AssetCount == mostCommonAssetTypeCount)
                .Select(item => item.AssetType)
                .ToArray();

        return new DashboardStatistics(
            ReportDate: DateOnly.FromDateTime(today),
            TotalAssets: totalAssetCount,
            ActiveAssets: activeAssetCount,
            ArchivedAssets: archivedAssetCount,
            TotalEmployees: totalEmployeeCount,
            ActiveEmployees: activeEmployeeCount,
            TotalCompanyAssetValueUsd: totalCompanyAssetValueUsd,
            AssetsCloseToExpiration: assetsCloseToExpiration,
            ExpiredAssets: expiredAssets,
            AssetsAssignedToEmployees: assetsAssignedToEmployees,
            MostCommonAssetTypes: mostCommonAssetTypes,
            MostCommonAssetTypeCount: mostCommonAssetTypeCount,
            AssetTypeBreakdown: assetTypeBreakdown);
    }
}

public sealed record DashboardStatistics(
    DateOnly ReportDate,
    int TotalAssets,
    int ActiveAssets,
    int ArchivedAssets,
    int TotalEmployees,
    int ActiveEmployees,
    decimal TotalCompanyAssetValueUsd,
    int AssetsCloseToExpiration,
    int ExpiredAssets,
    int AssetsAssignedToEmployees,
    IReadOnlyList<string> MostCommonAssetTypes,
    int MostCommonAssetTypeCount,
    IReadOnlyList<AssetTypeStatistic> AssetTypeBreakdown);

public sealed record AssetTypeStatistic(
    string AssetType,
    int AssetCount);