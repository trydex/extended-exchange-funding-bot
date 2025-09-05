using ExtendedExchangeBot.Telegram.Handlers;
using Telegram.Bot;
using Telegram.Bot.Polling;
using Telegram.Bot.Types;

namespace ExtendedExchangeBot.Telegram.Services;

public class TelegramBotService(
    ITelegramBotClient botClient,
    TelegramUpdateHandler updateHandler,
    ILogger<TelegramBotService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var receiverOptions = new ReceiverOptions
        {
            AllowedUpdates = []
        };

        var me = await botClient.GetMe(stoppingToken);
        logger.LogInformation("Bot {Username} started successfully", me.Username);

        await botClient.ReceiveAsync(
            updateHandler.HandleUpdateAsync,
            updateHandler.HandlePollingErrorAsync,
            receiverOptions,
            stoppingToken);
    }
}