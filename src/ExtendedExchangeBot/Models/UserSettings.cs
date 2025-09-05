using ExtendedExchangeBot.Data.Entities;

namespace ExtendedExchangeBot.Models;

public class UserSettings
{
    public long UserId { get; set; }
    public long ChatId { get; set; }
    public Platform Platform { get; set; } = Platform.Telegram;
    public ulong? DiscordUserId { get; set; }
    public ulong? DiscordChannelId { get; set; }
    public int NotificationMinutesBefore { get; set; } = 15;
    public double FundingThreshold { get; set; } = 0.0001;
    public List<string> EnabledMarkets { get; set; } = [];
    public bool AllMarketsEnabled { get; set; } = true;
    public bool NotificationsEnabled { get; set; } = true;
    public string Timezone { get; set; } = "UTC";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

public class NotificationAlert
{
    public long UserId { get; set; }
    public long ChatId { get; set; }
    public Platform Platform { get; set; } = Platform.Telegram;
    public ulong? DiscordUserId { get; set; }
    public ulong? DiscordChannelId { get; set; }
    public string Market { get; set; } = string.Empty;
    public decimal FundingRate { get; set; }
    public int TimeUntilFunding { get; set; }
    public AlertType Type { get; set; }
}

public enum AlertType
{
    Time,
    Threshold
}