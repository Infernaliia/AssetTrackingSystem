
using System;
using System.Text.Json.Serialization;

namespace AssetTrackingSystem.Models
{
    [JsonPolymorphic(TypeDiscriminatorPropertyName = "$type")]
    [JsonDerivedType(typeof(Computer), "Computer")]
    [JsonDerivedType(typeof(MobilePhone), "MobilePhone")]
    public abstract partial class Asset
    {
        public Asset(
            string brand,
            string model,
            DateTime purchaseDate,
            decimal priceUSD,
            string office,
            string assetType)
        {
            Brand = brand;
            Model = model;
            PurchaseDate = purchaseDate;
            PriceUSD = priceUSD;
            Office = office;

            PriceLocal = ConvertPriceToLocalCurrency();

            AssetType = assetType;
            AssetId = nextAssetId++;
        }

        public string Brand { get; set; }

        public string Model { get; set; }

        public DateTime PurchaseDate { get; set; }

        public int AssetId { get; set; }

        public decimal PriceUSD { get; set; }

        public decimal PriceLocal { get; set; }

        public string Office { get; set; }

        // Retained for compatibility with the original application,
        // JSON serialization, EF Core mapping and existing services.
        public string AssetType { get; set; }

        public string CurrencyCode
        {
            get
            {
                return Office switch
                {
                    "Sweden" => "SEK",
                    "USA" => "USD",
                    "Turkey" => "TRY",
                    "Germany" => "EUR",
                    _ => "Unknown"
                };
            }
        }

        public decimal ConvertPriceToLocalCurrency()
        {
            return Office switch
            {
                "Sweden" => PriceUSD * usdToSekRate,
                "USA" => PriceUSD,
                "Turkey" => PriceUSD * usdToTryRate,

                "Germany" when usdToEurRate.HasValue =>
                    PriceUSD * usdToEurRate.Value,

                "Germany" => throw new InvalidOperationException(
                    "The USD/EUR exchange rate is unavailable. " +
                    "Retrieve the EUR exchange rate before creating a German asset."),

                _ => 0m
            };
        }

        public DateTime GetEndOfLifeDate()
        {
            return PurchaseDate.AddYears(3);
        }

        public int GetAssetAge()
        {
            DateTime today = DateTime.Today;

            int age = today.Year - PurchaseDate.Year;

            if (PurchaseDate.Date > today.AddYears(-age))
            {
                age--;
            }

            return age;
        }

        public TimeSpan GetRemainingLife()
        {
            DateTime date1 = DateTime.Now;
            DateTime date2 = GetEndOfLifeDate();

            return date2 - date1;
        }

        public string GetAssetStatus()
        {
            DateTime endOfLife = GetEndOfLifeDate();
            DateTime today = DateTime.Today;

            if (endOfLife <= today.AddMonths(3))
            {
                return "Red";
            }
            else if (endOfLife <= today.AddMonths(6))
            {
                return "Yellow";
            }
            else
            {
                return "Green";
            }
        }

        public abstract string GetAssetCategory();

        private static int nextAssetId = 1;

        private static decimal usdToSekRate = 10m;
        private static decimal usdToTryRate = 30m;

        // EUR is unavailable until a valid exchange rate is retrieved.
        private static decimal? usdToEurRate;

        // Retains compatibility with existing two-currency callers.
        public static void SetExchangeRates(
            decimal sekRate,
            decimal tryRate)
        {
            ValidateExchangeRate(sekRate, nameof(sekRate));
            ValidateExchangeRate(tryRate, nameof(tryRate));

            usdToSekRate = sekRate;
            usdToTryRate = tryRate;
        }

        // Updates all supported non-USD office currencies.
        public static void SetExchangeRates(
            decimal sekRate,
            decimal tryRate,
            decimal eurRate)
        {
            ValidateExchangeRate(sekRate, nameof(sekRate));
            ValidateExchangeRate(tryRate, nameof(tryRate));
            ValidateExchangeRate(eurRate, nameof(eurRate));

            usdToSekRate = sekRate;
            usdToTryRate = tryRate;
            usdToEurRate = eurRate;
        }

        private static void ValidateExchangeRate(
            decimal rate,
            string parameterName)
        {
            if (rate <= 0)
            {
                throw new ArgumentOutOfRangeException(
                    parameterName,
                    "Exchange rates must be greater than zero.");
            }
        }

        public static void UpdateNextAssetId(int highestId)
        {
            if (nextAssetId <= highestId)
            {
                nextAssetId = highestId + 1;
            }
        }
    }
}
