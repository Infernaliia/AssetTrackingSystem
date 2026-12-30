using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Text.Json.Serialization;

namespace AssetTrackingSystem.Models;

public abstract partial class Asset
{
    protected Asset()
    {
        Brand = string.Empty;
        Model = string.Empty;
        PurchaseDate = DateTime.Today;
        Office = string.Empty;
        AssetType = string.Empty;
    }

    public string AssetCategory { get; set; } = "Unspecified";

    public string? SerialNumber { get; set; }

    public DateOnly? WarrantyExpirationDate { get; set; }

    [JsonIgnore]
    public bool IsActive { get; set; } = true;

    public int PurchaseCurrencyId { get; set; }

    public int? ExchangeRateId { get; set; }

    [JsonIgnore]
    public Currency? PurchaseCurrency { get; set; }

    [JsonIgnore]
    public ExchangeRate? AppliedExchangeRate { get; set; }

    [JsonIgnore]
    public ICollection<AssetAssignment> Assignments { get; set; }
        = new List<AssetAssignment>();

    [JsonIgnore]
    public ICollection<MaintenanceRecord> MaintenanceRecords { get; set; }
        = new List<MaintenanceRecord>();

    [JsonIgnore]
    public ICollection<AssetAuditLog> AuditEntries { get; set; }
        = new List<AssetAuditLog>();

    // ========================================================
    // MAINTENANCE INFORMATION
    // ========================================================

    // These are calculated from the most recent maintenance
    // record. They are not stored as duplicate database columns.

    [NotMapped]
    [JsonIgnore]
    public DateOnly? LastMaintenanceDate =>
        GetLatestMaintenanceRecord()?.MaintenanceDate;

    [NotMapped]
    [JsonIgnore]
    public DateOnly? NextMaintenanceDate =>
        GetLatestMaintenanceRecord()?.NextMaintenanceDate;

    [NotMapped]
    [JsonIgnore]
    public string? MaintenanceNotes =>
        GetLatestMaintenanceRecord()?.MaintenanceNotes;

    private MaintenanceRecord? GetLatestMaintenanceRecord()
    {
        return MaintenanceRecords
            .OrderByDescending(record => record.MaintenanceDate)
            .ThenByDescending(record => record.MaintenanceRecordId)
            .FirstOrDefault();
    }
}

public partial class Computer
{
    private Computer() : base()
    {
    }
}

public partial class MobilePhone
{
    private MobilePhone() : base()
    {
    }
}