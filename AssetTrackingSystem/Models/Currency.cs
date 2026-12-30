namespace AssetTrackingSystem.Models;

public sealed class Currency
{
    public int CurrencyId { get; set; }

    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string Symbol { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    public ICollection<Office> Offices { get; set; } = new List<Office>();

    public ICollection<ExchangeRate> BaseExchangeRates { get; set; } = new List<ExchangeRate>();

    public ICollection<ExchangeRate> TargetExchangeRates { get; set; } = new List<ExchangeRate>();
}
