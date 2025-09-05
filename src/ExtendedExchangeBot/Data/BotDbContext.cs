using ExtendedExchangeBot.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace ExtendedExchangeBot.Data;

public class BotDbContext(DbContextOptions<BotDbContext> options) : DbContext(options)
{
    public DbSet<UserSettingsEntity> UserSettings { get; init; }
    public DbSet<NotificationHistoryEntity> NotificationHistory { get; init; }
    public DbSet<FundingRateCacheEntity> FundingRateCache { get; init; }
    public DbSet<MarketEntity> Markets { get; init; }
    public DbSet<UserMarketEntity> UserMarkets { get; init; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<UserSettingsEntity>(entity =>
        {
            entity.HasKey(e => e.UserId);
            entity.HasIndex(e => e.ChatId);
            entity.Property(e => e.AllMarketsEnabled).HasDefaultValue(true);
            entity.Property(e => e.NotificationsEnabled).HasDefaultValue(true);
            entity.Property(e => e.NotificationMinutesBefore).HasDefaultValue(15);
            entity.Property(e => e.FundingThreshold).HasDefaultValue(0.01);
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("datetime('now')");
            entity.Property(e => e.UpdatedAt).HasDefaultValueSql("datetime('now')");
        });

        modelBuilder.Entity<NotificationHistoryEntity>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.UserId, e.Market, e.SentAt });
            entity.HasOne(e => e.User)
                .WithMany(u => u.NotificationHistory)
                .HasForeignKey(e => e.UserId);
        });

        modelBuilder.Entity<FundingRateCacheEntity>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.Market, e.CachedAt });
        });

        modelBuilder.Entity<MarketEntity>(entity =>
        {
            entity.HasKey(e => e.Symbol);
            entity.Property(e => e.Symbol).HasMaxLength(20);
        });

        modelBuilder.Entity<UserMarketEntity>(entity =>
        {
            entity.HasKey(e => new { e.UserId, e.MarketSymbol });
            entity.HasOne(e => e.User)
                .WithMany(u => u.UserMarkets)
                .HasForeignKey(e => e.UserId);
            entity.HasOne(e => e.Market)
                .WithMany()
                .HasForeignKey(e => e.MarketSymbol);
        });
    }
}