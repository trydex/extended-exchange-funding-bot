namespace ExtendedExchangeBot.Shared.Configuration;

public class ExchangeApiConfiguration
{
    public required string BaseUrl { get; init; }
    public required string ApiKey { get; init; }
    public required string ApiKeyHeader { get; init; }
    public required string Version { get; init; }
    public int RateLimitPerMinute { get; init; }
    public int Timeout { get; init; }
}

public class MonitoringConfiguration
{
    public int FundingCheckIntervalMinutes { get; init; }
    public int CacheTtlSeconds { get; init; }
    public int DefaultNotificationMinutes { get; init; }
    public double DefaultFundingThreshold { get; init; }
}