using Discord;
using Discord.WebSocket;

namespace ExtendedExchangeBot.Discord.Services;

public interface IDiscordClientService
{
    DiscordSocketClient? Client { get; }
    void SetClient(DiscordSocketClient client);
}

public class DiscordClientService : IDiscordClientService
{
    public DiscordSocketClient? Client { get; private set; }

    public void SetClient(DiscordSocketClient client)
    {
        Client = client;
    }
}