using ExtendedExchangeBot.Data;
using ExtendedExchangeBot.Data.Entities;
using ExtendedExchangeBot.Interfaces;
using ExtendedExchangeBot.Models;
using ExtendedExchangeBot.Shared.Configuration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ExtendedExchangeBot.Services;

public class UserSettingsService(
    IServiceProvider serviceProvider,
    IOptions<MonitoringConfiguration> monitoringOptions,
    ILogger<UserSettingsService> logger) : IUserSettingsService
{
    public async Task<UserSettings?> GetUserSettingsAsync(long userId)
    {
        try
        {
            using var scope = serviceProvider.CreateScope();
            await using var context = scope.ServiceProvider.GetRequiredService<BotDbContext>();
            
            var entity = await context.UserSettings
                .Include(u => u.UserMarkets)
                .ThenInclude(um => um.Market)
                .FirstOrDefaultAsync(u => u.UserId == userId);
            
            if (entity != null)
            {
                if (!entity.AllMarketsEnabled && !entity.UserMarkets.Any())
                {
                    entity.AllMarketsEnabled = true;
                    entity.UpdatedAt = DateTime.UtcNow;
                    await context.SaveChangesAsync();
                }
            }
            
            return entity == null ? null : MapToModel(entity);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to get user settings for {UserId}", userId);
            return null;
        }
    }

    public async Task<UserSettings> GetOrCreateUserSettingsAsync(long userId, long chatId)
    {
        return await GetOrCreateUserSettingsAsync(userId, chatId, Platform.Telegram, null, null);
    }
    
    public async Task<UserSettings> GetOrCreateUserSettingsAsync(long userId, long chatId, Platform platform, ulong? discordUserId = null, ulong? discordChannelId = null)
    {
        using var scope = serviceProvider.CreateScope();
        await using var context = scope.ServiceProvider.GetRequiredService<BotDbContext>();
        
        var entity = await context.UserSettings
            .Include(u => u.UserMarkets)
            .ThenInclude(um => um.Market)
            .FirstOrDefaultAsync(u => u.UserId == userId);
        
        if (entity == null)
        {
            entity = new UserSettingsEntity
            {
                UserId = userId,
                ChatId = chatId,
                Platform = platform,
                DiscordUserId = discordUserId,
                DiscordChannelId = discordChannelId,
                NotificationsEnabled = true,
                NotificationMinutesBefore = monitoringOptions.Value.DefaultNotificationMinutes,
                FundingThreshold = monitoringOptions.Value.DefaultFundingThreshold,
                AllMarketsEnabled = true,
                Timezone = "UTC",
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };
            
            context.UserSettings.Add(entity);
            await context.SaveChangesAsync();
            
            entity = await context.UserSettings
                .Include(u => u.UserMarkets)
                .ThenInclude(um => um.Market)
                .FirstOrDefaultAsync(u => u.UserId == userId);
        }
        else if (platform == Platform.Discord && (!entity.DiscordUserId.HasValue || !entity.DiscordChannelId.HasValue))
        {
            entity.Platform = platform;
            entity.DiscordUserId = discordUserId;
            entity.DiscordChannelId = discordChannelId;
            entity.UpdatedAt = DateTime.UtcNow;
            await context.SaveChangesAsync();
        }
        
        if (!entity.AllMarketsEnabled && !entity.UserMarkets.Any())
        {
            entity.AllMarketsEnabled = true;
            entity.UpdatedAt = DateTime.UtcNow;
            await context.SaveChangesAsync();
        }
        
        return MapToModel(entity);
    }

    public async Task SaveUserSettingsAsync(UserSettings settings)
    {
        try
        {
            using var scope = serviceProvider.CreateScope();
            await using var context = scope.ServiceProvider.GetRequiredService<BotDbContext>();
            
            var entity = await context.UserSettings
                .Include(u => u.UserMarkets)
                .FirstOrDefaultAsync(u => u.UserId == settings.UserId);
            
            if (entity == null)
            {
                entity = MapToEntity(settings);
                context.UserSettings.Add(entity);
            }
            else
            {
                entity.ChatId = settings.ChatId;
                entity.NotificationMinutesBefore = settings.NotificationMinutesBefore;
                entity.FundingThreshold = settings.FundingThreshold;
                entity.AllMarketsEnabled = settings.AllMarketsEnabled;
                entity.NotificationsEnabled = settings.NotificationsEnabled;
                entity.Timezone = settings.Timezone;
                entity.UpdatedAt = DateTime.UtcNow;
                
                context.UserMarkets.RemoveRange(entity.UserMarkets);
                
                foreach (var market in settings.EnabledMarkets)
                {
                    context.UserMarkets.Add(new UserMarketEntity
                    {
                        UserId = settings.UserId,
                        MarketSymbol = market,
                        AddedAt = DateTime.UtcNow
                    });
                }
            }
            
            await context.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to save user settings for {UserId}", settings.UserId);
            throw;
        }
    }

    public async Task<bool> UpdateNotificationTimeAsync(long userId, int minutes)
    {
        using var scope = serviceProvider.CreateScope();
        await using var context = scope.ServiceProvider.GetRequiredService<BotDbContext>();
        
        var entity = await context.UserSettings.FirstOrDefaultAsync(u => u.UserId == userId);
        if (entity == null) return false;
        
        entity.NotificationMinutesBefore = minutes;
        entity.UpdatedAt = DateTime.UtcNow;
        await context.SaveChangesAsync();
        return true;
    }

    public async Task<bool> UpdateFundingThresholdAsync(long userId, double threshold)
    {
        using var scope = serviceProvider.CreateScope();
        await using var context = scope.ServiceProvider.GetRequiredService<BotDbContext>();
        
        var entity = await context.UserSettings.FirstOrDefaultAsync(u => u.UserId == userId);
        if (entity == null) return false;
        
        entity.FundingThreshold = threshold;
        entity.UpdatedAt = DateTime.UtcNow;
        await context.SaveChangesAsync();
        return true;
    }

    public async Task<bool> ToggleNotificationsAsync(long userId)
    {
        using var scope = serviceProvider.CreateScope();
        await using var context = scope.ServiceProvider.GetRequiredService<BotDbContext>();
        
        var entity = await context.UserSettings.FirstOrDefaultAsync(u => u.UserId == userId);
        if (entity == null) return false;
        
        entity.NotificationsEnabled = !entity.NotificationsEnabled;
        entity.UpdatedAt = DateTime.UtcNow;
        await context.SaveChangesAsync();
        return entity.NotificationsEnabled;
    }

    public async Task<bool> UpdateEnabledMarketsAsync(long userId, List<string> markets)
    {
        using var scope = serviceProvider.CreateScope();
        await using var context = scope.ServiceProvider.GetRequiredService<BotDbContext>();
        
        var entity = await context.UserSettings
            .Include(u => u.UserMarkets)
            .FirstOrDefaultAsync(u => u.UserId == userId);
        
        if (entity == null) return false;
        
        context.UserMarkets.RemoveRange(entity.UserMarkets);
        
        foreach (var market in markets)
        {
            context.UserMarkets.Add(new UserMarketEntity
            {
                UserId = userId,
                MarketSymbol = market,
                AddedAt = DateTime.UtcNow
            });
        }
        
        entity.UpdatedAt = DateTime.UtcNow;
        await context.SaveChangesAsync();
        return true;
    }

    public async Task<bool> ToggleMarketAsync(long userId, string market)
    {
        using var scope = serviceProvider.CreateScope();
        await using var context = scope.ServiceProvider.GetRequiredService<BotDbContext>();
        
        var entity = await context.UserSettings
            .Include(u => u.UserMarkets)
            .FirstOrDefaultAsync(u => u.UserId == userId);
        
        if (entity == null) return false;
        
        var existingMarket = entity.UserMarkets.FirstOrDefault(m => m.MarketSymbol == market);
        
        if (existingMarket != null)
        {
            context.UserMarkets.Remove(existingMarket);
        }
        else
        {
            context.UserMarkets.Add(new UserMarketEntity
            {
                UserId = userId,
                MarketSymbol = market,
                AddedAt = DateTime.UtcNow
            });
        }
        
        entity.UpdatedAt = DateTime.UtcNow;
        await context.SaveChangesAsync();
        return true;
    }

    public async Task<List<UserSettings>> GetAllActiveUsersAsync()
    {
        try
        {
            using var scope = serviceProvider.CreateScope();
            await using var context = scope.ServiceProvider.GetRequiredService<BotDbContext>();
            
            var entities = await context.UserSettings
                .Include(u => u.UserMarkets)
                .ThenInclude(um => um.Market)
                .Where(u => u.NotificationsEnabled)
                .ToListAsync();
            
            return entities.Select(MapToModel).ToList();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to get all active users");
            return [];
        }
    }

    private UserSettings MapToModel(UserSettingsEntity entity) => new()
    {
        UserId = entity.UserId,
        ChatId = entity.ChatId,
        Platform = entity.Platform,
        DiscordUserId = entity.DiscordUserId,
        DiscordChannelId = entity.DiscordChannelId,
        NotificationMinutesBefore = entity.NotificationMinutesBefore,
        FundingThreshold = entity.FundingThreshold,
        EnabledMarkets = entity.UserMarkets.Select(um => um.MarketSymbol).ToList(),
        AllMarketsEnabled = entity.AllMarketsEnabled,
        NotificationsEnabled = entity.NotificationsEnabled,
        Timezone = entity.Timezone,
        CreatedAt = entity.CreatedAt,
        UpdatedAt = entity.UpdatedAt
    };

    private static UserSettingsEntity MapToEntity(UserSettings model) => new()
    {
        UserId = model.UserId,
        ChatId = model.ChatId,
        NotificationMinutesBefore = model.NotificationMinutesBefore,
        FundingThreshold = model.FundingThreshold,
        AllMarketsEnabled = model.AllMarketsEnabled,
        NotificationsEnabled = model.NotificationsEnabled,
        Timezone = model.Timezone,
        CreatedAt = model.CreatedAt,
        UpdatedAt = model.UpdatedAt
    };
}