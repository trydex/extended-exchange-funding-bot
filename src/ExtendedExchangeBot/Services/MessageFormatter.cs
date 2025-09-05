using System.Text;
using ExtendedExchangeBot.Interfaces;
using ExtendedExchangeBot.Models;

namespace ExtendedExchangeBot.Services;

public class MessageFormatter : IMessageFormatter
{
    private static string EscapeHtml(string text)
    {
        return text
            .Replace("&", "&amp;")
            .Replace("<", "&lt;")
            .Replace(">", "&gt;")
            .Replace("\"", "&quot;")
            .Replace("'", "&#x27;");
    }

    private static string FormatTimeUntilFunding(int totalMinutes)
    {
        if (totalMinutes < 60)
            return $"{totalMinutes}m";
        
        var hours = totalMinutes / 60;
        var minutes = totalMinutes % 60;
        return minutes > 0 ? $"{hours}h {minutes}m" : $"{hours}h";
    }
    public string FormatFundingRates(TopFundingRates topRates)
    {
        var sb = new StringBuilder();
        sb.AppendLine("━━━━━━━━━━━━━━━━━━━━━━");
        sb.AppendLine("   📊 <b>TOP FUNDING RATES</b>");
        sb.AppendLine("━━━━━━━━━━━━━━━━━━━━━━\n");
        
        sb.AppendLine("🔴 <b>SHORTS RECEIVE (Longs Pay)</b>");
        sb.AppendLine();
        
        if (topRates.Shorts.Any())
        {
            foreach (var rate in topRates.Shorts)
            {
                var marketLink = $"<a href=\"https://app.extended.exchange/perp/{rate.Market}\"><b>{EscapeHtml(rate.Market)}</b></a>";
                var rateStr = $"+{rate.RatePercentage:F3}%";
                var timeStr = FormatTimeUntilFunding(rate.TimeUntilFundingMinutes);
                var aprStr = $"{Math.Abs(rate.AnnualizedRate):F1}%";
                
                sb.AppendLine($"• {marketLink}");
                sb.AppendLine($"  Rate: <b>{rateStr}</b> | Time: <b>{timeStr}</b> | APR: <b>{aprStr}</b>");
            }
        }
        else
        {
            sb.AppendLine("<i>No data available</i>");
        }
        
        sb.AppendLine("\n🟢 <b>LONGS RECEIVE (Shorts Pay)</b>");
        sb.AppendLine();
        
        if (topRates.Longs.Any())
        {
            foreach (var rate in topRates.Longs)
            {
                var marketLink = $"<a href=\"https://app.extended.exchange/perp/{rate.Market}\"><b>{EscapeHtml(rate.Market)}</b></a>";
                var rateStr = $"-{Math.Abs(rate.RatePercentage):F3}%";
                var timeStr = FormatTimeUntilFunding(rate.TimeUntilFundingMinutes);
                var aprStr = $"{Math.Abs(rate.AnnualizedRate):F1}%";
                
                sb.AppendLine($"• {marketLink}");
                sb.AppendLine($"  Rate: <b>{rateStr}</b> | Time: <b>{timeStr}</b> | APR: <b>{aprStr}</b>");
            }
        }
        else
        {
            sb.AppendLine("<i>No data available</i>");
        }
        
        sb.AppendLine($"\n🕐 <i>Updated: {DateTime.UtcNow:HH:mm:ss} UTC</i>");
        return sb.ToString();
    }

