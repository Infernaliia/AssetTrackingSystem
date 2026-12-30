namespace AssetTrackingSystem.Models;

public sealed class Office
{
    public int OfficeId { get; set; }

    public string OfficeName { get; set; } = string.Empty;

    public string Country { get; set; } = string.Empty;

    public int CurrencyId { get; set; }

    public string? AddressLine1 { get; set; }

    public string? AddressLine2 { get; set; }

    public string? City { get; set; }

    public string? PostalCode { get; set; }

    public string? Phone { get; set; }

    public string? Email { get; set; }

    public bool IsActive { get; set; } = true;

    public Currency Currency { get; set; } = null!;

    // Asset.Office remains the legacy office-name value and is mapped as a foreign key
    // to Office.OfficeName. This avoids breaking the existing JSON/application model.
    public ICollection<Asset> Assets { get; set; } = new List<Asset>();
}
