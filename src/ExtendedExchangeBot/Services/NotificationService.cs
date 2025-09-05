using Discord;
using Discord.WebSocket;
using ExtendedExchangeBot.Data;
using ExtendedExchangeBot.Data.Entities;
using ExtendedExchangeBot.Discord.Services;
using ExtendedExchangeBot.Interfaces;
using ExtendedExchangeBot.Models;
using Microsoft.EntityFrameworkCore;
using Telegram.Bot;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Types.Enums;

namespace ExtendedExchangeBot.Services;

public class NotificationService(
    ITelegramBotClient telegramBotClient,
    IUserSettingsService userSettingsService,
    IMessageFormatter formatter,
    IServiceProvider serviceProvider,
    ILogger<NotificationService> logger) : INotificationService
{

    public async Task CheckAndSendNotificationsAsync(List<FundingRateSnapshot> fundingRates)
    {
        logger.LogInformation("Checking notifications for {Count} funding rates", fundingRates.Count);
        
        var activeUsers = await userSettingsService.GetAllActiveUsersAsync();
        logger.LogInformation("Found {Count} active users", activeUsers.Count);
        
        var enabledUsers = activeUsers.Where(u => u.NotificationsEnabled).ToList();
        logger.LogInformation("{Count} users have notifications enabled", enabledUsers.Count);
        
        foreach (var user in enabledUsers)
        {
            var alerts = await CheckUserAlertsAsync(user, fundingRates);
            
            if (alerts.Any())
            {
                logger.LogInformation("Found {Count} alerts for user {UserId} on {Platform}", 
                    alerts.Count, user.UserId, user.Platform);
                
                await SendBatchedNotificationAsync(user, alerts);
            }
        }
    }

    private async Task<List<NotificationAlert>> CheckUserAlertsAsync(UserSettings userSettings, List<FundingRateSnapshot> fundingRates)
    {
        var alerts = new List<NotificationAlert>();
        
        logger.LogDebug("Checking alerts for user {UserId} ({Platform}), NotifMinutes={Minutes}, Threshold={Threshold}, AllMarkets={AllMarkets}, EnabledMarkets={Markets}",
            userSettings.UserId, userSettings.Platform, userSettings.NotificationMinutesBefore, 
            userSettings.FundingThreshold, userSettings.AllMarketsEnabled, userSettings.EnabledMarkets.Count);
        
        if (!userSettings.AllMarketsEnabled && !userSettings.EnabledMarkets.Any())
        {
            logger.LogDebug("User {UserId} has no enabled markets and AllMarketsEnabled is false, skipping notifications", userSettings.UserId);
            return alerts;
        }

        using var scope = serviceProvider.CreateScope();
        await using var context = scope.ServiceProvider.GetRequiredService<BotDbContext>();
        
        foreach (var rate in fundingRates)
        {
            if (!userSettings.AllMarketsEnabled && !userSettings.EnabledMarkets.Contains(rate.Market))
                continue;
            
            var notificationWindowStart = rate.NextFundingTime.AddHours(-1);
            var notificationWindowEnd = rate.NextFundingTime;
            
            var alreadySentForThisFunding = await context.NotificationHistory.AnyAsync(
                h => h.UserId == userSettings.UserId 
                && h.Market == rate.Market 
                && h.SentAt >= notificationWindowStart
                && h.SentAt <= notificationWindowEnd);
            
            if (alreadySentForThisFunding)
            {
                logger.LogDebug("Notification already sent for user {UserId}, market {Market}, funding time {FundingTime} (window: {WindowStart} to {WindowEnd})", 
                    userSettings.UserId, rate.Market, rate.NextFundingTime, notificationWindowStart, notificationWindowEnd);
                continue;
            }
            
            var shouldSendNotification = false;
            var notificationType = AlertType.Time;
            var isTimeWindowActive = rate.TimeUntilFundingMinutes <= userSettings.NotificationMinutesBefore && rate.TimeUntilFundingMinutes > 0;
            var isAboveThreshold = (double)rate.AbsoluteRate >= userSettings.FundingThreshold;
            
            if (isTimeWindowActive)
            {
                var lastNotificationCheck = await context.NotificationHistory
                    .Where(h => h.UserId == userSettings.UserId && h.Market == rate.Market)
                    .OrderByDescending(h => h.SentAt)
                    .Select(h => h.SentAt)
                    .FirstOrDefaultAsync();
                
                var timeSinceLastNotification = DateTime.UtcNow - lastNotificationCheck;
                var minimumInterval = TimeSpan.FromMinutes(Math.Max(5, userSettings.NotificationMinutesBefore - rate.TimeUntilFundingMinutes));
                
                if (lastNotificationCheck == default || timeSinceLastNotification >= minimumInterval)
                {
                    if (userSettings.FundingThreshold == 0 || isAboveThreshold)
                    {
                        shouldSendNotification = true;
                        notificationType = isAboveThreshold && userSettings.FundingThreshold > 0 ? AlertType.Threshold : AlertType.Time;
                        logger.LogDebug("Notification triggered for user {UserId}, market {Market}: TimeUntil={TimeUntil}, Rate={Rate}, Threshold={Threshold}, Type={Type}",
                            userSettings.UserId, rate.Market, rate.TimeUntilFundingMinutes, rate.AbsoluteRate, userSettings.FundingThreshold, notificationType);
                    }
                    else
                    {
                        logger.LogDebug("Rate below threshold for user {UserId}, market {Market}: {Rate} < {Threshold}",
                            userSettings.UserId, rate.Market, rate.AbsoluteRate, userSettings.FundingThreshold);
                    }
                }
                else
                {
                    logger.LogDebug("Notification suppressed for user {UserId}, market {Market}: last notification was {TimeSince} ago, minimum interval is {MinInterval}",
                        userSettings.UserId, rate.Market, timeSinceLastNotification, minimumInterval);
                }
            }
            else
            {
                logger.LogDebug("Outside time window for user {UserId}, market {Market}: {TimeUntil} > {NotifBefore}",
                    userSettings.UserId, rate.Market, rate.TimeUntilFundingMinutes, userSettings.NotificationMinutesBefore);
            }
            
            if (!shouldSendNotification)
            {
                logger.LogDebug("No notification conditions met for user {UserId}, market {Market}: TimeUntil={TimeUntil}, NotifBefore={NotifBefore}, Rate={Rate}, Threshold={Threshold}",
                    userSettings.UserId, rate.Market, rate.TimeUntilFundingMinutes, userSettings.NotificationMinutesBefore, rate.AbsoluteRate, userSettings.FundingThreshold);
            }
            
            if (shouldSendNotification)
            {
                var alert = new NotificationAlert
                {
                    UserId = userSettings.UserId,
                    ChatId = userSettings.ChatId,
                    Market = rate.Market,
                    FundingRate = rate.CurrentRate,
                    TimeUntilFunding = rate.TimeUntilFundingMinutes,
                    Type = notificationType
                };
                
                alert.Platform = userSettings.Platform;
                alert.DiscordUserId = userSettings.DiscordUserId;
                alert.DiscordChannelId = userSettings.DiscordChannelId;
                
                alerts.Add(alert);
            }
        }
        
        await CleanupOldAlertsAsync(context);
        return alerts;
    }

    private async Task SendBatchedNotificationAsync(UserSettings user, List<NotificationAlert> alerts)
    {
        bool success = false;
        try
        {
            if (user.Platform == Platform.Discord)
            {
                var message = formatter.FormatBatchedNotificationAlert(alerts);
                await SendDiscordBatchedNotificationAsync(user, alerts, message);
            }
            else
            {
                const int maxAlertsPerMessage = 15;
                var alertBatches = alerts
                    .OrderBy(a => a.TimeUntilFunding)
                    .ThenByDescending(a => Math.Abs(a.FundingRate))
                    .Chunk(maxAlertsPerMessage)
                    .ToList();
                
                for (int i = 0; i < alertBatches.Count; i++)
                {
                    var batch = alertBatches[i];
                    var isLastBatch = i == alertBatches.Count - 1;
                    var batchNumber = alertBatches.Count > 1 ? $" ({i + 1}/{alertBatches.Count})" : "";
                    
                    var message = formatter.FormatBatchedNotificationAlert(batch.ToList());
                    if (!string.IsNullOrEmpty(batchNumber))
                    {
                        message = message.Replace("</b> 🚨", $"</b> 🚨{batchNumber}")
                                         .Replace("</b> ⏰", $"</b> ⏰{batchNumber}");
                    }
                    
                    await telegramBotClient.SendMessage(
                        user.ChatId,
                        message,
                        parseMode: ParseMode.Html,
                        linkPreviewOptions: new global::Telegram.Bot.Types.LinkPreviewOptions { IsDisabled = false });
                    
                    if (!isLastBatch)
                    {
                        await Task.Delay(500); // Small delay between messages to avoid rate limiting
                    }
                }
            }
            
            success = true;
            logger.LogInformation(
                "Sent batched alert ({Count} markets) to user {UserId} on {Platform}",
                alerts.Count, user.UserId, user.Platform);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to send batched notification to user {UserId} on {Platform}", 
                user.UserId, user.Platform);
        }
        finally
        {
            foreach (var alert in alerts)
            {
                await SaveNotificationHistoryAsync(alert, success);
            }
        }
    }
    
    public async Task SendNotificationAsync(NotificationAlert alert)
    {
        bool success = false;
        try
        {
            var message = formatter.FormatNotificationAlert(
                alert.Market,
                alert.FundingRate,
                alert.TimeUntilFunding,
                alert.Type);
            
            if (alert.Platform == Platform.Discord)
            {
                await SendDiscordNotificationAsync(alert, message);
            }
            else // Telegram
            {
                await telegramBotClient.SendMessage(
                    alert.ChatId,
                    message,
                    parseMode: ParseMode.Html);
            }
            
            success = true;
            logger.LogInformation(
                "Sent {Type} alert to user {UserId} on {Platform} for {Market}",
                alert.Type, alert.UserId, alert.Platform, alert.Market);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to send notification to user {UserId} on {Platform}", 
                alert.UserId, alert.Platform);
        }
        finally
        {
            await SaveNotificationHistoryAsync(alert, success);
        }
    }

    private async Task SendDiscordBatchedNotificationAsync(UserSettings user, List<NotificationAlert> alerts, string message)
    {
        if (!user.DiscordChannelId.HasValue)
        {
            throw new InvalidOperationException($"Discord channel ID not set for user {user.UserId}");
        }

        using var scope = serviceProvider.CreateScope();
        var discordClientService = scope.ServiceProvider.GetService<IDiscordClientService>();
        
        if (discordClientService?.Client == null || discordClientService.Client.ConnectionState != ConnectionState.Connected)
        {
            throw new InvalidOperationException("Discord client is not available or not connected");
        }

        var channel = await discordClientService.Client.GetChannelAsync(user.DiscordChannelId.Value) as IMessageChannel;
        if (channel == null)
        {
            throw new InvalidOperationException($"Discord channel {user.DiscordChannelId} not found");
        }

        // Discord embed limits: max 25 fields, max 6000 chars total
        // We'll show max 24 alerts per embed (leaving 1 field for "more" if needed)
        const int maxAlertsPerEmbed = 24;
        var sortedAlerts = alerts.OrderBy(a => a.TimeUntilFunding).ThenByDescending(a => Math.Abs(a.FundingRate)).ToList();
        var alertBatches = sortedAlerts.Chunk(maxAlertsPerEmbed).ToList();
        
        for (int i = 0; i < alertBatches.Count; i++)
        {
            var batch = alertBatches[i];
            var isLastBatch = i == alertBatches.Count - 1;
            
            var embedBuilder = new EmbedBuilder();
            
            var hasThresholdAlerts = batch.Any(a => a.Type == AlertType.Threshold);
            var hasTimeAlerts = batch.Any(a => a.Type == AlertType.Time);
            
            var title = "FUNDING ALERTS";
            if (hasThresholdAlerts && hasTimeAlerts)
            {
                title = "🚨 FUNDING ALERTS";
            }
            else if (hasThresholdAlerts)
            {
                title = "🚨 FUNDING RATE ALERTS";
            }
            else
            {
                title = "⏰ FUNDING TIME ALERTS";
            }
            
            // Add batch number if multiple batches
            if (alertBatches.Count > 1)
            {
                title += $" ({i + 1}/{alertBatches.Count})";
            }
            
            embedBuilder.WithTitle(title);
            embedBuilder.WithDescription($"**{batch.Length} alert(s) triggered!**\n[Click market names to open Extended Exchange](https://app.extended.exchange)");
            
            var color = hasThresholdAlerts ? new Color(231, 76, 60) : new Color(52, 152, 219);
            embedBuilder.WithColor(color);
            
            var alertPairs = batch.Chunk(2).ToList();
            
            foreach (var pair in alertPairs)
            {
                foreach (var alert in pair)
                {
                    var isPositiveRate = alert.FundingRate > 0;
                    var rateIcon = isPositiveRate ? "🔴" : "🟢";
                    var direction = isPositiveRate ? "S" : "L"; // Shortened
                    var alertIcon = alert.Type == AlertType.Threshold ? "📊" : "";
                    
                    var marketUrl = $"https://app.extended.exchange/perp/{alert.Market}";
                    var fieldName = $"{rateIcon} [{alert.Market}]({marketUrl}) {alertIcon}";
                    var fieldValue = $"**{Math.Abs(alert.FundingRate * 100):F2}%** ({direction})\n⏱ {alert.TimeUntilFunding}min";
                    
                    embedBuilder.AddField(fieldName, fieldValue, true);
                }
            }
            
            var remainingAlerts = alerts.Count - ((i + 1) * maxAlertsPerEmbed);
            if (!isLastBatch && remainingAlerts > 0)
            {
                embedBuilder.WithFooter($"Showing {batch.Length}/{alerts.Count} alerts | {remainingAlerts} more in next message");
            }
            else
            {
                embedBuilder.WithFooter($"Total: {alerts.Count} alert(s) | Extended Exchange");
            }
            
            embedBuilder.WithCurrentTimestamp();
            
            var embed = embedBuilder.Build();
            await channel.SendMessageAsync(embed: embed);
            
            if (!isLastBatch)
            {
                await Task.Delay(500);
            }
        }
    }
    
    private async Task SendDiscordNotificationAsync(NotificationAlert alert, string message)
    {
        if (!alert.DiscordChannelId.HasValue)
        {
            throw new InvalidOperationException($"Discord channel ID not set for user {alert.UserId}");
        }

        using var scope = serviceProvider.CreateScope();
        var discordClientService = scope.ServiceProvider.GetService<IDiscordClientService>();
        
        if (discordClientService?.Client == null || discordClientService.Client.ConnectionState != ConnectionState.Connected)
        {
            throw new InvalidOperationException("Discord client is not available or not connected");
        }

        var channel = await discordClientService.Client.GetChannelAsync(alert.DiscordChannelId.Value) as IMessageChannel;
        if (channel == null)
        {
            throw new InvalidOperationException($"Discord channel {alert.DiscordChannelId} not found");
        }

        var embedBuilder = new EmbedBuilder();
        
        var isPositiveRate = alert.FundingRate > 0;
        var rateIcon = isPositiveRate ? "🔴" : "🟢";
        var direction = isPositiveRate ? "SHORTS RECEIVE" : "LONGS RECEIVE";
        var color = isPositiveRate ? new Color(231, 76, 60) : new Color(46, 204, 113);
        
        if (alert.Type == AlertType.Threshold)
        {
            embedBuilder.WithTitle("🚨 FUNDING RATE ALERT");
            embedBuilder.WithDescription($"**High funding rate detected!**");
        }
        else
        {
            embedBuilder.WithTitle("⏰ FUNDING TIME ALERT");
            embedBuilder.WithDescription($"**Funding payment approaching!**");
        }
        
        embedBuilder.WithColor(color);
        
        embedBuilder.AddField("📊 Market", $"{rateIcon} **{alert.Market}**", true);
        embedBuilder.AddField("💰 Funding Rate", $"**{Math.Abs(alert.FundingRate * 100):F3}%**", true);
        embedBuilder.AddField("⏱️ Time Until", $"**{alert.TimeUntilFunding} minutes**", true);
        
        embedBuilder.AddField("📈 Direction", $"**{direction}**", true);
        var paysText = isPositiveRate ? "Longs Pay" : "Shorts Pay";
        embedBuilder.AddField("💸 Who Pays", paysText, true);
        
        var annualizedRate = Math.Abs(alert.FundingRate) * 100 * 24 * 365;
        embedBuilder.AddField("📅 APR", $"**{annualizedRate:F1}%**", true);
        
        if (alert.Type == AlertType.Threshold)
        {
            embedBuilder.WithFooter("⚡ Rate exceeded your threshold", "https://cdn.discordapp.com/embed/avatars/0.png");
        }
        else
        {
            embedBuilder.WithFooter($"⏱️ Alert triggered {alert.TimeUntilFunding} min before funding", "https://cdn.discordapp.com/embed/avatars/0.png");
        }
        
        embedBuilder.WithCurrentTimestamp();
        
        var embed = embedBuilder.Build();
        await channel.SendMessageAsync(embed: embed);
    }

    private static string ConvertHtmlToDiscordMarkdown(string html)
    {
        return html
            .Replace("<b>", "**")
            .Replace("</b>", "**")
            .Replace("<i>", "_")
            .Replace("</i>", "_")
            .Replace("<code>", "`")
            .Replace("</code>", "`")
            .Replace("&lt;", "<")
            .Replace("&gt;", ">")
            .Replace("&amp;", "&")
            .Replace("&quot;", "\"")
            .Replace("&#x27;", "'")
            .Replace("\n", "\n");
    }

    private async Task SaveNotificationHistoryAsync(NotificationAlert alert, bool success)
    {
        try
        {
            using var scope = serviceProvider.CreateScope();
            await using var context = scope.ServiceProvider.GetRequiredService<BotDbContext>();
            
            var historyEntry = new NotificationHistoryEntity
            {
                UserId = alert.UserId,
                Market = alert.Market,
                FundingRate = alert.FundingRate,
                TimeUntilFunding = alert.TimeUntilFunding,
                AlertType = alert.Type.ToString(),
                SentAt = DateTime.UtcNow,
                Success = success
            };
            
            context.NotificationHistory.Add(historyEntry);
            await context.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to save notification history for user {UserId}", alert.UserId);
        }
    }

    private async Task CleanupOldAlertsAsync(BotDbContext context)
    {
        try
        {
            var cutoffDate = DateTime.UtcNow.AddDays(-7);
            var oldEntries = context.NotificationHistory.Where(h => h.SentAt < cutoffDate);
            context.NotificationHistory.RemoveRange(oldEntries);
            await context.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to cleanup old notification history");
        }
    }
}