    public string FormatUserSettings(UserSettings settings)
    {
        var status = settings.NotificationsEnabled ? "🟢 Enabled" : "🔴 Disabled";
        
        var sb = new StringBuilder();
        sb.AppendLine("⚙️ <b>Your Settings</b>\n");
        sb.AppendLine($"🔔 <b>Notifications:</b> {status}");
        sb.AppendLine($"⏰ <b>Alert time:</b> {settings.NotificationMinutesBefore} min before funding");
        var thresholdDisplay = settings.FundingThreshold == 0 ? "All rates (no threshold)" : $"{settings.FundingThreshold * 100:F2}%";
        sb.AppendLine($"📊 <b>Threshold:</b> {thresholdDisplay}");
        sb.AppendLine($"🌍 <b>Timezone:</b> {EscapeHtml(settings.Timezone)}");
        sb.AppendLine($"📈 <b>Markets:</b> {settings.EnabledMarkets.Count} selected");
        
        sb.AppendLine("\n<b>How it works:</b>");
        if (settings.NotificationsEnabled)
        {
            sb.AppendLine($"✅ You'll get alerts {settings.NotificationMinutesBefore} min before funding");
            var thresholdInfo = settings.FundingThreshold == 0 
                ? "✅ For ALL funding rates (no threshold)" 
                : $"✅ Only for rates above {settings.FundingThreshold * 100:F2}%";
            sb.AppendLine(thresholdInfo);
            sb.AppendLine($"✅ For {settings.EnabledMarkets.Count} selected markets");
        }
        else
        {
            sb.AppendLine("⚠️ <b>Notifications are OFF!</b>");
            sb.AppendLine("Turn them on to receive funding alerts");
        }
        
        if (settings.EnabledMarkets.Any())
        {
            sb.AppendLine($"\n<b>Monitored Markets ({settings.EnabledMarkets.Count}):</b>");
            var marketsToShow = settings.EnabledMarkets.Take(10);
            foreach (var market in marketsToShow)
            {
                sb.AppendLine($"• {EscapeHtml(market)}");
            }
            if (settings.EnabledMarkets.Count > 10)
            {
                sb.AppendLine($"<i>...and {settings.EnabledMarkets.Count - 10} more</i>");
            }
        }
        else
        {
            sb.AppendLine("\n⚠️ <b>No markets selected!</b>");
            sb.AppendLine("Go to Settings → Select Markets to choose markets");
        }
        
        sb.AppendLine("\n<i>Use the Settings menu to customize your alerts</i>");
        
        return sb.ToString();
    }

    public string FormatBatchedNotificationAlert(List<NotificationAlert> alerts)
    {
        var sb = new StringBuilder();
        
        var hasThresholdAlerts = alerts.Any(a => a.Type == AlertType.Threshold);
        var hasTimeAlerts = alerts.Any(a => a.Type == AlertType.Time);
        
        sb.AppendLine("━━━━━━━━━━━━━━━━━━━━━━");
        if (hasThresholdAlerts && hasTimeAlerts)
        {
            sb.AppendLine("   🚨 <b>FUNDING ALERTS</b> 🚨");
        }
        else if (hasThresholdAlerts)
        {
            sb.AppendLine("   🚨 <b>HIGH FUNDING RATES</b> 🚨");
        }
        else
        {
            sb.AppendLine("   ⏰ <b>FUNDING APPROACHING</b> ⏰");
        }
        sb.AppendLine("━━━━━━━━━━━━━━━━━━━━━━\n");
        
        var shortsReceive = alerts.Where(a => a.FundingRate > 0).OrderByDescending(a => Math.Abs(a.FundingRate)).ThenBy(a => a.TimeUntilFunding).ToList();
        var longsReceive = alerts.Where(a => a.FundingRate < 0).OrderByDescending(a => Math.Abs(a.FundingRate)).ThenBy(a => a.TimeUntilFunding).ToList();
        
        if (shortsReceive.Any())
        {
            sb.AppendLine("🔴 <b>SHORTS RECEIVE (Longs Pay)</b>");
            sb.AppendLine();
            
            foreach (var alert in shortsReceive)
            {
                var marketLink = $"<a href=\"https://app.extended.exchange/perp/{alert.Market}\"><b>{EscapeHtml(alert.Market)}</b></a>";
                var rateStr = $"+{Math.Abs(alert.FundingRate * 100):F3}%";
                var timeStr = FormatTimeUntilFunding(alert.TimeUntilFunding);
                var annualizedRate = Math.Abs(alert.FundingRate) * 100 * 24 * 365;
                var aprStr = $"{annualizedRate:F1}%";
                
                sb.AppendLine($"• {marketLink}");
                sb.AppendLine($"  Rate: <b>{rateStr}</b> | Time: <b>{timeStr}</b> | APR: <b>{aprStr}</b>");
            }
        }
        
        if (longsReceive.Any())
        {
            if (shortsReceive.Any()) sb.AppendLine();
            
            sb.AppendLine("🟢 <b>LONGS RECEIVE (Shorts Pay)</b>");
            sb.AppendLine();
            
            foreach (var alert in longsReceive)
            {
                var marketLink = $"<a href=\"https://app.extended.exchange/perp/{alert.Market}\"><b>{EscapeHtml(alert.Market)}</b></a>";
                var rateStr = $"-{Math.Abs(alert.FundingRate * 100):F3}%";
                var timeStr = FormatTimeUntilFunding(alert.TimeUntilFunding);
                var annualizedRate = Math.Abs(alert.FundingRate) * 100 * 24 * 365;
                var aprStr = $"{annualizedRate:F1}%";
                
                sb.AppendLine($"• {marketLink}");
                sb.AppendLine($"  Rate: <b>{rateStr}</b> | Time: <b>{timeStr}</b> | APR: <b>{aprStr}</b>");
            }
        }
        
        sb.AppendLine($"\n🕐 <i>Alert time: {DateTime.UtcNow:HH:mm:ss} UTC</i>");
        
        return sb.ToString();
    }
    
