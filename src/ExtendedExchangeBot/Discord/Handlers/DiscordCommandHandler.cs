using System.Text;
using Discord;
using Discord.WebSocket;
using ExtendedExchangeBot.Data.Entities;
using ExtendedExchangeBot.Discord.Services;
using ExtendedExchangeBot.Interfaces;
using ExtendedExchangeBot.Models;

namespace ExtendedExchangeBot.Discord.Handlers;

public class DiscordCommandHandler(
    IUserSettingsService userSettingsService,
    IExchangeApiClient exchangeApiClient,
    IMessageFormatter formatter,
    IDiscordComponentService componentService,
    ILogger<DiscordCommandHandler> logger)
{
    public async Task HandleStartCommandAsync(IMessage message)
    {
        var userId = message.Author.Id;
        var channelId = message.Channel.Id;
        
        var settings = await userSettingsService.GetOrCreateUserSettingsAsync((long)userId, (long)channelId, Platform.Discord, userId, channelId);
        
        var embed = new EmbedBuilder()
            .WithTitle("👋 Welcome to Extended Exchange Funding Rate Bot!")
            .WithDescription($"Hello {message.Author.Username}! I'm your funding rate tracking bot.")
            .AddField("🤖 What I can do:", 
                "• 📊 Track funding rates across all perpetual markets\n" +
                "• 🔔 Send alerts before funding (customizable timing)\n" +
                "• 📈 Monitor specific markets you're interested in\n" +
                "• ⚡ Show top 5 highest funding rates for longs/shorts")
            .AddField("🚀 Quick Start:",
                "1️⃣ Click **'📊 Top Funding Rates'** to see top rates\n" +
                "2️⃣ Click **'⚙️ Settings'** to configure notifications\n" +
                "3️⃣ Click **'🔔 Toggle notifications'** to turn alerts ON/OFF")
            .AddField("📍 Current Status", 
                $"Notifications are {(settings.NotificationsEnabled ? "✅ **ON**" : "❌ **OFF**")}")
            .WithFooter("💡 Tip: Set up notifications to get alerts before funding!")
            .WithColor(Color.Blue)
            .WithCurrentTimestamp()
            .Build();
        
        await message.Channel.SendMessageAsync(
            embed: embed,
            components: componentService.GetMainMenuComponents());
    }

    public async Task HandleHelpCommandAsync(IMessage message)
    {
        var helpText = formatter.FormatHelpMessage();
        
        var embed = new EmbedBuilder()
            .WithTitle("ℹ️ Help & Commands")
            .WithDescription(ConvertHtmlToMarkdown(helpText))
            .WithColor(Color.Blue)
            .Build();
        
        await message.Channel.SendMessageAsync(embed: embed);
    }

    public async Task HandleGetFundingRatesAsync(IMessage message)
    {
        await message.Channel.SendMessageAsync("⏳ Fetching latest funding rates...");
        
        try
        {
            var topRates = await exchangeApiClient.GetTopFundingRatesAsync(5, null, CancellationToken.None);
            
            var embedBuilder = new EmbedBuilder()
                .WithTitle("📊 TOP FUNDING RATES")
                .WithColor(new Color(52, 152, 219))
                .WithCurrentTimestamp();
            
            if (topRates.Shorts.Any())
            {
                var shortsFieldValue = new StringBuilder();
                foreach (var rate in topRates.Shorts)
                {
                    var marketName = rate.Market.Length > 10 ? rate.Market.Substring(0, 10) : rate.Market;
                    shortsFieldValue.AppendLine($"**{marketName}**: `{rate.RatePercentage:F3}%` in {FormatTimeUntilFunding(rate.TimeUntilFundingMinutes)} | APR: `{rate.AnnualizedRate:F1}%`");
                }
                embedBuilder.AddField("🔴 SHORTS RECEIVE (Longs Pay)", shortsFieldValue.ToString(), false);
            }
            else
            {
                embedBuilder.AddField("🔴 SHORTS RECEIVE", "No data available", false);
            }
            
            if (topRates.Longs.Any())
            {
                var longsFieldValue = new StringBuilder();
                foreach (var rate in topRates.Longs)
                {
                    var marketName = rate.Market.Length > 10 ? rate.Market.Substring(0, 10) : rate.Market;
                    longsFieldValue.AppendLine($"**{marketName}**: `{Math.Abs(rate.RatePercentage):F3}%` in {FormatTimeUntilFunding(rate.TimeUntilFundingMinutes)} | APR: `{Math.Abs(rate.AnnualizedRate):F1}%`");
                }
                embedBuilder.AddField("🟢 LONGS RECEIVE (Shorts Pay)", longsFieldValue.ToString(), false);
            }
            else
            {
                embedBuilder.AddField("🟢 LONGS RECEIVE", "No data available", false);
            }
            
            embedBuilder.WithFooter($"Updated: {DateTime.UtcNow:HH:mm:ss} UTC", "https://cdn.discordapp.com/embed/avatars/0.png");
            
            var embed = embedBuilder.Build();
            await message.Channel.SendMessageAsync(embed: embed);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error fetching funding rates");
            await message.Channel.SendMessageAsync("❌ Failed to fetch funding rates. Please try again later.");
        }
    }
    
    private static string FormatTimeUntilFunding(int totalMinutes)
    {
        if (totalMinutes < 60)
            return $"{totalMinutes}m";
        
        var hours = totalMinutes / 60;
        var minutes = totalMinutes % 60;
        return minutes > 0 ? $"{hours}h {minutes}m" : $"{hours}h";
    }

    public async Task HandleShowSettingsAsync(IMessage message)
    {
        var userId = message.Author.Id;
        var channelId = message.Channel.Id;
        
        var settings = await userSettingsService.GetOrCreateUserSettingsAsync((long)userId, (long)channelId, Platform.Discord, userId, channelId);
        
        var sb = new StringBuilder();
        sb.AppendLine("**Current Configuration:**");
        
        var notificationsEnabled = settings.NotificationsEnabled;
        var marketsCount = settings.EnabledMarkets.Count;
        
        if (notificationsEnabled && marketsCount == 0)
        {
            sb.AppendLine($"🔔 Notifications: ⚠️ **ON but INACTIVE** (no markets)");
        }
        else
        {
            sb.AppendLine($"🔔 Notifications: {(notificationsEnabled ? "✅ **ON**" : "❌ **OFF**")}");
        }
        
        sb.AppendLine($"⏰ Alert time: **{settings.NotificationMinutesBefore} min before**");
        var thresholdDisplay = settings.FundingThreshold == 0 ? "**All rates**" : $"**{settings.FundingThreshold * 100:F2}%**";
        sb.AppendLine($"📊 Threshold: {thresholdDisplay}");
        sb.AppendLine($"📈 Markets: **{marketsCount} selected**{(marketsCount == 0 ? " ⚠️" : "")}");
        
        if (notificationsEnabled && marketsCount == 0)
        {
            sb.AppendLine("\n⚠️ **Select markets to receive notifications!**");
        }
        
        sb.AppendLine("\nChoose what you want to configure:");
        
        var embed = new EmbedBuilder()
            .WithTitle("⚙️ Settings Menu")
            .WithDescription(sb.ToString())
            .WithColor(Color.Orange)
            .Build();
        
        await message.Channel.SendMessageAsync(
            embed: embed,
            components: componentService.GetSettingsComponents());
    }

    public async Task HandleShowMyMarketsAsync(IMessage message)
    {
        var userId = message.Author.Id;
        var channelId = message.Channel.Id;
        
        var settings = await userSettingsService.GetOrCreateUserSettingsAsync((long)userId, (long)channelId, Platform.Discord, userId, channelId);
        
        if (!settings.EnabledMarkets.Any())
        {
            await message.Channel.SendMessageAsync(
                "📈 You haven't selected any markets yet.\n" +
                "Use Settings → Select Markets to choose markets to monitor.");
            return;
        }
        
        await message.Channel.SendMessageAsync("⏳ Fetching your markets data...");
        
        try
        {
            var rates = await exchangeApiClient.GetLatestFundingRatesAsync(
                settings.EnabledMarkets, CancellationToken.None);
            
            var embedBuilder = new EmbedBuilder()
                .WithTitle("📈 YOUR TRACKED MARKETS")
                .WithColor(new Color(155, 89, 182))
                .WithCurrentTimestamp();
            
            if (rates.Any())
            {
                var sortedMarkets = rates.OrderByDescending(m => Math.Abs(m.RatePercentage)).ToList();
                
                var marketsField = new StringBuilder();
                foreach (var market in sortedMarkets.Take(10))
                {
                    var icon = market.Direction == FundingDirection.Short ? "🔴" : "🟢";
                    var marketName = market.Market.Length > 10 ? market.Market.Substring(0, 10) : market.Market;
                    marketsField.AppendLine($"{icon} **{marketName}**: `{market.RatePercentage:F3}%` in {FormatTimeUntilFunding(market.TimeUntilFundingMinutes)} | APR: `{Math.Abs(market.AnnualizedRate):F1}%`");
                }
                
                if (sortedMarkets.Count > 10)
                {
                    marketsField.AppendLine($"*...and {sortedMarkets.Count - 10} more markets*");
                }
                
                embedBuilder.AddField("📊 Funding Rates", marketsField.ToString(), false);
                
                embedBuilder.AddField("📈 Summary", 
                    $"**Total Markets:** {rates.Count}\n" +
                    $"🔴 **Shorts receive:** {rates.Count(m => m.Direction == FundingDirection.Short)}\n" +
                    $"🟢 **Longs receive:** {rates.Count(m => m.Direction == FundingDirection.Long)}", 
                    false);
            }
            else
            {
                embedBuilder.WithDescription("No funding rate data available for your selected markets.");
            }
            
            embedBuilder.WithFooter($"Updated: {DateTime.UtcNow:HH:mm:ss} UTC | {settings.EnabledMarkets.Count} markets tracked", "https://cdn.discordapp.com/embed/avatars/0.png");
            
            var embed = embedBuilder.Build();
            await message.Channel.SendMessageAsync(embed: embed);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error fetching market data");
            await message.Channel.SendMessageAsync("❌ Failed to fetch market data. Please try again later.");
        }
    }

    public async Task HandleShowMarketOverviewAsync(IMessage message)
    {
        await message.Channel.SendMessageAsync("⏳ Analyzing market data...");

        try
        {
            var (_, allMarkets) = await exchangeApiClient.GetMarketsWithFundingAsync(CancellationToken.None);
            
            if (!allMarkets.Any())
            {
                await message.Channel.SendMessageAsync("📊 No market data available at the moment.");
                return;
            }

            var totalMarkets = allMarkets.Count;
            var positiveFundingMarkets = allMarkets.Count(m => m.RatePercentage > 0);
            var negativeFundingMarkets = allMarkets.Count(m => m.RatePercentage < 0);
            var avgFundingRate = allMarkets.Average(m => m.RatePercentage);
            var maxFundingRate = allMarkets.Max(m => m.RatePercentage);
            var minFundingRate = allMarkets.Min(m => m.RatePercentage);
            
            var highestPositive = allMarkets.Where(m => m.RatePercentage > 0).OrderByDescending(m => m.RatePercentage).FirstOrDefault();
            var highestNegative = allMarkets.Where(m => m.RatePercentage < 0).OrderBy(m => m.RatePercentage).FirstOrDefault();
            
            var embedBuilder = new EmbedBuilder()
                .WithTitle("📊 MARKET OVERVIEW")
                .WithColor(new Color(52, 73, 94))
                .WithCurrentTimestamp();
            
            embedBuilder.AddField("📈 Market Statistics",
                $"**Total Markets:** {totalMarkets}\n" +
                $"**Average Rate:** `{avgFundingRate:F3}%`\n" +
                $"**Range:** `{minFundingRate:F3}%` to `{maxFundingRate:F3}%`",
                true);
            
            embedBuilder.AddField("🎯 Distribution",
                $"🔴 **Shorts receive:** {positiveFundingMarkets} ({(double)positiveFundingMarkets / totalMarkets * 100:F1}%)\n" +
                $"🟢 **Longs receive:** {negativeFundingMarkets} ({(double)negativeFundingMarkets / totalMarkets * 100:F1}%)",
                true);
            
            if (highestPositive != null)
            {
                embedBuilder.AddField("🔴 Highest (Shorts Receive)",
                    $"**{highestPositive.Market}**\n" +
                    $"Rate: `{highestPositive.RatePercentage:F3}%`\n" +
                    $"APR: `{Math.Abs(highestPositive.AnnualizedRate):F1}%`\n" +
                    $"Next: {FormatTimeUntilFunding(highestPositive.TimeUntilFundingMinutes)}",
                    true);
            }
            
            if (highestNegative != null)
            {
                embedBuilder.AddField("🟢 Lowest (Longs Receive)",
                    $"**{highestNegative.Market}**\n" +
                    $"Rate: `{highestNegative.RatePercentage:F3}%`\n" +
                    $"APR: `{Math.Abs(highestNegative.AnnualizedRate):F1}%`\n" +
                    $"Next: {FormatTimeUntilFunding(highestNegative.TimeUntilFundingMinutes)}",
                    true);
            }
            
            var highRates = allMarkets.Count(m => Math.Abs(m.RatePercentage) >= 0.1m);
            var mediumRates = allMarkets.Count(m => Math.Abs(m.RatePercentage) >= 0.05m && Math.Abs(m.RatePercentage) < 0.1m);
            var lowRates = allMarkets.Count(m => Math.Abs(m.RatePercentage) < 0.05m);
            
            embedBuilder.AddField("📊 Rate Categories",
                $"⚡ **High (≥0.1%):** {highRates} markets\n" +
                $"🟨 **Medium (0.05-0.1%):** {mediumRates} markets\n" +
                $"🟩 **Low (<0.05%):** {lowRates} markets",
                false);
            
            embedBuilder.WithFooter($"Updated: {DateTime.UtcNow:HH:mm:ss} UTC", "https://cdn.discordapp.com/embed/avatars/0.png");
            
            var embed = embedBuilder.Build();
            await message.Channel.SendMessageAsync(embed: embed);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error fetching market overview data");
            await message.Channel.SendMessageAsync("❌ Failed to fetch market overview. Please try again later.");
        }
    }

    public async Task HandleToggleNotificationsAsync(IMessage message)
    {
        var userId = message.Author.Id;
        var channelId = message.Channel.Id;
        var settings = await userSettingsService.GetUserSettingsAsync((long)userId);
        
        if (settings == null)
        {
            settings = await userSettingsService.GetOrCreateUserSettingsAsync((long)userId, (long)channelId, Platform.Discord, userId, channelId);
        }
        
        var enabled = await userSettingsService.ToggleNotificationsAsync((long)userId);
        
        var sb = new StringBuilder();
        if (enabled)
        {
            if (!settings.EnabledMarkets.Any())
            {
                sb.AppendLine("⚠️ **Notifications ENABLED but INACTIVE!**\n");
                sb.AppendLine("❌ **You won't receive any alerts because no markets are selected!**\n");
                sb.AppendLine("To start receiving notifications:");
                sb.AppendLine("1. Go to ⚙️ Settings");
                sb.AppendLine("2. Select 📈 Markets");
                sb.AppendLine("3. Choose markets to monitor");
            }
            else
            {
                sb.AppendLine("✅ **Notifications ENABLED!**\n");
                sb.AppendLine("You will now receive alerts when:");
                sb.AppendLine($"• Funding is in **{settings.NotificationMinutesBefore} minutes**");
                var thresholdInfo = settings.FundingThreshold == 0
                    ? "• For **ALL funding rates**"
                    : $"• Rate is above **{settings.FundingThreshold * 100:F2}%**";
                sb.AppendLine(thresholdInfo);
                sb.AppendLine($"• For **{settings.EnabledMarkets.Count} selected markets**");
            }
        }
        else
        {
            sb.AppendLine("🔴 **Notifications DISABLED!**\n");
            sb.AppendLine("You won't receive any funding alerts.");
            sb.AppendLine("\n*Click '🔔 Toggle notifications' again to turn them back on*");
        }
        
        var embed = new EmbedBuilder()
            .WithTitle("🔔 Notification Settings")
            .WithDescription(sb.ToString())
            .WithColor(enabled ? Color.Green : Color.Red)
            .Build();
        
        await message.Channel.SendMessageAsync(
            embed: embed,
            components: componentService.GetNotificationResponseComponents());
    }

    private string ConvertHtmlToMarkdown(string html)
    {
        var result = System.Text.RegularExpressions.Regex.Replace(
            html, 
            @"<a\s+href=""([^""]+)""><b>([^<]+)</b></a>",
            "**[$2]($1)**"
        );
        
        result = System.Text.RegularExpressions.Regex.Replace(
            result, 
            @"<a\s+href=""([^""]+)"">([^<]+)</a>",
            "[$2]($1)"
        );
        
        return result
            .Replace("<b>", "**")
            .Replace("</b>", "**")
            .Replace("<i>", "*")
            .Replace("</i>", "*")
            .Replace("<code>", "`")
            .Replace("</code>", "`")
            .Replace("<br>", "\n")
            .Replace("<br/>", "\n")
            .Replace("&lt;", "<")
            .Replace("&gt;", ">")
            .Replace("&amp;", "&");
    }
}