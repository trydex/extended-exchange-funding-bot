using System.Text;
using ExtendedExchangeBot.Interfaces;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;

namespace ExtendedExchangeBot.Telegram.Handlers;

public class TelegramCommandHandler(
    ITelegramBotClient botClient,
    IUserSettingsService userSettingsService,
    IExchangeApiClient exchangeApiClient,
    IMessageFormatter formatter,
    IKeyboardService keyboardService,
    ILogger<TelegramCommandHandler> logger)
{
    public async Task HandleStartCommandAsync(Message message, CancellationToken cancellationToken)
    {
        var userId = message.From!.Id;
        var chatId = message.Chat.Id;
        
        var settings = await userSettingsService.GetOrCreateUserSettingsAsync(userId, chatId);
        
        var welcomeMessage = $"👋 <b>Welcome {message.From.FirstName}!</b>\n\n" +
                           "I'm your <b>Extended Exchange Funding Rate Bot</b> 🤖\n\n" +
                           "<b>What I can do:</b>\n" +
                           "📊 Track funding rates across all perpetual markets\n" +
                           "🔔 Send alerts before funding (customizable timing)\n" +
                           "📈 Monitor specific markets you're interested in\n" +
                           "⚡ Show top 5 highest funding rates for longs/shorts\n\n" +
                           "<b>Quick Start:</b>\n" +
                           "1️⃣ Press <b>'📊 Top Funding Rates'</b> to see top rates\n" +
                           "2️⃣ Press <b>'⚙️ Settings'</b> to configure notifications\n" +
                           "3️⃣ Press <b>'🔔 Notifications'</b> to turn alerts ON/OFF\n\n" +
                           $"<b>Current Status:</b> Notifications are {(settings.NotificationsEnabled ? "✅ ON" : "❌ OFF")}\n\n" +
                           "<i>💡 Tip: Set up notifications to get alerts before funding!</i>";
        
        await botClient.SendMessage(
            chatId,
            welcomeMessage,
            parseMode: ParseMode.Html,
            replyMarkup: keyboardService.GetMainMenuKeyboard() as ReplyKeyboardMarkup,
            cancellationToken: cancellationToken);
    }

    public async Task HandleHelpCommandAsync(Message message, CancellationToken cancellationToken)
    {
        await botClient.SendMessage(
            message.Chat.Id,
            formatter.FormatHelpMessage(),
            parseMode: ParseMode.Html,
            cancellationToken: cancellationToken);
    }

    public async Task HandleGetFundingRatesAsync(Message message, CancellationToken cancellationToken)
    {
        await botClient.SendMessage(
            message.Chat.Id,
            "⏳ Fetching latest funding rates...",
            cancellationToken: cancellationToken);
        
        try
        {
            var topRates = await exchangeApiClient.GetTopFundingRatesAsync(
                5, null, cancellationToken);
            
            await botClient.SendMessage(
                message.Chat.Id,
                formatter.FormatFundingRates(topRates),
                parseMode: ParseMode.Html,
                cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error fetching funding rates");
            await botClient.SendMessage(
                message.Chat.Id,
                "❌ Failed to fetch funding rates. Please try again later.",
                cancellationToken: cancellationToken);
        }
    }

    public async Task HandleShowSettingsAsync(Message message, CancellationToken cancellationToken)
    {
        var userId = message.From!.Id;
        var chatId = message.Chat.Id;
        
        var settings = await userSettingsService.GetOrCreateUserSettingsAsync(userId, chatId);
        
        var sb = new StringBuilder();
        sb.AppendLine("⚙️ <b>Settings Menu</b>\n");
        sb.AppendLine("<b>Current Configuration:</b>");
        
        var notificationsEnabled = settings.NotificationsEnabled;
        var marketsCount = settings.EnabledMarkets.Count;
        var allMarketsEnabled = settings.AllMarketsEnabled;
        
        sb.AppendLine($"🔔 Notifications: {(notificationsEnabled ? "✅ ON" : "❌ OFF")}");
        sb.AppendLine($"⏰ Alert time: {settings.NotificationMinutesBefore} min before");
        var thresholdDisplay = settings.FundingThreshold == 0 ? "All rates" : $"{settings.FundingThreshold * 100:F2}%";
        sb.AppendLine($"📊 Threshold: {thresholdDisplay}");
        
        if (allMarketsEnabled)
        {
            sb.AppendLine($"📈 Markets: All markets ✅");
        }
        else if (marketsCount > 0)
        {
            sb.AppendLine($"📈 Markets: {marketsCount} selected");
        }
        else
        {
            sb.AppendLine($"📈 Markets: None selected ⚠️");
            if (notificationsEnabled)
            {
                sb.AppendLine("\n⚠️ <b>Select markets to receive notifications!</b>");
            }
        }
        
        sb.AppendLine("\nChoose what you want to configure:");
        
        await botClient.SendMessage(
            chatId,
            sb.ToString(),
            parseMode: ParseMode.Html,
            replyMarkup: keyboardService.GetSettingsKeyboard() as InlineKeyboardMarkup,
            cancellationToken: cancellationToken);
    }

    public async Task HandleShowMyMarketsAsync(Message message, CancellationToken cancellationToken)
    {
        var userId = message.From!.Id;
        var chatId = message.Chat.Id;
        
        var settings = await userSettingsService.GetOrCreateUserSettingsAsync(userId, chatId);
        
        if (!settings.EnabledMarkets.Any())
        {
            await botClient.SendMessage(
                chatId,
                "📈 You haven't selected any markets yet.\n" +
                "Use Settings → Select Markets to choose markets to monitor.",
                cancellationToken: cancellationToken);
            return;
        }
        
        await botClient.SendMessage(
            chatId,
            "⏳ Fetching your markets data...",
            cancellationToken: cancellationToken);
        
        try
        {
            var rates = await exchangeApiClient.GetLatestFundingRatesAsync(
                settings.EnabledMarkets, cancellationToken);
            
            await botClient.SendMessage(
                chatId,
                formatter.FormatMarketsSummary(rates),
                parseMode: ParseMode.Html,
                cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error fetching market data");
            await botClient.SendMessage(
                chatId,
                "❌ Failed to fetch market data. Please try again later.",
                cancellationToken: cancellationToken);
        }
    }

    public async Task HandleShowMarketOverviewAsync(Message message, CancellationToken cancellationToken)
    {
        await botClient.SendMessage(
            message.Chat.Id,
            "⏳ Analyzing market data...",
            cancellationToken: cancellationToken);

        try
        {
            var (_, allMarkets) = await exchangeApiClient.GetMarketsWithFundingAsync(cancellationToken);
            
            await botClient.SendMessage(
                message.Chat.Id,
                formatter.FormatMarketOverview(allMarkets),
                parseMode: ParseMode.Html,
                cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error fetching market overview data");
            await botClient.SendMessage(
                message.Chat.Id,
                "❌ Failed to fetch market overview. Please try again later.",
                cancellationToken: cancellationToken);
        }
    }

    public async Task HandleToggleNotificationsAsync(Message message, CancellationToken cancellationToken)
    {
        var userId = message.From!.Id;
        var chatId = message.Chat.Id;
        var settings = await userSettingsService.GetUserSettingsAsync(userId);
        
        if (settings == null)
        {
            settings = await userSettingsService.GetOrCreateUserSettingsAsync(userId, chatId);
        }
        
        var enabled = await userSettingsService.ToggleNotificationsAsync(userId);
        
        var sb = new StringBuilder();
        if (enabled)
        {
            if (!settings.AllMarketsEnabled && !settings.EnabledMarkets.Any())
            {
                sb.AppendLine("⚠️ <b>Notifications ENABLED but INACTIVE!</b>\n");
                sb.AppendLine("❌ <b>You won't receive any alerts because no markets are selected!</b>\n");
                sb.AppendLine("To start receiving notifications:");
                sb.AppendLine("1. Go to ⚙️ Settings");
                sb.AppendLine("2. Select 📈 Markets");
                sb.AppendLine("3. Choose markets to monitor");
            }
            else
            {
                sb.AppendLine("✅ <b>Notifications ENABLED!</b>\n");
                sb.AppendLine("You will now receive alerts when:");
                sb.AppendLine($"• Funding is in {settings.NotificationMinutesBefore} minutes");
                var thresholdInfo = settings.FundingThreshold == 0
                    ? "• For ALL funding rates"
                    : $"• Rate is above {settings.FundingThreshold * 100:F2}%";
                sb.AppendLine(thresholdInfo);
                
                if (settings.AllMarketsEnabled)
                {
                    sb.AppendLine("• For ALL available markets");
                }
                else
                {
                    sb.AppendLine($"• For {settings.EnabledMarkets.Count} selected markets");
                }
            }
        }
        else
        {
            sb.AppendLine("🔴 <b>Notifications DISABLED!</b>\n");
            sb.AppendLine("You won't receive any funding alerts.");
            sb.AppendLine("\n<i>Press '🔔 Notifications' again to turn them back on</i>");
        }
        
        await botClient.SendMessage(
            chatId,
            sb.ToString(),
            parseMode: ParseMode.Html,
            replyMarkup: keyboardService.GetNotificationResponseKeyboard() as InlineKeyboardMarkup,
            cancellationToken: cancellationToken);
    }
}