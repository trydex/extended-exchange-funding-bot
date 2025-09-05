using System.ComponentModel.DataAnnotations;

namespace ExtendedExchangeBot.Data.Entities;

public class UserMarketEntity
{
    public long UserId { get;set; }
    
    [MaxLength(20)]
    public string MarketSymbol { get;set; } = string.Empty;
    
    public DateTime AddedAt { get;set; } = DateTime.UtcNow;
    
    public UserSettingsEntity User { get;set; } = null!;
    public MarketEntity Market { get;set; } = null!;
}