    public string FormatNotificationAlert(string market, decimal rate, int timeUntil, AlertType alertType)
    {
        var sb = new StringBuilder();
        
        if (alertType == AlertType.Threshold)
        {
            sb.AppendLine("🚨 <b>FUNDING RATE ALERT</b> 🚨");
        }
        else
        {
            sb.AppendLine("⏰ <b>FUNDING TIME ALERT</b> ⏰");
        }
        
        sb.AppendLine("━━━━━━━━━━━━━━━━━━━━━━\n");
        
        var direction = rate > 0 ? "SHORTS" : "LONGS";
        var icon = rate > 0 ? "🔴" : "🟢";
        
        sb.AppendLine($"{icon} <b>{EscapeHtml(market)}</b>");
        sb.AppendLine("┌──────────────────────┐");
        sb.AppendLine($"│ Rate:    <code>{Math.Abs(rate * 100),7:F3}%</code> │");
        sb.AppendLine($"│ {direction} receive payment │");
        sb.AppendLine($"│ Funding: <code>{timeUntil,4} min</code>    │");
        sb.AppendLine("└──────────────────────┘");
        
        if (alertType == AlertType.Threshold)
        {
            sb.AppendLine($"\n📊 <i>Rate exceeded threshold</i>");
        }
        else
        {
            sb.AppendLine($"\n⏱ <i>Funding approaching</i>");
        }
        
        return sb.ToString();
    }

    public string FormatHelpMessage()
    {
        return "ℹ️ <b>Extended Exchange Funding Bot</b>\n\n" +
               "<b>Features:</b>\n" +
               "• Monitor funding rates across perpetual markets\n" +
               "• Get top 5 highest funding rates for longs/shorts\n" +
               "• Set custom alerts based on time and rate thresholds\n" +
               "• Track specific markets of your choice\n\n" +
               "<b>Commands:</b>\n" +
               "📊 <b>Top Funding Rates</b> - View top funding rates\n" +
               "⚙️ <b>Settings</b> - Configure your notifications\n" +
               "📈 <b>My Markets Rates</b> - View your tracked markets\n" +
               "🔔 <b>Notifications</b> - Toggle alerts on/off\n\n" +
               "<b>What are Funding Rates?</b>\n" +
               "Funding rates are periodic payments between long and short positions " +
               "in perpetual futures markets. Positive rates mean longs pay shorts, " +
               "negative rates mean shorts pay longs.\n\n" +
               "<b>Alert Settings:</b>\n" +
               "• <b>Time Alert:</b> Get notified X minutes before funding\n" +
               "• <b>Threshold Alert:</b> Get notified when rate exceeds Y%\n\n" +
               "<i>Funding occurs every hour on Extended Exchange</i>";
    }

