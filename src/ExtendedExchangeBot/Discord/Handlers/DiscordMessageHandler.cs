using Discord;
using Discord.WebSocket;
using ExtendedExchangeBot.Discord.Services;

namespace ExtendedExchangeBot.Discord.Handlers;

public class DiscordMessageHandler(
    DiscordCommandHandler commandHandler,
    ILogger<DiscordMessageHandler> logger)
{
    public async Task HandleMessageAsync(IMessage message)
    {
        try
        {
            var text = message.Content.Trim();
            
            var handler = text switch
            {
                "/start" => commandHandler.HandleStartCommandAsync(message),
                "/help" => commandHandler.HandleHelpCommandAsync(message),
                "📊 Top Funding Rates" => commandHandler.HandleGetFundingRatesAsync(message),
                "📊 Market Overview" => commandHandler.HandleShowMarketOverviewAsync(message),
                "⚙️ Settings" => commandHandler.HandleShowSettingsAsync(message),
                "📈 My Markets Rates" => commandHandler.HandleShowMyMarketsAsync(message),
                "🔔 Toggle notifications" => commandHandler.HandleToggleNotificationsAsync(message),
                "ℹ️ Help" => commandHandler.HandleHelpCommandAsync(message),
                _ => HandleUnknownCommand(message)
            };
            
            await handler;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error handling message from user {UserId}", message.Author.Id);
        }
    }

    private async Task HandleUnknownCommand(IMessage message)
    {
        if (message.Content.StartsWith("/"))
        {
            var isSlashCommand = message.Content.ToLower() switch
            {
                "/start" or "/help" or "/funding" or "/overview" or "/settings" or "/mymarkets" or "/notifications" => true,
                _ => false
            };
            
            if (isSlashCommand)
            {
                await message.Channel.SendMessageAsync(
                    "💡 Please use Discord's slash commands instead! Type `/` to see available commands.\n\n" +
                    "Or use the buttons below to navigate:",
                    components: new DiscordComponentService(null!).GetMainMenuComponents());
            }
            else
            {
                await message.Channel.SendMessageAsync(
                    "Unknown command. Type `/help` or click the help button below.",
                    components: new DiscordComponentService(null!).GetMainMenuComponents());
            }
        }
    }
}