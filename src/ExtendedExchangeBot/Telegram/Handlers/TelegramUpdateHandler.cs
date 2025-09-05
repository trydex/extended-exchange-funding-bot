using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace ExtendedExchangeBot.Telegram.Handlers;

public class TelegramUpdateHandler(
    TelegramCommandHandler commandHandler,
    TelegramCallbackHandler callbackHandler,
    ILogger<TelegramUpdateHandler> logger)
{
    public async Task HandleUpdateAsync(ITelegramBotClient botClient, Update update, CancellationToken cancellationToken)
    {
        try
        {
            var handler = update.Type switch
            {
                UpdateType.Message => HandleMessageAsync(update.Message!, cancellationToken),
                UpdateType.CallbackQuery => callbackHandler.HandleCallbackQueryAsync(update.CallbackQuery!, cancellationToken),
                _ => Task.CompletedTask
            };
            
            await handler;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error handling update");
        }
    }

    private async Task HandleMessageAsync(Message message, CancellationToken cancellationToken)
    {
        if (message.Text is null)
            return;
        
        var handler = message.Text switch
        {
            "/start" or "/menu" => commandHandler.HandleStartCommandAsync(message, cancellationToken),
            "/help" => commandHandler.HandleHelpCommandAsync(message, cancellationToken),
            "📊 Top Funding Rates" => commandHandler.HandleGetFundingRatesAsync(message, cancellationToken),
            "📊 Market Overview" => commandHandler.HandleShowMarketOverviewAsync(message, cancellationToken),
            "⚙️ Settings" => commandHandler.HandleShowSettingsAsync(message, cancellationToken),
            "📈 My Markets Rates" => commandHandler.HandleShowMyMarketsAsync(message, cancellationToken),
            "🔔 Toggle notifications" => commandHandler.HandleToggleNotificationsAsync(message, cancellationToken),
            "ℹ️ Help" => commandHandler.HandleHelpCommandAsync(message, cancellationToken),
            _ => Task.CompletedTask
        };
        
        await handler;
    }

    public Task HandlePollingErrorAsync(ITelegramBotClient botClient, Exception exception, CancellationToken cancellationToken)
    {
        logger.LogError(exception, "Telegram polling error");
        return Task.CompletedTask;
    }
}