    public string FormatMarketsSummary(List<FundingRateSnapshot> markets)
    {
        if (!markets.Any())
            return "📈 No markets data available";
            
        var sb = new StringBuilder();
        sb.AppendLine("━━━━━━━━━━━━━━━━━━━━━━");
        sb.AppendLine("   📈 <b>YOUR MARKETS</b>");
        sb.AppendLine("━━━━━━━━━━━━━━━━━━━━━━\n");
        
        var shortsReceive = markets.Where(m => m.Direction == FundingDirection.Short).OrderByDescending(m => Math.Abs(m.RatePercentage)).ToList();
        var longsReceive = markets.Where(m => m.Direction == FundingDirection.Long).OrderByDescending(m => Math.Abs(m.RatePercentage)).ToList();
        
        if (shortsReceive.Any())
        {
            sb.AppendLine("🔴 <b>SHORTS RECEIVE (Longs Pay)</b>");
            sb.AppendLine();
            
            foreach (var market in shortsReceive)
            {
                var marketLink = $"<a href=\"https://app.extended.exchange/perp/{market.Market}\"><b>{EscapeHtml(market.Market)}</b></a>";
                var rateStr = market.RatePercentage >= 0 ? $"+{market.RatePercentage:F3}%" : $"{market.RatePercentage:F3}%";
                var timeStr = FormatTimeUntilFunding(market.TimeUntilFundingMinutes);
                var aprStr = $"{Math.Abs(market.AnnualizedRate):F1}%";
                
                sb.AppendLine($"• {marketLink}");
                sb.AppendLine($"  Rate: <b>{rateStr}</b> | Time: <b>{timeStr}</b> | APR: <b>{aprStr}</b>");
            }
        }
        
        if (longsReceive.Any())
        {
            if (shortsReceive.Any()) sb.AppendLine();
            
            sb.AppendLine("🟢 <b>LONGS RECEIVE (Shorts Pay)</b>");
            sb.AppendLine();
            
            foreach (var market in longsReceive)
            {
                var marketLink = $"<a href=\"https://app.extended.exchange/perp/{market.Market}\"><b>{EscapeHtml(market.Market)}</b></a>";
                var rateStr = $"-{Math.Abs(market.RatePercentage):F3}%";
                var timeStr = FormatTimeUntilFunding(market.TimeUntilFundingMinutes);
                var aprStr = $"{Math.Abs(market.AnnualizedRate):F1}%";
                
                sb.AppendLine($"• {marketLink}");
                sb.AppendLine($"  Rate: <b>{rateStr}</b> | Time: <b>{timeStr}</b> | APR: <b>{aprStr}</b>");
            }
        }
        
        sb.AppendLine($"\n📊 Total markets: {markets.Count}");
        sb.AppendLine($"🔴 Shorts receive: {shortsReceive.Count}");
        sb.AppendLine($"🟢 Longs receive: {longsReceive.Count}");
        
        sb.AppendLine($"\n🕐 <i>Updated: {DateTime.UtcNow:HH:mm:ss} UTC</i>");
        return sb.ToString();
    }

