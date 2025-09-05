using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ExtendedExchangeBot.Models;

public class StringToDecimalConverter : JsonConverter<decimal>
{
    public override decimal Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String)
        {
            var stringValue = reader.GetString();
            if (decimal.TryParse(stringValue, NumberStyles.Any, CultureInfo.InvariantCulture, out var result))
            {
                return result;
            }
            return 0;
        }
        
        if (reader.TokenType == JsonTokenType.Number)
        {
            return reader.GetDecimal();
        }
        
        return 0;
    }

    public override void Write(Utf8JsonWriter writer, decimal value, JsonSerializerOptions options)
    {
        writer.WriteNumberValue(value);
    }
}

public class ApiResponse<T>
{
    [JsonPropertyName("status")]
    public string Status { get; init; } = string.Empty;
    
    [JsonPropertyName("data")]
    public T Data { get; init; } = default!;
}

public class DeLeverageLevel
{
    [JsonPropertyName("level")]
    public int Level { get; init; }
    
    [JsonPropertyName("rankingLowerBound")]
    [JsonConverter(typeof(StringToDecimalConverter))]
    public decimal RankingLowerBound { get; init; }
}

public class DeLeverageLevels
{
    [JsonPropertyName("longPositions")]
    public List<DeLeverageLevel>? LongPositions { get; init; }
    
    [JsonPropertyName("shortPositions")]
    public List<DeLeverageLevel>? ShortPositions { get; init; }
}

public class MarketStats
{
    [JsonPropertyName("dailyVolume")]
    [JsonConverter(typeof(StringToDecimalConverter))]
    public decimal DailyVolume { get; init; }
    
    [JsonPropertyName("dailyVolumeBase")]
    [JsonConverter(typeof(StringToDecimalConverter))]
    public decimal DailyVolumeBase { get; init; }
    
    [JsonPropertyName("dailyPriceChange")]
    [JsonConverter(typeof(StringToDecimalConverter))]
    public decimal DailyPriceChange { get; init; }
    
    [JsonPropertyName("dailyPriceChangePercentage")]
    [JsonConverter(typeof(StringToDecimalConverter))]
    public decimal DailyPriceChangePercentage { get; init; }
    
    [JsonPropertyName("dailyLow")]
    [JsonConverter(typeof(StringToDecimalConverter))]
    public decimal DailyLow { get; init; }
    
    [JsonPropertyName("dailyHigh")]
    [JsonConverter(typeof(StringToDecimalConverter))]
    public decimal DailyHigh { get; init; }
    
    [JsonPropertyName("lastPrice")]
    [JsonConverter(typeof(StringToDecimalConverter))]
    public decimal LastPrice { get; init; }
    
    [JsonPropertyName("askPrice")]
    [JsonConverter(typeof(StringToDecimalConverter))]
    public decimal AskPrice { get; init; }
    
    [JsonPropertyName("bidPrice")]
    [JsonConverter(typeof(StringToDecimalConverter))]
    public decimal BidPrice { get; init; }
    
    [JsonPropertyName("markPrice")]
    [JsonConverter(typeof(StringToDecimalConverter))]
    public decimal MarkPrice { get; init; }
    
    [JsonPropertyName("indexPrice")]
    [JsonConverter(typeof(StringToDecimalConverter))]
    public decimal IndexPrice { get; init; }
    
    [JsonPropertyName("fundingRate")]
    [JsonConverter(typeof(StringToDecimalConverter))]
    public decimal FundingRate { get; init; }
    
    [JsonPropertyName("nextFundingRate")]
    public long NextFundingTime { get; init; }
    
    [JsonPropertyName("openInterest")]
    [JsonConverter(typeof(StringToDecimalConverter))]
    public decimal OpenInterest { get; init; }
    
    [JsonPropertyName("openInterestBase")]
    [JsonConverter(typeof(StringToDecimalConverter))]
    public decimal OpenInterestBase { get; init; }
    
    [JsonPropertyName("deleverageLevels")]
    public DeLeverageLevels? DeLeverageLevels { get; init; }
}

public class MarketInfo
{
    [JsonPropertyName("name")]
    public required string Name { get; init; }
    
    [JsonPropertyName("uiName")]
    public string? UiName { get; init; }
    
    [JsonPropertyName("category")]
    public string? Category { get; init; }
    
    [JsonPropertyName("assetName")]
    public string? AssetName { get; init; }
    
    [JsonPropertyName("assetPrecision")]
    public int AssetPrecision { get; init; }
    
    [JsonPropertyName("collateralAssetName")]
    public string? CollateralAssetName { get; init; }
    
    [JsonPropertyName("collateralAssetPrecision")]
    public int CollateralAssetPrecision { get; init; }
    
    [JsonPropertyName("active")]
    public bool Active { get; init; }
    
    [JsonPropertyName("status")]
    public string? Status { get; init; }
    
    [JsonPropertyName("marketStats")]
    public MarketStats? MarketStats { get; init; }
    
    [JsonIgnore]
    public bool IsUsdMarket => Name?.EndsWith("-USD") ?? false;
    
    public FundingRateSnapshot? ToSnapshot()
    {
        if (MarketStats == null || !IsUsdMarket || !Active)
            return null;
            
        var nextFundingDateTime = DateTimeOffset.FromUnixTimeMilliseconds(MarketStats.NextFundingTime).UtcDateTime;
        var timeUntil = (int)(nextFundingDateTime - DateTime.UtcNow).TotalMinutes;
        
        return new FundingRateSnapshot
        {
            Market = Name,
            CurrentRate = MarketStats.FundingRate,
            NextFundingTime = nextFundingDateTime,
            TimeUntilFundingMinutes = timeUntil > 0 ? timeUntil : 0,
            Direction = MarketStats.FundingRate > 0 ? FundingDirection.Short : FundingDirection.Long,
            LastPrice = MarketStats.LastPrice,
            MarkPrice = MarketStats.MarkPrice,
            OpenInterest = MarketStats.OpenInterest,
            DailyVolume = MarketStats.DailyVolume,
            DailyChangePercent = MarketStats.DailyPriceChangePercentage,
            Category = Category
        };
    }
}

public enum FundingDirection
{
    Long,
    Short
}

public class FundingRateSnapshot
{
    public required string Market { get; init; }
    public decimal CurrentRate { get; init; }
    public DateTime NextFundingTime { get; init; }
    public int TimeUntilFundingMinutes { get; init; }
    public FundingDirection Direction { get; init; }
    
    public decimal LastPrice { get; init; }
    public decimal MarkPrice { get; init; }
    public decimal OpenInterest { get; init; }
    public decimal DailyVolume { get; init; }
    public decimal DailyChangePercent { get; init; }
    public string? Category { get; init; }
    
    public decimal RatePercentage => CurrentRate * 100;
    public decimal AbsoluteRate => Math.Abs(CurrentRate);
    public decimal AnnualizedRate => CurrentRate * 24 * 365 * 100;
}

public class TopFundingRates
{
    public List<FundingRateSnapshot> Longs { get; init; } = [];
    public List<FundingRateSnapshot> Shorts { get; init; } = [];
}