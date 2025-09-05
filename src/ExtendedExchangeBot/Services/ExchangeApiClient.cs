using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Text.Json;
using ExtendedExchangeBot.Shared.Configuration;
using ExtendedExchangeBot.Data;
using ExtendedExchangeBot.Interfaces;
using ExtendedExchangeBot.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ExtendedExchangeBot.Services;

public class ExchangeApiClient : IExchangeApiClient
{
    private readonly HttpClient _httpClient;
    private readonly ExchangeApiConfiguration _config;
    private readonly ILogger<ExchangeApiClient> _logger;
    private readonly IServiceProvider _serviceProvider;
    private readonly SemaphoreSlim _rateLimiter;
    private readonly ConcurrentDictionary<string, (List<FundingRateSnapshot> data, DateTime expiry)> _fundingRateCache = new();

    public ExchangeApiClient(
        HttpClient httpClient,
        IOptions<ExchangeApiConfiguration> config,
        ILogger<ExchangeApiClient> logger,
        IServiceProvider serviceProvider)
    {
        _httpClient = httpClient;
        _config = config.Value;
        _logger = logger;
        _serviceProvider = serviceProvider;
        _rateLimiter = new(config.Value.RateLimitPerMinute / 60, config.Value.RateLimitPerMinute / 60);
        
        _httpClient.BaseAddress = new Uri(_config.BaseUrl);
        _httpClient.Timeout = TimeSpan.FromSeconds(_config.Timeout);
        
        _httpClient.DefaultRequestHeaders.UserAgent.Clear();
        _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("ExtendedExchangeBot/1.0");
        _httpClient.DefaultRequestHeaders.Accept.Clear();
        _httpClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        
        logger.LogInformation("HTTP Client configured with User-Agent: {UserAgent}", 
            _httpClient.DefaultRequestHeaders.UserAgent.ToString());
        
        if (!string.IsNullOrEmpty(_config.ApiKey) && !_config.ApiKey.StartsWith("YOUR_"))
        {
            if (_config.ApiKeyHeader.Equals("Authorization", StringComparison.OrdinalIgnoreCase))
            {
                _httpClient.DefaultRequestHeaders.Authorization = 
                    new AuthenticationHeaderValue("Bearer", _config.ApiKey.Trim());
            }
            else
            {
                _httpClient.DefaultRequestHeaders.Add(_config.ApiKeyHeader, _config.ApiKey.Trim());
            }
            logger.LogInformation("API key configured for Extended Exchange API using header: {Header}", _config.ApiKeyHeader);
        }
        else
        {
            logger.LogWarning("No API key configured for Extended Exchange API. Some endpoints may not work");
        }
    }

    public async Task<List<string>> GetAllMarketsAsync(CancellationToken cancellationToken = default)
    {
        var (markets, _) = await GetMarketsWithFundingAsync(cancellationToken);
        return markets;
    }