    public string FormatMarketOverview(List<FundingRateSnapshot> allMarkets)
    {
        if (!allMarkets.Any())
            return "📊 <b>Market Overview</b>\n\nNo market data available at the moment.";

        var sb = new StringBuilder();
        sb.AppendLine("━━━━━━━━━━━━━━━━━━━━━━");
        sb.AppendLine("   📊 <b>MARKET OVERVIEW</b>");
        sb.AppendLine("━━━━━━━━━━━━━━━━━━━━━━\n");

        var totalMarkets = allMarkets.Count;
        var positiveFundingMarkets = allMarkets.Count(m => m.RatePercentage > 0);
        var negativeFundingMarkets = allMarkets.Count(m => m.RatePercentage < 0);
        
        var avgFundingRate = allMarkets.Average(m => m.RatePercentage);
        var maxFundingRate = allMarkets.Max(m => m.RatePercentage);
        var minFundingRate = allMarkets.Min(m => m.RatePercentage);
        
        var maxMarket = allMarkets.First(m => Math.Abs(m.RatePercentage) == allMarkets.Max(x => Math.Abs(x.RatePercentage)));
        var highestPositive = allMarkets.Where(m => m.RatePercentage > 0).OrderByDescending(m => m.RatePercentage).FirstOrDefault();
        var highestNegative = allMarkets.Where(m => m.RatePercentage < 0).OrderBy(m => m.RatePercentage).FirstOrDefault();

        sb.AppendLine("<b>📈 Market Statistics:</b>");
        sb.AppendLine($"• Total active markets: <b>{totalMarkets}</b>");
        sb.AppendLine($"• Average funding rate: <b>{avgFundingRate:F3}%</b>");
        sb.AppendLine($"• Funding range: <b>{minFundingRate:F3}%</b> to <b>{maxFundingRate:F3}%</b>");

        sb.AppendLine($"\n<b>🎯 Market Distribution:</b>");
        sb.AppendLine($"🔴 Shorts receive: <b>{positiveFundingMarkets}</b> markets ({(double)positiveFundingMarkets / totalMarkets * 100:F1}%)");
        sb.AppendLine($"🟢 Longs receive: <b>{negativeFundingMarkets}</b> markets ({(double)negativeFundingMarkets / totalMarkets * 100:F1}%)");

        sb.AppendLine($"\n<b>⚡ Extreme Values:</b>");
        if (highestPositive != null)
        {
            sb.AppendLine($"🔴 Highest: <b>{EscapeHtml(highestPositive.Market)}</b>");
            sb.AppendLine($"   Rate: <b>{highestPositive.RatePercentage:F3}%</b> | APR: <b>{Math.Abs(highestPositive.AnnualizedRate):F1}%</b>");
            sb.AppendLine($"   Next funding: <b>{FormatTimeUntilFunding(highestPositive.TimeUntilFundingMinutes)}</b>");
        }
        
        if (highestNegative != null)
        {
            sb.AppendLine($"🟢 Lowest: <b>{EscapeHtml(highestNegative.Market)}</b>");
            sb.AppendLine($"   Rate: <b>{highestNegative.RatePercentage:F3}%</b> | APR: <b>{Math.Abs(highestNegative.AnnualizedRate):F1}%</b>");
            sb.AppendLine($"   Next funding: <b>{FormatTimeUntilFunding(highestNegative.TimeUntilFundingMinutes)}</b>");
        }

        var highRates = allMarkets.Count(m => Math.Abs(m.RatePercentage) >= 0.1m);
        var mediumRates = allMarkets.Count(m => Math.Abs(m.RatePercentage) >= 0.05m && Math.Abs(m.RatePercentage) < 0.1m);
        var lowRates = allMarkets.Count(m => Math.Abs(m.RatePercentage) < 0.05m);

        sb.AppendLine($"\n<b>📊 Rate Categories:</b>");
        sb.AppendLine($"⚡ High (≥0.1%): <b>{highRates}</b> markets");
        sb.AppendLine($"🟨 Medium (0.05-0.1%): <b>{mediumRates}</b> markets");
        sb.AppendLine($"🟩 Low (&lt;0.05%): <b>{lowRates}</b> markets");

        sb.AppendLine($"\n🕐 <i>Updated: {DateTime.UtcNow:HH:mm:ss} UTC</i>");
        return sb.ToString();
    }
}