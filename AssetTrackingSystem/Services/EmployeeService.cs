
using System.ComponentModel.DataAnnotations;
using AssetTrackingSystem.Data;
using AssetTrackingSystem.Models;
using Microsoft.EntityFrameworkCore;

namespace AssetTrackingSystem.Services;

/// <summary>
/// Handles employee management and employee-related asset queries.
/// Employee records are deactivated rather than physically deleted.
/// </summary>
public sealed class EmployeeService
{
    private readonly ApplicationDbContext _dbContext;

    public EmployeeService(ApplicationDbContext dbContext)
    {
        _dbContext = dbContext ??
            throw new ArgumentNullException(nameof(dbContext));
    }

    /// <summary>
    /// Returns all active employees.
    /// </summary>
    public async Task<List<Employee>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.Employees
            .AsNoTracking()
            .Where(employee => employee.IsActive)
            .OrderBy(employee => employee.FullName)
            .ThenBy(employee => employee.EmployeeId)
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Finds an employee by ID.
    /// Inactive employees are excluded unless explicitly requested.
    /// </summary>
    public async Task<Employee?> GetByIdAsync(
        int employeeId,
        bool includeInactive = false,
        CancellationToken cancellationToken = default)
    {
        ValidateEmployeeId(employeeId);

        IQueryable<Employee> query = _dbContext.Employees
            .AsNoTracking();

        if (!includeInactive)
        {
            query = query.Where(employee => employee.IsActive);
        }

        return await query.FirstOrDefaultAsync(
            employee => employee.EmployeeId == employeeId,
            cancellationToken);
    }

    /// <summary>
    /// Searches active employees by name, department or email.
    /// PostgreSQL ILIKE provides case-insensitive matching.
    /// </summary>
    public async Task<List<Employee>> SearchAsync(
        string searchTerm,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(searchTerm))
        {
            throw new ArgumentException(
                "Search term cannot be empty.",
                nameof(searchTerm));
        }

        string term = searchTerm.Trim();

        if (term.Length > 254)
        {
            throw new ArgumentException(
                "Search term cannot exceed 254 characters.",
                nameof(searchTerm));
        }

        string pattern = $"%{EscapeLikePattern(term)}%";

        return await _dbContext.Employees
            .AsNoTracking()
            .Where(employee =>
                employee.IsActive &&
                (
                    EF.Functions.ILike(employee.FullName, pattern, "\\") ||
                    EF.Functions.ILike(employee.Department, pattern, "\\") ||
                    EF.Functions.ILike(employee.Email, pattern, "\\")
                ))
            .OrderBy(employee => employee.FullName)
            .ThenBy(employee => employee.EmployeeId)
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Creates a new employee.
    /// PostgreSQL generates the EmployeeId.
    /// </summary>
    public async Task<Employee> CreateAsync(
        string fullName,
        string department,
        string email,
        CancellationToken cancellationToken = default)
    {
        EmployeeDetails details = ValidateEmployeeDetails(
            fullName,
            department,
            email);

        await EnsureEmailIsUniqueAsync(
            details.Email,
            excludedEmployeeId: null,
            cancellationToken);

        Employee employee = new Employee
        {
            FullName = details.FullName,
            Department = details.Department,
            Email = details.Email,
            IsActive = true
        };

        _dbContext.Employees.Add(employee);

        await _dbContext.SaveChangesAsync(cancellationToken);

        return employee;
    }

    /// <summary>
    /// Updates employee information without changing EmployeeId.
    /// </summary>
    public async Task<Employee> UpdateAsync(
        int employeeId,
        string fullName,
        string department,
        string email,
        CancellationToken cancellationToken = default)
    {
        ValidateEmployeeId(employeeId);

        EmployeeDetails details = ValidateEmployeeDetails(
            fullName,
            department,
            email);

        Employee? employee = await _dbContext.Employees
            .FirstOrDefaultAsync(
                existing =>
                    existing.EmployeeId == employeeId &&
                    existing.IsActive,
                cancellationToken);

        if (employee is null)
        {
            throw new KeyNotFoundException(
                $"No active employee exists with ID {employeeId}.");
        }

        await EnsureEmailIsUniqueAsync(
            details.Email,
            excludedEmployeeId: employeeId,
            cancellationToken);

        employee.FullName = details.FullName;
        employee.Department = details.Department;
        employee.Email = details.Email;

        await _dbContext.SaveChangesAsync(cancellationToken);

        return employee;
    }

