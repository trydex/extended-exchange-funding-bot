using System.ComponentModel.DataAnnotations;

namespace ExtendedExchangeBot.Data.Entities;

public enum Platform
{
    Telegram,
    Discord
}

public class UserSettingsEntity
{
    [Key]
    public long UserId { get; set; }
    
    public long ChatId { get; set; }
    
    public Platform Platform { get; set; } = Platform.Telegram;
    
    public ulong? DiscordUserId { get; set; }
    
    public ulong? DiscordChannelId { get; set; }
    
    public int NotificationMinutesBefore { get; set; } = 15;
    
    public double FundingThreshold { get; set; } = 0.0001;
    
    public bool AllMarketsEnabled { get; set; } = true;
    
    public bool NotificationsEnabled { get; set; } = true;
    
    [MaxLength(50)]
    public string Timezone { get; set; } = "UTC";
    
    public DateTime CreatedAt { get; set; }
    
    public DateTime UpdatedAt { get; set; }
    
    public ICollection<UserMarketEntity> UserMarkets { get; set; } = [];
    public ICollection<NotificationHistoryEntity> NotificationHistory { get; set; } = [];
}