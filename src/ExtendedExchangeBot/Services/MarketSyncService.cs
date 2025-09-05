using ExtendedExchangeBot.Data;
using ExtendedExchangeBot.Data.Entities;
using ExtendedExchangeBot.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace ExtendedExchangeBot.Services;

public class MarketSyncService(
    IServiceProvider serviceProvider,
    IExchangeApiClient exchangeApiClient,
    ILogger<MarketSyncService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
        
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await SyncMarketsAsync(stoppingToken);
                await Task.Delay(TimeSpan.FromMinutes(5), stoppingToken);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error syncing markets");
                await Task.Delay(TimeSpan.FromMinutes(5), stoppingToken);
            }
        }
    }

    private async Task SyncMarketsAsync(CancellationToken cancellationToken)
    {
        logger.LogInformation("Starting market synchronization");
        
        var apiMarkets = await exchangeApiClient.GetAllMarketsAsync(cancellationToken);
        
        using var scope = serviceProvider.CreateScope();
        await using var context = scope.ServiceProvider.GetRequiredService<BotDbContext>();
        
        var existingMarkets = await context.Markets.ToListAsync(cancellationToken);
        var existingSymbols = existingMarkets.Select(m => m.Symbol).ToHashSet();
        
        var newMarkets = apiMarkets.Where(m => !existingSymbols.Contains(m)).ToList();
        
        if (newMarkets.Any())
        {
            foreach (var market in newMarkets)
            {
                context.Markets.Add(new MarketEntity
                {
                    Symbol = market,
                    IsActive = true
                });
            }
            
            await context.SaveChangesAsync(cancellationToken);
            logger.LogInformation("Added {Count} new markets to database", newMarkets.Count);
        }
        
        var inactiveMarkets = existingMarkets
            .Where(m => !apiMarkets.Contains(m.Symbol) && m.IsActive)
            .ToList();
            
        if (inactiveMarkets.Any())
        {
            foreach (var market in inactiveMarkets)
            {
                market.IsActive = false;
            }
            
            await context.SaveChangesAsync(cancellationToken);
            logger.LogInformation("Marked {Count} markets as inactive", inactiveMarkets.Count);
        }
        
        logger.LogInformation("Market synchronization completed. Total active markets: {Count}", 
            apiMarkets.Count);
    }
}