    /// <summary>
    /// Deactivates an employee without deleting their record.
    /// An employee with an active asset assignment cannot be deactivated.
    /// </summary>
    public async Task DeactivateAsync(
        int employeeId,
        CancellationToken cancellationToken = default)
    {
        ValidateEmployeeId(employeeId);

        Employee? employee = await _dbContext.Employees
            .FirstOrDefaultAsync(
                existing => existing.EmployeeId == employeeId,
                cancellationToken);

        if (employee is null)
        {
            throw new KeyNotFoundException(
                $"No employee exists with ID {employeeId}.");
        }

        if (!employee.IsActive)
        {
            throw new InvalidOperationException(
                $"Employee {employeeId} is already inactive.");
        }

        bool hasActiveAssignments =
            await _dbContext.AssetAssignments
                .AnyAsync(
                    assignment =>
                        assignment.EmployeeId == employeeId &&
                        assignment.ReturnedAt == null,
                    cancellationToken);

        if (hasActiveAssignments)
        {
            throw new InvalidOperationException(
                "The employee cannot be deactivated while assets are assigned. " +
                "Return or reassign all currently assigned assets first.");
        }

        employee.IsActive = false;

        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Reactivates a previously deactivated employee.
    /// Previous assignment history is retained.
    /// </summary>
    public async Task<Employee> ReactivateAsync(
        int employeeId,
        CancellationToken cancellationToken = default)
    {
        ValidateEmployeeId(employeeId);

        Employee? employee = await _dbContext.Employees
            .FirstOrDefaultAsync(
                existing => existing.EmployeeId == employeeId,
                cancellationToken);

        if (employee is null)
        {
            throw new KeyNotFoundException(
                $"No employee exists with ID {employeeId}.");
        }

        if (employee.IsActive)
        {
            throw new InvalidOperationException(
                $"Employee {employeeId} is already active.");
        }

        employee.IsActive = true;

        await _dbContext.SaveChangesAsync(cancellationToken);

        return employee;
    }

    /// <summary>
    /// Returns assets currently assigned to an employee.
    /// </summary>
    public async Task<List<AssetAssignment>> GetCurrentAssignmentsAsync(
        int employeeId,
        CancellationToken cancellationToken = default)
    {
        ValidateEmployeeId(employeeId);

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
    /// Returns the complete assignment history for an employee,
    /// including previously returned assets.
    /// </summary>
    public async Task<List<AssetAssignment>> GetAssignmentHistoryAsync(
        int employeeId,
        CancellationToken cancellationToken = default)
    {
        ValidateEmployeeId(employeeId);

        return await _dbContext.AssetAssignments
            .AsNoTracking()
            .Where(assignment => assignment.EmployeeId == employeeId)
            .Include(assignment => assignment.Asset)
                .ThenInclude(asset => asset.PurchaseCurrency)
            .Include(assignment => assignment.Employee)
            .OrderByDescending(assignment => assignment.AssignedAt)
            .ToListAsync(cancellationToken);
    }

    private async Task EnsureEmailIsUniqueAsync(
        string email,
        int? excludedEmployeeId,
        CancellationToken cancellationToken)
    {
        string normalizedEmail = email.ToLowerInvariant();

        bool alreadyExists = await _dbContext.Employees
            .AnyAsync(
                employee =>
                    employee.Email.ToLower() == normalizedEmail &&
                    (!excludedEmployeeId.HasValue ||
                     employee.EmployeeId != excludedEmployeeId.Value),
                cancellationToken);

        if (alreadyExists)
        {
            throw new InvalidOperationException(
                $"Email address '{email}' is already registered.");
        }
    }

    private static EmployeeDetails ValidateEmployeeDetails(
        string fullName,
        string department,
        string email)
    {
        if (string.IsNullOrWhiteSpace(fullName) ||
            fullName.Trim().Length > 160)
        {
            throw new ArgumentException(
                "Full name must contain between 1 and 160 characters.");
        }

        if (string.IsNullOrWhiteSpace(department) ||
            department.Trim().Length > 120)
        {
            throw new ArgumentException(
                "Department must contain between 1 and 120 characters.");
        }

        if (string.IsNullOrWhiteSpace(email))
        {
            throw new ArgumentException(
                "Email address cannot be empty.");
        }

        string normalizedEmail = email.Trim().ToLowerInvariant();

        if (normalizedEmail.Length > 254 ||
            !new EmailAddressAttribute().IsValid(normalizedEmail))
        {
            throw new ArgumentException(
                "Enter a valid email address with at most 254 characters.");
        }

        return new EmployeeDetails(
            fullName.Trim(),
            department.Trim(),
            normalizedEmail);
    }

    private static string EscapeLikePattern(string value)
    {
        return value
            .Replace("\\", "\\\\")
            .Replace("%", "\\%")
            .Replace("_", "\\_");
    }

    private static void ValidateEmployeeId(int employeeId)
    {
        if (employeeId <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(employeeId),
                "Employee ID must be greater than zero.");
        }
    }

    private sealed record EmployeeDetails(
        string FullName,
        string Department,
        string Email);
}
