namespace AssetTrackingSystem.Models;

public sealed class MaintenanceRecord
{
    public int MaintenanceRecordId { get; set; }

    public int AssetId { get; set; }

    public DateOnly MaintenanceDate { get; set; }

    public DateOnly? NextMaintenanceDate { get; set; }

    public string MaintenanceType { get; set; } = "General";

    public string MaintenanceNotes { get; set; } = string.Empty;

    public decimal? Cost { get; set; }

    public string? PerformedBy { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public Asset Asset { get; set; } = null!;
}
