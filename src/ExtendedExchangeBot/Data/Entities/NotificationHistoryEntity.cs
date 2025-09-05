using System.ComponentModel.DataAnnotations;

namespace ExtendedExchangeBot.Data.Entities;

public class NotificationHistoryEntity
{
    public int Id { get; set; }
    
    public long UserId { get; set; }
    
    [MaxLength(20)]
    public string Market { get; set; } = string.Empty;
    
    public decimal FundingRate { get; set; }
    
    public int TimeUntilFunding { get; set; }
    
    [MaxLength(20)]
    public string AlertType { get; set; } = string.Empty;
    
    public DateTime SentAt { get; set; }
    
    public bool Success { get; set; }
    
    public UserSettingsEntity User { get; set; } = null!;
}