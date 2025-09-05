using ExtendedExchangeBot.Constants;
using ExtendedExchangeBot.Data;
using ExtendedExchangeBot.Interfaces;
using Microsoft.EntityFrameworkCore;
using Telegram.Bot.Types.ReplyMarkups;

namespace ExtendedExchangeBot.Telegram.Services;

public class TelegramKeyboardService(IServiceProvider serviceProvider) : IKeyboardService
{
    public object GetMainMenuKeyboard()
    {
        var keyboard = new[]
        {
            new[] { new KeyboardButton("📊 Top Funding Rates"), new KeyboardButton("📊 Market Overview") },
            new[] { new KeyboardButton("📈 My Markets Rates") },
            new[] { new KeyboardButton("⚙️ Settings"), new KeyboardButton("🔔 Toggle notifications") },
            new[] { new KeyboardButton("ℹ️ Help") }
        };
        
        return new ReplyKeyboardMarkup(keyboard)
        {
            ResizeKeyboard = true
        };
    }

    public object GetSettingsKeyboard()
    {
        var keyboard = new[]
        {
            new[] { InlineKeyboardButton.WithCallbackData("⏰ Notification Time", CallbackDataConstants.SettingsMenu.Time) },
            new[] { InlineKeyboardButton.WithCallbackData("📊 Funding Threshold", CallbackDataConstants.SettingsMenu.Threshold) },
            new[] { InlineKeyboardButton.WithCallbackData("📈 Select Markets", CallbackDataConstants.SettingsMenu.Markets) },
            new[] { InlineKeyboardButton.WithCallbackData("🔔 Toggle Notifications", CallbackDataConstants.SettingsMenu.Toggle) },
            new[] { InlineKeyboardButton.WithCallbackData("◀️ Back", CallbackDataConstants.BackToMain) }
        };
        
        return new InlineKeyboardMarkup(keyboard);
    }

    public object GetTimeSelectionKeyboard()
    {
        var keyboard = new[]
        {
            new[]
            {
                InlineKeyboardButton.WithCallbackData("5 min", CallbackDataConstants.TimeOptions.Min5),
                InlineKeyboardButton.WithCallbackData("10 min", CallbackDataConstants.TimeOptions.Min10),
                InlineKeyboardButton.WithCallbackData("15 min", CallbackDataConstants.TimeOptions.Min15)
            },
            new[]
            {
                InlineKeyboardButton.WithCallbackData("30 min", CallbackDataConstants.TimeOptions.Min30),
                InlineKeyboardButton.WithCallbackData("45 min", CallbackDataConstants.TimeOptions.Min45),
                InlineKeyboardButton.WithCallbackData("60 min", CallbackDataConstants.TimeOptions.Min60)
            },
            new[] { InlineKeyboardButton.WithCallbackData("◀️ Back", CallbackDataConstants.Settings) }
        };
        
        return new InlineKeyboardMarkup(keyboard);
    }

    public object GetThresholdSelectionKeyboard()
    {
        var keyboard = new[]
        {
            new[]
            {
                InlineKeyboardButton.WithCallbackData("0% (All)", CallbackDataConstants.ThresholdOptions.Percent0),
                InlineKeyboardButton.WithCallbackData("0.01%", CallbackDataConstants.ThresholdOptions.Percent001),
                InlineKeyboardButton.WithCallbackData("0.05%", CallbackDataConstants.ThresholdOptions.Percent005)
            },
            new[]
            {
                InlineKeyboardButton.WithCallbackData("0.1%", CallbackDataConstants.ThresholdOptions.Percent01),
                InlineKeyboardButton.WithCallbackData("0.5%", CallbackDataConstants.ThresholdOptions.Percent05),
                InlineKeyboardButton.WithCallbackData("1%", CallbackDataConstants.ThresholdOptions.Percent1)
            },
            new[]
            {
                InlineKeyboardButton.WithCallbackData("2%", CallbackDataConstants.ThresholdOptions.Percent2)
            },
            new[] { InlineKeyboardButton.WithCallbackData("◀️ Back", CallbackDataConstants.Settings) }
        };
        
        return new InlineKeyboardMarkup(keyboard);
    }

    public async Task<object> GetMarketsKeyboardAsync(List<string> selectedMarkets, bool allMarketsEnabled = false, int page = 0, CancellationToken cancellationToken = default)
    {
        using var scope = serviceProvider.CreateScope();
        await using var context = scope.ServiceProvider.GetRequiredService<BotDbContext>();
        var userSettingsService = scope.ServiceProvider.GetRequiredService<IUserSettingsService>();
        
        const int marketsPerPage = 16;
        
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
        
        var buttons = new List<InlineKeyboardButton[]>();
        
        if (activeMarkets.Count == 0)
        {
            buttons.Add([InlineKeyboardButton.WithCallbackData("⏳ Markets loading...", "markets_loading")]);
            buttons.Add([InlineKeyboardButton.WithCallbackData("🔄 Refresh", CallbackDataConstants.SettingsMenu.Markets)]);
            buttons.Add([InlineKeyboardButton.WithCallbackData("◀️ Back", CallbackDataConstants.Settings)]);
            return new InlineKeyboardMarkup(buttons);
        }
        
        var allButtonText = allMarketsEnabled ? "✅ All Markets" : "All Markets";
        buttons.Add([InlineKeyboardButton.WithCallbackData(allButtonText, "market_all")]);
        
        for (int i = 0; i < activeMarkets.Count; i += 2)
        {
            var row = new List<InlineKeyboardButton>();
            
            for (int j = 0; j < 2 && i + j < activeMarkets.Count; j++)
            {
                var market = activeMarkets[i + j];
                var check = selectedMarkets.Contains(market) ? "✅ " : "";
                row.Add(InlineKeyboardButton.WithCallbackData($"{check}{market}", $"{CallbackDataConstants.Prefixes.Market}{market}"));
            }
            
            buttons.Add(row.ToArray());
        }
        
        var navigationButtons = new List<InlineKeyboardButton>();
        
        if (page > 0)
        {
            navigationButtons.Add(InlineKeyboardButton.WithCallbackData("⬅️ Previous", $"markets_page_{page - 1}"));
        }
        
        var totalPages = (totalMarkets + marketsPerPage - 1) / marketsPerPage;
        if (page < totalPages - 1)
        {
            navigationButtons.Add(InlineKeyboardButton.WithCallbackData("Next ➡️", $"markets_page_{page + 1}"));
        }
        
        if (navigationButtons.Count > 0)
        {
            buttons.Add(navigationButtons.ToArray());
        }
        
        var pageInfo = $"Page {page + 1}/{totalPages} | Selected: {selectedMarkets.Count}";
        buttons.Add([InlineKeyboardButton.WithCallbackData(pageInfo, "page_info")]);
        
        buttons.Add([InlineKeyboardButton.WithCallbackData("◀️ Back", CallbackDataConstants.Settings)]);
        
        return new InlineKeyboardMarkup(buttons);
    }
    
    public object GetNotificationResponseKeyboard()
    {
        var keyboard = new[]
        {
            new[] { InlineKeyboardButton.WithCallbackData("⚙️ Go to Settings", CallbackDataConstants.Settings) }
        };
        
        return new InlineKeyboardMarkup(keyboard);
    }
}