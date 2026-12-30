namespace AssetTrackingSystem.Models;

public sealed class Employee
{
    public int EmployeeId { get; set; }

    public string FullName { get; set; } = string.Empty;

    public string Department { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    public ICollection<AssetAssignment> AssetAssignments { get; set; } = new List<AssetAssignment>();
}
