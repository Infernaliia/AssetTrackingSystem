
using System.Net.Http;
using System.Text.Json;

namespace AssetTrackingSystem;

public class CurrencyExchangeService
{
    private static readonly HttpClient HttpClient = new()
    {
        Timeout = TimeSpan.FromSeconds(15)
    };

    private const string ApiBaseUrl = "https://api.frankfurter.dev/v1/latest";

    public async Task<decimal> GetExchangeRateAsync(
        string targetCurrency,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(targetCurrency))
        {
            throw new ArgumentException(
                "Currency code cannot be empty.",
                nameof(targetCurrency));
        }

        string currency = targetCurrency.Trim().ToUpperInvariant();

        if (currency is not ("SEK" or "TRY" or "EUR" or "USD"))
        {
            throw new ArgumentException(
                $"Unsupported currency: {currency}.",
                nameof(targetCurrency));
        }

        if (currency == "USD")
        {
            return 1m;
        }

        string url =
            $"{ApiBaseUrl}?base=USD&symbols={Uri.EscapeDataString(currency)}";

        using HttpResponseMessage response =
            await HttpClient.GetAsync(url, cancellationToken);

        response.EnsureSuccessStatusCode();

        await using Stream responseStream =
            await response.Content.ReadAsStreamAsync(cancellationToken);

        using JsonDocument document =
            await JsonDocument.ParseAsync(
                responseStream,
                cancellationToken: cancellationToken);

        if (!document.RootElement.TryGetProperty(
                "rates",
                out JsonElement rates) ||
            !rates.TryGetProperty(
                currency,
                out JsonElement rateElement) ||
            !rateElement.TryGetDecimal(out decimal exchangeRate))
        {
            throw new InvalidDataException(
                $"The currency API did not return a valid USD/{currency} rate.");
        }

        if (exchangeRate <= 0)
        {
            throw new InvalidDataException(
                $"The USD/{currency} exchange rate must be positive.");
        }

        return exchangeRate;
    }
}
