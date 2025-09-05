using System.Globalization;
using System.Text;
using ExtendedExchangeBot.Constants;
using ExtendedExchangeBot.Interfaces;
using ExtendedExchangeBot.Models;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;

namespace ExtendedExchangeBot.Telegram.Handlers;

public class TelegramCallbackHandler(
    ITelegramBotClient botClient,
    IUserSettingsService userSettingsService,
    IKeyboardService keyboardService,
    ILogger<TelegramCallbackHandler> logger)
{
    public async Task HandleCallbackQueryAsync(CallbackQuery callbackQuery, CancellationToken cancellationToken)
    {
        var data = callbackQuery.Data;
        var userId = callbackQuery.From.Id;
        
        await botClient.AnswerCallbackQuery(callbackQuery.Id, cancellationToken: cancellationToken);
        
        try
        {
            switch (data)
            {
                case CallbackDataConstants.Settings:
                    await HandleSettingsCallbackAsync(callbackQuery, cancellationToken);
                    break;
                case CallbackDataConstants.SettingsMenu.Time:
                    await HandleTimeSelectionCallbackAsync(callbackQuery, cancellationToken);
                    break;
                case CallbackDataConstants.SettingsMenu.Threshold:
                    await HandleThresholdSelectionCallbackAsync(callbackQuery, cancellationToken);
                    break;
                case CallbackDataConstants.SettingsMenu.Markets:
                    await HandleMarketsSelectionCallbackAsync(callbackQuery, cancellationToken);
                    break;
                case CallbackDataConstants.SettingsMenu.Toggle:
                    await HandleToggleNotificationsCallbackAsync(callbackQuery, cancellationToken);
                    break;
                case CallbackDataConstants.SettingsMenu.Timezone:
                    await HandleTimezoneCallbackAsync(callbackQuery, cancellationToken);
                    break;
                case CallbackDataConstants.BackToMain:
                    await HandleBackToMainCallbackAsync(callbackQuery, cancellationToken);
                    break;
                default:
                    if (data!.StartsWith(CallbackDataConstants.Prefixes.Time))
                        await HandleTimeValueCallbackAsync(callbackQuery, cancellationToken);
                    else if (data.StartsWith(CallbackDataConstants.Prefixes.Threshold))
                        await HandleThresholdValueCallbackAsync(callbackQuery, cancellationToken);
                    else if (data == "market_all")
                        await HandleAllMarketsToggleCallbackAsync(callbackQuery, cancellationToken);
                    else if (data.StartsWith(CallbackDataConstants.Prefixes.Market))
                        await HandleMarketToggleCallbackAsync(callbackQuery, cancellationToken);
                    else if (data.StartsWith("markets_page_"))
                        await HandleMarketsPageCallbackAsync(callbackQuery, cancellationToken);
                    break;
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error handling callback query: {Data}", data);
        }
    }

    private async Task HandleSettingsCallbackAsync(CallbackQuery query, CancellationToken cancellationToken)
    {
        var userId = query.From.Id;
        var chatId = query.Message!.Chat.Id;
        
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
        
        await botClient.EditMessageText(
            query.Message!.Chat.Id,
            query.Message.MessageId,
            sb.ToString(),
            parseMode: ParseMode.Html,
            replyMarkup: keyboardService.GetSettingsKeyboard() as InlineKeyboardMarkup,
            cancellationToken: cancellationToken);
    }

    private async Task HandleTimeSelectionCallbackAsync(CallbackQuery query, CancellationToken cancellationToken)
    {
        await botClient.EditMessageText(
            query.Message!.Chat.Id,
            query.Message.MessageId,
            "⏰ <b>Notification Time</b>\n\nSelect how many minutes before funding to receive alerts:",
            parseMode: ParseMode.Html,
            replyMarkup: keyboardService.GetTimeSelectionKeyboard() as InlineKeyboardMarkup,
            cancellationToken: cancellationToken);
    }

    private async Task HandleThresholdSelectionCallbackAsync(CallbackQuery query, CancellationToken cancellationToken)
    {
        await botClient.EditMessageText(
            query.Message!.Chat.Id,
            query.Message.MessageId,
            "📊 <b>Funding Rate Threshold</b>\n\nSelect minimum funding rate for alerts:",
            parseMode: ParseMode.Html,
            replyMarkup: keyboardService.GetThresholdSelectionKeyboard() as InlineKeyboardMarkup,
            cancellationToken: cancellationToken);
    }

    private async Task HandleMarketsSelectionCallbackAsync(CallbackQuery query, CancellationToken cancellationToken)
    {
        var userId = query.From.Id;
        var chatId = query.Message!.Chat.Id;
        var settings = await userSettingsService.GetOrCreateUserSettingsAsync(userId, chatId);
        var selectedMarkets = settings.EnabledMarkets;
        var allMarketsEnabled = settings.AllMarketsEnabled;
        
        var keyboard = await keyboardService.GetMarketsKeyboardAsync(selectedMarkets, allMarketsEnabled, 0, cancellationToken);
        
        await botClient.EditMessageText(
            query.Message!.Chat.Id,
            query.Message.MessageId,
            "📈 <b>Select Markets</b>\n\nChoose which markets to monitor (tap to toggle):",
            parseMode: ParseMode.Html,
            replyMarkup: keyboard as InlineKeyboardMarkup,
            cancellationToken: cancellationToken);
    }

    private async Task HandleToggleNotificationsCallbackAsync(CallbackQuery query, CancellationToken cancellationToken)
    {
        var userId = query.From.Id;
        var enabled = await userSettingsService.ToggleNotificationsAsync(userId);
        
        await botClient.AnswerCallbackQuery(
            query.Id,
            $"Notifications {(enabled ? "enabled" : "disabled")}!",
            cancellationToken: cancellationToken);
        
        await botClient.EditMessageText(
            query.Message!.Chat.Id,
            query.Message.MessageId,
            $"🔔 Notifications have been <b>{(enabled ? "enabled" : "disabled")}</b>!",
            parseMode: ParseMode.Html,
            replyMarkup: keyboardService.GetSettingsKeyboard() as InlineKeyboardMarkup,
            cancellationToken: cancellationToken);
    }

    private async Task HandleTimeValueCallbackAsync(CallbackQuery query, CancellationToken cancellationToken)
    {
        var minutes = int.Parse(query.Data!.Replace(CallbackDataConstants.Prefixes.Time, ""));
        var userId = query.From.Id;
        
        var success = await userSettingsService.UpdateNotificationTimeAsync(userId, minutes);
        
        if (success)
        {
            await botClient.AnswerCallbackQuery(
                query.Id,
                $"Notification time set to {minutes} minutes!",
                cancellationToken: cancellationToken);
            
            await botClient.EditMessageText(
                query.Message!.Chat.Id,
                query.Message.MessageId,
                $"✅ Notification time updated to <b>{minutes} minutes</b> before funding!",
                parseMode: ParseMode.Html,
                replyMarkup: keyboardService.GetSettingsKeyboard() as InlineKeyboardMarkup,
                cancellationToken: cancellationToken);
        }
    }

    private async Task HandleThresholdValueCallbackAsync(CallbackQuery query, CancellationToken cancellationToken)
    {
        var thresholdString = query.Data!.Replace(CallbackDataConstants.Prefixes.Threshold, "");
        var threshold = double.Parse(thresholdString, CultureInfo.InvariantCulture);
        var userId = query.From.Id;
        
        var success = await userSettingsService.UpdateFundingThresholdAsync(userId, threshold);
        
        if (success)
        {
            var thresholdMessage = threshold == 0 
                ? "All rates (no threshold)" 
                : $"{threshold * 100}%";
                
            await botClient.AnswerCallbackQuery(
                query.Id,
                $"Threshold set to {thresholdMessage}!",
                cancellationToken: cancellationToken);
            
            await botClient.EditMessageText(
                query.Message!.Chat.Id,
                query.Message.MessageId,
                $"✅ Funding threshold updated to <b>{thresholdMessage}</b>!",
                parseMode: ParseMode.Html,
                replyMarkup: keyboardService.GetSettingsKeyboard() as InlineKeyboardMarkup,
                cancellationToken: cancellationToken);
        }
    }

    private async Task HandleAllMarketsToggleCallbackAsync(CallbackQuery query, CancellationToken cancellationToken)
    {
        var userId = query.From.Id;
        var chatId = query.Message!.Chat.Id;
        var settings = await userSettingsService.GetOrCreateUserSettingsAsync(userId, chatId);
        
        settings.AllMarketsEnabled = !settings.AllMarketsEnabled;
        
        if (settings.AllMarketsEnabled)
        {
            settings.EnabledMarkets.Clear();
            await botClient.AnswerCallbackQuery(
                query.Id,
                "All markets selected for monitoring",
                cancellationToken: cancellationToken);
        }
        else
        {
            await botClient.AnswerCallbackQuery(
                query.Id,
                "All markets monitoring disabled",
                cancellationToken: cancellationToken);
        }
        
        settings.UpdatedAt = DateTime.UtcNow;
        await userSettingsService.SaveUserSettingsAsync(settings);
        
        var currentPage = ExtractCurrentPageFromMessage(query.Message);
        var keyboard = await keyboardService.GetMarketsKeyboardAsync(settings.EnabledMarkets, settings.AllMarketsEnabled, currentPage, cancellationToken);
        
        await botClient.EditMessageText(
            query.Message!.Chat.Id,
            query.Message.MessageId,
            "📈 <b>Select Markets</b>\n\nChoose which markets to monitor (tap to toggle):",
            parseMode: ParseMode.Html,
            replyMarkup: keyboard as InlineKeyboardMarkup,
            cancellationToken: cancellationToken);
    }
    
    private async Task HandleMarketToggleCallbackAsync(CallbackQuery query, CancellationToken cancellationToken)
    {
        var market = query.Data!.Replace(CallbackDataConstants.Prefixes.Market, "");
        var userId = query.From.Id;
        var chatId = query.Message!.Chat.Id;
        
        var settings = await userSettingsService.GetOrCreateUserSettingsAsync(userId, chatId);
        
        if (settings.AllMarketsEnabled)
        {
            settings.AllMarketsEnabled = false;
            settings.EnabledMarkets.Clear();
            settings.EnabledMarkets.Add(market);
            await botClient.AnswerCallbackQuery(
                query.Id,
                $"Switched to specific markets. {market} added to monitoring",
                cancellationToken: cancellationToken);
        }
        else if (settings.EnabledMarkets.Contains(market))
        {
            settings.EnabledMarkets.Remove(market);
            await botClient.AnswerCallbackQuery(
                query.Id,
                $"{market} removed from monitoring",
                cancellationToken: cancellationToken);
        }
        else
        {
            settings.EnabledMarkets.Add(market);
            await botClient.AnswerCallbackQuery(
                query.Id,
                $"{market} added to monitoring",
                cancellationToken: cancellationToken);
        }
        
        settings.UpdatedAt = DateTime.UtcNow;
        await userSettingsService.SaveUserSettingsAsync(settings);
        
        var currentPage = ExtractCurrentPageFromMessage(query.Message);
        var keyboard = await keyboardService.GetMarketsKeyboardAsync(settings.EnabledMarkets, settings.AllMarketsEnabled, currentPage, cancellationToken);
        
        await botClient.EditMessageText(
            query.Message!.Chat.Id,
            query.Message.MessageId,
            "📈 <b>Select Markets</b>\n\nChoose which markets to monitor (tap to toggle):",
            parseMode: ParseMode.Html,
            replyMarkup: keyboard as InlineKeyboardMarkup,
            cancellationToken: cancellationToken);
    }
    
    private int ExtractCurrentPageFromMessage(Message? message)
    {
        if (message?.ReplyMarkup?.InlineKeyboard == null) return 0;
        
        foreach (var row in message.ReplyMarkup.InlineKeyboard)
        {
            foreach (var button in row)
            {
                if (button.CallbackData?.StartsWith("page_info") == true && button.Text != null)
                {
                    var match = System.Text.RegularExpressions.Regex.Match(button.Text, @"Page (\d+)/");
                    if (match.Success && int.TryParse(match.Groups[1].Value, out var page))
                    {
                        return page - 1;
                    }
                }
            }
        }
        
        return 0;
    }

    private async Task HandleBackToMainCallbackAsync(CallbackQuery query, CancellationToken cancellationToken)
    {
        await botClient.EditMessageText(
            query.Message!.Chat.Id,
            query.Message.MessageId,
            "Use the menu buttons below to navigate:",
            parseMode: ParseMode.Html,
            cancellationToken: cancellationToken);
    }
    
    private async Task HandleTimezoneCallbackAsync(CallbackQuery query, CancellationToken cancellationToken)
    {
        await botClient.EditMessageText(
            query.Message!.Chat.Id,
            query.Message.MessageId,
            "🌍 <b>Timezone Selection</b>\n\n" +
            "⚠️ <i>Timezone selection is coming soon!</i>\n\n" +
            "Currently all times are shown in UTC.",
            parseMode: ParseMode.Html,
            replyMarkup: new InlineKeyboardMarkup(
                InlineKeyboardButton.WithCallbackData("◀️ Back", CallbackDataConstants.Settings)),
            cancellationToken: cancellationToken);
    }
    
    private async Task HandleMarketsPageCallbackAsync(CallbackQuery query, CancellationToken cancellationToken)
    {
        var pageStr = query.Data!.Replace("markets_page_", "");
        if (!int.TryParse(pageStr, out var page))
        {
            await botClient.AnswerCallbackQuery(query.Id, "Invalid page", cancellationToken: cancellationToken);
            return;
        }
        
        var userId = query.From.Id;
        var chatId = query.Message!.Chat.Id;
        var settings = await userSettingsService.GetOrCreateUserSettingsAsync(userId, chatId);
        var selectedMarkets = settings.EnabledMarkets;
        var allMarketsEnabled = settings.AllMarketsEnabled;
        
        var keyboard = await keyboardService.GetMarketsKeyboardAsync(selectedMarkets, allMarketsEnabled, page, cancellationToken);
        
        await botClient.EditMessageText(
            query.Message!.Chat.Id,
            query.Message.MessageId,
            "📈 <b>Select Markets</b>\n\nChoose which markets to monitor (tap to toggle):",
            parseMode: ParseMode.Html,
            replyMarkup: keyboard as InlineKeyboardMarkup,
            cancellationToken: cancellationToken);
    }
}