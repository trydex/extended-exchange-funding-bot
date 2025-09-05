using System.ComponentModel.DataAnnotations;

namespace ExtendedExchangeBot.Data.Entities;

public class MarketEntity
{
    [Key]
    [MaxLength(20)]
    public string Symbol { get; set; } = string.Empty;
    
    public bool IsActive { get; set; } = true;
}