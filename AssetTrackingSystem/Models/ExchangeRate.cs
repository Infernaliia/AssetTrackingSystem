namespace AssetTrackingSystem.Models;

public sealed class ExchangeRate
{
    public int ExchangeRateId { get; set; }

    public int BaseCurrencyId { get; set; }

    public int TargetCurrencyId { get; set; }

    public decimal Rate { get; set; }

    public DateOnly EffectiveDate { get; set; }

    public DateTimeOffset RetrievedAt { get; set; } = DateTimeOffset.UtcNow;

    public string Source { get; set; } = string.Empty;

    public Currency BaseCurrency { get; set; } = null!;

    public Currency TargetCurrency { get; set; } = null!;

    public ICollection<Asset> AssetsUsingRate { get; set; } = new List<Asset>();
}