    public async Task<(List<string> markets, List<FundingRateSnapshot> snapshots)> GetMarketsWithFundingAsync(CancellationToken cancellationToken = default)
    {
        const string cacheKey = "latest_funding_rates";
        
        if (_fundingRateCache.TryGetValue(cacheKey, out var cached))
        {
            if (cached.expiry > DateTime.UtcNow)
            {
                _logger.LogInformation("GetMarketsWithFundingAsync: Using cached data (expires: {Expiry}, {SecondsLeft} seconds left)", 
                    cached.expiry, (cached.expiry - DateTime.UtcNow).TotalSeconds);
                var cachedMarkets = cached.data.Select(s => s.Market).Distinct().ToList();
                return (cachedMarkets, cached.data);
            }
            else
            {
                _logger.LogInformation("GetMarketsWithFundingAsync: Cache expired at {Expiry}, fetching fresh data", cached.expiry);
                _fundingRateCache.TryRemove(cacheKey, out _);
            }
        }
        
        await _rateLimiter.WaitAsync(cancellationToken);
        try
        {
            var endpoint = $"/api/{_config.Version}/info/markets";
            _logger.LogDebug("Requesting markets from: {BaseUrl}{Endpoint}", _httpClient.BaseAddress, endpoint);
            _logger.LogDebug("Request headers: {@Headers}", _httpClient.DefaultRequestHeaders.ToString());
            
            var response = await _httpClient.GetAsync(endpoint, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                var responseContent = await response.Content.ReadAsStringAsync(cancellationToken);
                _logger.LogWarning("Failed to fetch markets from API. Status: {StatusCode}, Response: {Response}", 
                    response.StatusCode, responseContent);
                return await GetFallbackMarketsAsync(cancellationToken);
            }

            var json = await response.Content.ReadAsStringAsync(cancellationToken);
            var markets = new List<string>();
            var snapshots = new List<FundingRateSnapshot>();
            
            try
            {
                var apiResponse = JsonSerializer.Deserialize<ApiResponse<List<MarketInfo>>>(json, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });
                
                if (apiResponse?.Data != null)
                {
                    foreach (var marketInfo in apiResponse.Data)
                    {
                        if (marketInfo is { IsUsdMarket: true, Active: true })
                        {
                            markets.Add(marketInfo.Name);
                            
                            var snapshot = marketInfo.ToSnapshot();
                            if (snapshot != null)
                            {
                                snapshots.Add(snapshot);
                            }
                        }
                    }
                }
                else
                {
                    _logger.LogWarning("API response data is null or invalid format");
                }
            }
            catch (JsonException ex)
            {
                _logger.LogError(ex, "Failed to deserialize markets JSON response: {Json}", json);
                
                try
                {
                    var marketList = JsonSerializer.Deserialize<List<MarketInfo>>(json, new JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true
                    });
                    
                    if (marketList != null)
                    {
                        foreach (var marketInfo in marketList)
                        {
                            if (marketInfo.IsUsdMarket && marketInfo.Active)
                            {
                                markets.Add(marketInfo.Name);
                                var snapshot = marketInfo.ToSnapshot();
                                if (snapshot != null)
                                {
                                    snapshots.Add(snapshot);
                                }
                            }
                        }
                    }
                }
                catch (Exception fallbackEx)
                {
                    _logger.LogError(fallbackEx, "Fallback parsing also failed");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error parsing markets response");
            }
            
            if (markets.Count == 0)
            {
                _logger.LogWarning("No markets found in API response, using database fallback");
                var (fallbackMarkets, fallbackSnapshots) = await GetFallbackMarketsAsync(cancellationToken);
                return (fallbackMarkets, fallbackSnapshots);
            }
            
            if (snapshots.Any())
            {
                var cacheEntry = (snapshots, DateTime.UtcNow.AddSeconds(30));
                _fundingRateCache.AddOrUpdate(cacheKey, cacheEntry, (key, oldValue) => cacheEntry);
                _logger.LogInformation("Cached {Count} funding rates for 30 seconds", snapshots.Count);
            }
            
            _logger.LogInformation("Fetched {Count} markets and {SnapshotCount} funding rates from API", 
                markets.Count, snapshots.Count);
            return (markets, snapshots);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get markets from API, using database fallback");
            var (fallbackMarkets, fallbackSnapshots) = await GetFallbackMarketsAsync(cancellationToken);
            return (fallbackMarkets, fallbackSnapshots);
        }
        finally
        {
            _rateLimiter.Release();
        }
    }
    
    private async Task<(List<string>, List<FundingRateSnapshot>)> GetFallbackMarketsAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var scope = _serviceProvider.CreateScope();
            await using var context = scope.ServiceProvider.GetRequiredService<BotDbContext>();
            
            var markets = await context.Markets
                .Where(m => m.IsActive)
                .OrderBy(m => m.Symbol)
                .Select(m => m.Symbol)
                .ToListAsync(cancellationToken);
            
            if (markets.Count > 0)
            {
                _logger.LogInformation("Using {Count} markets from database as fallback", markets.Count);
                return (markets, new List<FundingRateSnapshot>());
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get markets from database");
        }
        
        _logger.LogError("No markets available from API or database");
        return (new List<string>(), new List<FundingRateSnapshot>());
    }

    public async Task<List<FundingRateSnapshot>> GetLatestFundingRatesAsync(
        List<string>? markets = null,
        CancellationToken cancellationToken = default)
    {
        var (allMarkets, snapshots) = await GetMarketsWithFundingAsync(cancellationToken);
        
        if (snapshots.Any())
        {
            if (markets != null && markets.Any())
            {
                return snapshots.Where(s => markets.Contains(s.Market)).ToList();
            }
            return snapshots;
        }
        
        _logger.LogWarning("No funding rate data received from API");
        return new List<FundingRateSnapshot>();
    }

    public async Task<TopFundingRates> GetTopFundingRatesAsync(
        int n = 5,
        List<string>? markets = null,
        CancellationToken cancellationToken = default)
    {
        var snapshots = await GetLatestFundingRatesAsync(markets, cancellationToken);

        var longs = snapshots
            .Where(s => s.Direction == FundingDirection.Long)
            .OrderByDescending(s => s.AbsoluteRate)
            .Take(n)
            .ToList();

        var shorts = snapshots
            .Where(s => s.Direction == FundingDirection.Short)
            .OrderByDescending(s => s.AbsoluteRate)
            .Take(n)
            .ToList();

        return new TopFundingRates
        {
            Longs = longs,
            Shorts = shorts
        };
    }
}