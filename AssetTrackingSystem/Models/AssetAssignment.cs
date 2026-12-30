namespace AssetTrackingSystem.Models;

public sealed class AssetAssignment
{
    public int AssetAssignmentId { get; set; }

    public int AssetId { get; set; }

    public int EmployeeId { get; set; }

    public DateTimeOffset AssignedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset? ReturnedAt { get; set; }

    public string? Notes { get; set; }

    public Asset Asset { get; set; } = null!;

    public Employee Employee { get; set; } = null!;
}
