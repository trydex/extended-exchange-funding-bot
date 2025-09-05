using ExtendedExchangeBot.Data;
using ExtendedExchangeBot.Data.Entities;
using ExtendedExchangeBot.Interfaces;
using Microsoft.EntityFrameworkCore;
using Quartz;

namespace ExtendedExchangeBot.Services;

[DisallowConcurrentExecution]
public class FundingMonitorJob(
    IServiceProvider serviceProvider,
    IExchangeApiClient exchangeApiClient,
    INotificationService notificationService,
    ILogger<FundingMonitorJob> logger) : IJob
{
    public async Task Execute(IJobExecutionContext context)
    {
        logger.LogInformation("Starting funding rate monitoring at {Time}", DateTime.UtcNow);
        
        try
        {
            var fundingRates = await exchangeApiClient.GetLatestFundingRatesAsync();
            
            using var scope = serviceProvider.CreateScope();
            await using var dbContext = scope.ServiceProvider.GetRequiredService<BotDbContext>();
            
            var oldEntries = await dbContext.FundingRateCache
                .Where(c => c.ExpiresAt < DateTime.UtcNow)
                .ToListAsync();
            dbContext.FundingRateCache.RemoveRange(oldEntries);
            
            var expiresAt = DateTime.UtcNow.AddSeconds(30);
            foreach (var rate in fundingRates)
            {
                dbContext.FundingRateCache.Add(new FundingRateCacheEntity
                {
                    Market = rate.Market,
                    Rate = rate.CurrentRate,
                    NextFundingTime = rate.NextFundingTime,
                    TimeUntilFundingMinutes = rate.TimeUntilFundingMinutes,
                    IsLong = rate.Direction == Models.FundingDirection.Long,
                    CachedAt = DateTime.UtcNow,
                    ExpiresAt = expiresAt
                });
            }
            
            await dbContext.SaveChangesAsync();
            
            await notificationService.CheckAndSendNotificationsAsync(fundingRates);
            
            logger.LogInformation("Processed {Count} funding rates", fundingRates.Count);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error in funding monitor job");
        }
    }
}