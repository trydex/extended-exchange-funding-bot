using Discord;
using ExtendedExchangeBot.Data;
using ExtendedExchangeBot.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace ExtendedExchangeBot.Discord.Services;

public class DiscordComponentService(IServiceProvider serviceProvider) : IDiscordComponentService
{
    public MessageComponent GetMainMenuComponents()
    {
        var builder = new ComponentBuilder()
            .WithButton("📊 Top Funding Rates", "cmd_top_funding", ButtonStyle.Primary, row: 0)
            .WithButton("📊 Market Overview", "cmd_market_overview", ButtonStyle.Primary, row: 0)
            .WithButton("📈 My Markets Rates", "cmd_my_markets", ButtonStyle.Secondary, row: 1)
            .WithButton("⚙️ Settings", "cmd_settings", ButtonStyle.Secondary, row: 2)
            .WithButton("🔔 Toggle notifications", "cmd_toggle_notif", ButtonStyle.Success, row: 2)
            .WithButton("ℹ️ Help", "cmd_help", ButtonStyle.Primary, row: 3);
        
        return builder.Build();
    }

    public MessageComponent GetSettingsComponents()
    {
        var builder = new ComponentBuilder()
            .WithButton("⏰ Notification Time", "settings_time", ButtonStyle.Primary, row: 0)
            .WithButton("📊 Funding Threshold", "settings_threshold", ButtonStyle.Primary, row: 1)
            .WithButton("📈 Select Markets", "settings_markets", ButtonStyle.Primary, row: 2)
            .WithButton("🔔 Toggle Notifications", "settings_toggle", ButtonStyle.Success, row: 3)
            .WithButton("◀️ Back", "back_to_main", ButtonStyle.Secondary, row: 4);
        
        return builder.Build();
    }

    public MessageComponent GetTimeSelectionComponents()
    {
        var builder = new ComponentBuilder()
            .WithButton("5 min", "time_5", ButtonStyle.Secondary, row: 0)
            .WithButton("10 min", "time_10", ButtonStyle.Secondary, row: 0)
            .WithButton("15 min", "time_15", ButtonStyle.Secondary, row: 0)
            .WithButton("30 min", "time_30", ButtonStyle.Secondary, row: 1)
            .WithButton("45 min", "time_45", ButtonStyle.Secondary, row: 1)
            .WithButton("60 min", "time_60", ButtonStyle.Secondary, row: 1)
            .WithButton("◀️ Back", "back_to_settings", ButtonStyle.Secondary, row: 2);
        
        return builder.Build();
    }

    public MessageComponent GetThresholdSelectionComponents()
    {
        var builder = new ComponentBuilder()
            .WithButton("0% (All)", "threshold_0", ButtonStyle.Secondary, row: 0)
            .WithButton("0.01%", "threshold_0.01", ButtonStyle.Secondary, row: 0)
            .WithButton("0.05%", "threshold_0.05", ButtonStyle.Secondary, row: 0)
            .WithButton("0.1%", "threshold_0.1", ButtonStyle.Secondary, row: 1)
            .WithButton("0.5%", "threshold_0.5", ButtonStyle.Secondary, row: 1)
            .WithButton("1%", "threshold_1", ButtonStyle.Secondary, row: 1)
            .WithButton("2%", "threshold_2", ButtonStyle.Secondary, row: 2)
            .WithButton("◀️ Back", "back_to_settings", ButtonStyle.Secondary, row: 3);
        
        return builder.Build();
    }

    public async Task<MessageComponent> GetMarketsComponentsAsync(List<string> selectedMarkets, int page = 0, CancellationToken cancellationToken = default)
    {
        using var scope = serviceProvider.CreateScope();
        await using var context = scope.ServiceProvider.GetRequiredService<BotDbContext>();
        
        const int marketsPerPage = 10;
        
        var totalMarkets = await context.Markets
            .Where(m => m.IsActive)
            .CountAsync(cancellationToken);
        
        var activeMarkets = await context.Markets
            .Where(m => m.IsActive)
            .OrderBy(m => m.Symbol)
            .Select(m => m.Symbol)
            .Skip(page * marketsPerPage)
            .Take(marketsPerPage)
            .ToListAsync(cancellationToken);
        
        var builder = new ComponentBuilder();
        
        if (activeMarkets.Count == 0)
        {
            builder.WithButton("⏳ Markets loading...", "markets_loading", ButtonStyle.Secondary, disabled: true, row: 0)
                   .WithButton("🔄 Refresh", "settings_markets", ButtonStyle.Primary, row: 1)
                   .WithButton("◀️ Back", "back_to_settings", ButtonStyle.Secondary, row: 2);
            return builder.Build();
        }
        
        var allSelected = selectedMarkets.Count == totalMarkets;
        var allLabel = allSelected ? "✅ All Markets" : "📊 All Markets";
        var allStyle = allSelected ? ButtonStyle.Success : ButtonStyle.Primary;
        builder.WithButton(allLabel, "market_all", allStyle, row: 0);
        
        int row = 1;
        for (int i = 0; i < activeMarkets.Count && i < 8; i += 2)
        {
            for (int j = 0; j < 2 && i + j < activeMarkets.Count; j++)
            {
                var market = activeMarkets[i + j];
                var isSelected = selectedMarkets.Contains(market);
                var label = isSelected ? $"✅ {market}" : market;
                var style = isSelected ? ButtonStyle.Success : ButtonStyle.Secondary;
                
                builder.WithButton(label, $"market_{market}", style, row: row);
            }
            row++;
        }
        
        var totalPages = (totalMarkets + marketsPerPage - 1) / marketsPerPage;
        
        if (page > 0)
        {
            builder.WithButton("⬅️ Previous", $"markets_page_{page - 1}", ButtonStyle.Primary, row: 4);
        }
        
        builder.WithButton($"Page {page + 1}/{totalPages}", "page_info", ButtonStyle.Secondary, disabled: true, row: 4);
        
        if (page < totalPages - 1)
        {
            builder.WithButton("Next ➡️", $"markets_page_{page + 1}", ButtonStyle.Primary, row: 4);
        }
        
        builder.WithButton("◀️ Back", "back_to_settings", ButtonStyle.Secondary, row: 4);
        
        return builder.Build();
    }
    
    public MessageComponent GetNotificationResponseComponents()
    {
        var builder = new ComponentBuilder()
            .WithButton("⚙️ Go to Settings", "cmd_settings", ButtonStyle.Primary);
        
        return builder.Build();
    }
}

public interface IDiscordComponentService
{
    MessageComponent GetMainMenuComponents();
    MessageComponent GetSettingsComponents();
    MessageComponent GetTimeSelectionComponents();
    MessageComponent GetThresholdSelectionComponents();
    Task<MessageComponent> GetMarketsComponentsAsync(List<string> selectedMarkets, int page = 0, CancellationToken cancellationToken = default);
    MessageComponent GetNotificationResponseComponents();
}