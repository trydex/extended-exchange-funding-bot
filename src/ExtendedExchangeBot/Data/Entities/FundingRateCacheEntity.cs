using System.ComponentModel.DataAnnotations;

namespace ExtendedExchangeBot.Data.Entities;

public class FundingRateCacheEntity
{
    public int Id { get; set; }
    
    [MaxLength(20)]
    public string Market { get; set; } = string.Empty;
    
    public decimal Rate { get; set; }
    
    public DateTime NextFundingTime { get; set; }
    
    public int TimeUntilFundingMinutes { get; set; }
    
    public bool IsLong { get; set; }
    
    public DateTime CachedAt { get; set; }
    
    public DateTime ExpiresAt { get; set; }
}