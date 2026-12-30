namespace AssetTrackingSystem.Models;

public sealed class AssetAuditLog
{
    public long AssetAuditLogId { get; set; }

    public int AssetId { get; set; }

    public string Action { get; set; } = string.Empty;

    public DateTimeOffset ChangedAt { get; set; } = DateTimeOffset.UtcNow;

    public string ChangedBy { get; set; } = "system";

    // Stored as PostgreSQL jsonb. Keep sensitive credentials out of audit payloads.
    public string? OldValuesJson { get; set; }

    public string? NewValuesJson { get; set; }

    public Asset Asset { get; set; } = null!;
}
