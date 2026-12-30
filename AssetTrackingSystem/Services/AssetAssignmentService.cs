
using System.Text.Json;
using AssetTrackingSystem.Data;
using AssetTrackingSystem.Models;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace AssetTrackingSystem.Services;

/// <summary>
/// Manages asset assignment, return and reassignment operations.
/// All state changes and their audit records are committed transactionally.
/// </summary>
public sealed class AssetAssignmentService
{
    private readonly ApplicationDbContext _dbContext;

    public AssetAssignmentService(ApplicationDbContext dbContext)
    {
        _dbContext = dbContext ??
            throw new ArgumentNullException(nameof(dbContext));
    }

    /// <summary>
    /// Assigns an active asset to an active employee.
    /// An asset can have only one active assignment at a time.
    /// </summary>
    public async Task<AssetAssignment> AssignAsync(
        int assetId,
        int employeeId,
        string? notes = null,
        CancellationToken cancellationToken = default)
    {
        ValidateId(assetId, nameof(assetId));
        ValidateId(employeeId, nameof(employeeId));

        notes = ValidateNotes(notes);

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                cancellationToken);

        try
        {
            Asset asset = await GetActiveAssetAsync(
                assetId,
                cancellationToken);

            Employee employee = await GetActiveEmployeeAsync(
                employeeId,
                cancellationToken);

            bool alreadyAssigned = await _dbContext.AssetAssignments
                .AnyAsync(
                    assignment =>
                        assignment.AssetId == assetId &&
                        assignment.ReturnedAt == null,
                    cancellationToken);

            if (alreadyAssigned)
            {
                throw new InvalidOperationException(
                    $"Asset {assetId} already has an active assignment. " +
                    "Return it or reassign it before assigning it again.");
            }

            var assignment = new AssetAssignment
            {
                AssetId = asset.AssetId,
                EmployeeId = employee.EmployeeId,
                AssignedAt = DateTimeOffset.UtcNow,
                Notes = notes,
                Asset = asset,
                Employee = employee
            };

            _dbContext.AssetAssignments.Add(assignment);

            await _dbContext.SaveChangesAsync(cancellationToken);

            string newSnapshot = SerializeAssignment(assignment);

            _dbContext.AssetAuditLogs.Add(
                CreateAuditEntry(
                    asset.AssetId,
                    "Assigned",
                    oldValues: null,
                    newValues: newSnapshot));

            await _dbContext.SaveChangesAsync(cancellationToken);

            await transaction.CommitAsync(cancellationToken);

            return assignment;
        }
        catch (DbUpdateException exception)
            when (IsUniqueViolation(exception))
        {
            await transaction.RollbackAsync(CancellationToken.None);

            throw new InvalidOperationException(
                $"Asset {assetId} was assigned concurrently. " +
                "Only one active assignment per asset is permitted.",
                exception);
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    /// <summary>
    /// Returns an asset from its currently assigned employee.
    /// The original assignment remains in the database.
    /// </summary>
    public async Task<AssetAssignment> ReturnAsync(
        int assetId,
        CancellationToken cancellationToken = default)
    {
        ValidateId(assetId, nameof(assetId));

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                cancellationToken);

        try
        {
            AssetAssignment assignment =
                await GetActiveAssignmentForAssetAsync(
                    assetId,
                    cancellationToken);

            string oldSnapshot =
                SerializeAssignment(assignment);

            DateTimeOffset returnedAt = DateTimeOffset.UtcNow;

            // Protect against minor clock adjustments.
            if (returnedAt < assignment.AssignedAt)
            {
                returnedAt = assignment.AssignedAt;
            }

            assignment.ReturnedAt = returnedAt;

            string newSnapshot =
                SerializeAssignment(assignment);

            _dbContext.AssetAuditLogs.Add(
                CreateAuditEntry(
                    assetId,
                    "Returned",
                    oldSnapshot,
                    newSnapshot));

            await _dbContext.SaveChangesAsync(cancellationToken);

            await transaction.CommitAsync(cancellationToken);

            return assignment;
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    /// <summary>
    /// Reassigns an asset to another active employee.
    ///
    /// The previous assignment is closed and a new assignment is created.
    /// Both operations and the audit record are committed together.
    /// </summary>
    public async Task<AssetAssignment> ReassignAsync(
        int assetId,
        int newEmployeeId,
        string? notes = null,
        CancellationToken cancellationToken = default)
    {
        ValidateId(assetId, nameof(assetId));
        ValidateId(newEmployeeId, nameof(newEmployeeId));

        notes = ValidateNotes(notes);

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                cancellationToken);

        try
        {
            AssetAssignment previousAssignment =
                await GetActiveAssignmentForAssetAsync(
                    assetId,
                    cancellationToken);

            Employee newEmployee =
                await GetActiveEmployeeAsync(
                    newEmployeeId,
                    cancellationToken);

            if (previousAssignment.EmployeeId == newEmployeeId)
            {
                throw new InvalidOperationException(
                    "The asset is already assigned to this employee.");
            }

            string oldSnapshot =
                SerializeAssignment(previousAssignment);

            DateTimeOffset transitionTime = DateTimeOffset.UtcNow;

            if (transitionTime < previousAssignment.AssignedAt)
            {
                transitionTime = previousAssignment.AssignedAt;
            }

            // Close the previous assignment first.
            // This releases the PostgreSQL partial unique index.
            previousAssignment.ReturnedAt = transitionTime;

            await _dbContext.SaveChangesAsync(cancellationToken);

            // Create the new active assignment.
            AssetAssignment newAssignment = new()
            {
                AssetId = previousAssignment.AssetId,
                EmployeeId = newEmployee.EmployeeId,
                AssignedAt = transitionTime,
                ReturnedAt = null,
                Notes = notes,
                Asset = previousAssignment.Asset,
                Employee = newEmployee
            };

            _dbContext.AssetAssignments.Add(newAssignment);

            await _dbContext.SaveChangesAsync(cancellationToken);

            string newSnapshot =
                SerializeAssignment(newAssignment);

            _dbContext.AssetAuditLogs.Add(
                CreateAuditEntry(
                    assetId,
                    "Reassigned",
                    oldSnapshot,
                    newSnapshot));

            await _dbContext.SaveChangesAsync(cancellationToken);

            await transaction.CommitAsync(cancellationToken);

            return newAssignment;
        }
        catch (DbUpdateException exception)
            when (IsUniqueViolation(exception))
        {
            await transaction.RollbackAsync(CancellationToken.None);

            throw new InvalidOperationException(
                $"Asset {assetId} could not be reassigned because " +
                "another active assignment already exists.",
                exception);
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    /// <summary>
    /// Returns the active assignment for a particular asset.
    /// </summary>
    public async Task<AssetAssignment?> GetCurrentAssignmentForAssetAsync(
        int assetId,
        CancellationToken cancellationToken = default)
    {
        ValidateId(assetId, nameof(assetId));

        return await _dbContext.AssetAssignments
            .AsNoTracking()
            .Where(assignment =>
                assignment.AssetId == assetId &&
                assignment.ReturnedAt == null)
            .Include(assignment => assignment.Asset)
                .ThenInclude(asset => asset.PurchaseCurrency)
            .Include(assignment => assignment.Employee)
            .FirstOrDefaultAsync(cancellationToken);
    }

    /// <summary>
    /// Returns all current assignments for active inventory assets.
    /// </summary>
    public async Task<List<AssetAssignment>> GetAllCurrentAsync(
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.AssetAssignments
            .AsNoTracking()
            .Where(assignment => assignment.ReturnedAt == null)
            .Include(assignment => assignment.Asset)
                .ThenInclude(asset => asset.PurchaseCurrency)
            .Include(assignment => assignment.Employee)
            .OrderBy(assignment => assignment.Employee.FullName)
            .ThenBy(assignment => assignment.Asset.Brand)
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Returns current assets assigned to an employee.
    /// </summary>
    public async Task<List<AssetAssignment>> GetCurrentForEmployeeAsync(
        int employeeId,
        CancellationToken cancellationToken = default)
    {
        ValidateId(employeeId, nameof(employeeId));

        return await _dbContext.AssetAssignments
            .AsNoTracking()
            .Where(assignment =>
                assignment.EmployeeId == employeeId &&
                assignment.ReturnedAt == null)
            .Include(assignment => assignment.Asset)
                .ThenInclude(asset => asset.PurchaseCurrency)
            .Include(assignment => assignment.Employee)
            .OrderByDescending(assignment => assignment.AssignedAt)
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Returns complete assignment history for an employee,
    /// including records linked to archived assets.
    /// </summary>
    public async Task<List<AssetAssignment>> GetHistoryForEmployeeAsync(
        int employeeId,
        CancellationToken cancellationToken = default)
    {
        ValidateId(employeeId, nameof(employeeId));

        return await _dbContext.AssetAssignments
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(assignment => assignment.EmployeeId == employeeId)
            .Include(assignment => assignment.Asset)
                .ThenInclude(asset => asset.PurchaseCurrency)
            .Include(assignment => assignment.Employee)
            .OrderByDescending(assignment => assignment.AssignedAt)
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Returns complete assignment history for an asset,
    /// including previous employees and returned assignments.
    /// </summary>
    public async Task<List<AssetAssignment>> GetHistoryForAssetAsync(
        int assetId,
        CancellationToken cancellationToken = default)
    {
        ValidateId(assetId, nameof(assetId));

        return await _dbContext.AssetAssignments
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(assignment => assignment.AssetId == assetId)
            .Include(assignment => assignment.Asset)
                .ThenInclude(asset => asset.PurchaseCurrency)
            .Include(assignment => assignment.Employee)
            .OrderByDescending(assignment => assignment.AssignedAt)
            .ToListAsync(cancellationToken);
    }

    private async Task<Asset> GetActiveAssetAsync(
        int assetId,
        CancellationToken cancellationToken)
    {
        Asset? asset = await _dbContext.Assets
            .Include(item => item.PurchaseCurrency)
            .FirstOrDefaultAsync(
                item => item.AssetId == assetId,
                cancellationToken);

        if (asset is null || !asset.IsActive)
        {
            throw new KeyNotFoundException(
                $"Active asset {assetId} was not found.");
        }

        return asset;
    }

    private async Task<Employee> GetActiveEmployeeAsync(
        int employeeId,
        CancellationToken cancellationToken)
    {
        Employee? employee = await _dbContext.Employees
            .FirstOrDefaultAsync(
                item =>
                    item.EmployeeId == employeeId &&
                    item.IsActive,
                cancellationToken);

        if (employee is null)
        {
            throw new KeyNotFoundException(
                $"Active employee {employeeId} was not found.");
        }

        return employee;
    }

    private async Task<AssetAssignment> GetActiveAssignmentForAssetAsync(
        int assetId,
        CancellationToken cancellationToken)
    {
        AssetAssignment? assignment =
            await _dbContext.AssetAssignments
                .Include(item => item.Asset)
                    .ThenInclude(asset => asset.PurchaseCurrency)
                .Include(item => item.Employee)
                .FirstOrDefaultAsync(
                    item =>
                        item.AssetId == assetId &&
                        item.ReturnedAt == null,
                    cancellationToken);

        if (assignment is null)
        {
            throw new InvalidOperationException(
                $"Asset {assetId} does not have an active assignment.");
        }

        return assignment;
    }

    private static string? ValidateNotes(string? notes)
    {
        if (string.IsNullOrWhiteSpace(notes))
        {
            return null;
        }

        string normalized = notes.Trim();

        if (normalized.Length > 1000)
        {
            throw new ArgumentException(
                "Assignment notes cannot exceed 1000 characters.",
                nameof(notes));
        }

        return normalized;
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

    private static AssetAuditLog CreateAuditEntry(
        int assetId,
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
            AssetId = assetId,
            Action = action,
            ChangedAt = DateTimeOffset.UtcNow,
            ChangedBy = changedBy,
            OldValuesJson = oldValues,
            NewValuesJson = newValues
        };
    }

    private static string SerializeAssignment(
        AssetAssignment assignment)
    {
        var snapshot = new
        {
            assignment.AssetAssignmentId,
            assignment.AssetId,
            assignment.EmployeeId,
            EmployeeName = assignment.Employee?.FullName,
            EmployeeEmail = assignment.Employee?.Email,
            AssetBrand = assignment.Asset?.Brand,
            AssetModel = assignment.Asset?.Model,
            AssetType = assignment.Asset?.AssetType,
            assignment.AssignedAt,
            assignment.ReturnedAt,
            assignment.Notes
        };

        return JsonSerializer.Serialize(snapshot);
    }

    private static bool IsUniqueViolation(
        DbUpdateException exception)
    {
        Exception? current = exception;

        while (current is not null)
        {
            if (current is PostgresException postgresException &&
                postgresException.SqlState ==
                PostgresErrorCodes.UniqueViolation)
            {
                return true;
            }

            current = current.InnerException;
        }

        return false;
    }
}
