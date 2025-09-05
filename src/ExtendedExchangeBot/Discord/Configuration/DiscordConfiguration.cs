namespace ExtendedExchangeBot.Discord.Configuration;

public class DiscordConfiguration
{
    public string BotToken { get; init; } = string.Empty;
    public ulong? GuildId { get; init; }
}