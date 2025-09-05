using System.Text;
using Discord;
using Discord.WebSocket;
using ExtendedExchangeBot.Data.Entities;
using ExtendedExchangeBot.Discord.Services;
using ExtendedExchangeBot.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace ExtendedExchangeBot.Discord.Handlers;

public class DiscordInteractionHandler(
    DiscordCommandHandler commandHandler,
    IUserSettingsService userSettingsService,
    IDiscordComponentService componentService,
    IExchangeApiClient exchangeApiClient,
    IMessageFormatter formatter,
    ILogger<DiscordInteractionHandler> logger,
    IServiceProvider serviceProvider)
{
    public async Task HandleInteractionAsync(SocketInteraction interaction)
    {
        try
        {
            if (interaction is SocketSlashCommand slashCommand)
            {
                await HandleSlashCommandAsync(slashCommand);
            }
            else if (interaction is SocketMessageComponent component)
            {
                await HandleComponentAsync(component);
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error handling interaction");
            
            if (!interaction.HasResponded)
            {
                await interaction.RespondAsync("An error occurred. Please try again.", ephemeral: true);
            }
        }
    }

    private async Task HandleSlashCommandAsync(SocketSlashCommand command)
    {
        logger.LogInformation("Processing slash command '{Command}' from user {UserId} in channel {ChannelId}",
            command.Data.Name, command.User.Id, command.Channel.Id);
        
        switch (command.Data.Name)
        {
            case "start":
                await HandleSlashStartCommandAsync(command);
                break;
            case "help":
                await HandleSlashHelpCommandAsync(command);
                break;
            case "funding":
                await HandleSlashFundingCommandAsync(command);
                break;
            case "overview":
                await HandleSlashOverviewCommandAsync(command);
                break;
            case "settings":
                await HandleSlashSettingsCommandAsync(command);
                break;
            case "mymarkets":
                await HandleSlashMyMarketsCommandAsync(command);
                break;
            case "notifications":
                await HandleSlashNotificationsCommandAsync(command);
                break;
            default:
                await RespondUnknownCommandAsync(command);
                break;
        }
    }
    
    private async Task HandleSlashStartCommandAsync(SocketSlashCommand command)
    {
        try
        {
            var userId = command.User.Id;
            var channelId = command.Channel.Id;
            
            var settings = await userSettingsService.GetOrCreateUserSettingsAsync((long)userId, (long)channelId, Platform.Discord, userId, channelId);
            
            var embed = new EmbedBuilder()
                .WithTitle("👋 Welcome to Extended Exchange Funding Rate Bot!")
                .WithDescription($"Hello {command.User.Username}! I'm your funding rate tracking bot.")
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
            
            await command.RespondAsync(
                embed: embed,
                components: componentService.GetMainMenuComponents());
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error handling /start command");
            await command.RespondAsync("❌ An error occurred. Please try again.", ephemeral: true);
        }
    }
    
    private async Task HandleSlashHelpCommandAsync(SocketSlashCommand command)
    {
        try
        {
            var helpText = formatter.FormatHelpMessage();
            
            var embed = new EmbedBuilder()
                .WithTitle("ℹ️ Help & Commands")
                .WithDescription(ConvertHtmlToMarkdown(helpText))
                .WithColor(Color.Blue)
                .Build();
            
            await command.RespondAsync(embed: embed);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error handling /help command");
            await command.RespondAsync("❌ An error occurred. Please try again.", ephemeral: true);
        }
    }
    
    private async Task HandleSlashFundingCommandAsync(SocketSlashCommand command)
    {
        await command.DeferAsync();
        
        try
        {
            var topRates = await exchangeApiClient.GetTopFundingRatesAsync(5, null, CancellationToken.None);
            
            var formattedText = formatter.FormatFundingRates(topRates);
            var markdown = ConvertHtmlToMarkdown(formattedText);
            
            var embed = new EmbedBuilder()
                .WithDescription(markdown)
                .WithColor(Color.Green)
                .WithCurrentTimestamp()
                .Build();
            
            await command.FollowupAsync(embed: embed);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error fetching funding rates");
            await command.FollowupAsync("❌ Failed to fetch funding rates. Please try again later.", ephemeral: true);
        }
    }
    
    private async Task HandleSlashOverviewCommandAsync(SocketSlashCommand command)
    {
        await command.DeferAsync();
        
        try
        {
            var (_, allMarkets) = await exchangeApiClient.GetMarketsWithFundingAsync(CancellationToken.None);
            
            var formattedText = formatter.FormatMarketOverview(allMarkets);
            var markdown = ConvertHtmlToMarkdown(formattedText);
            
            var embed = new EmbedBuilder()
                .WithDescription(markdown)
                .WithColor(Color.Blue)
                .WithCurrentTimestamp()
                .Build();
            
            await command.FollowupAsync(embed: embed);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error fetching market overview data");
            await command.FollowupAsync("❌ Failed to fetch market overview. Please try again later.", ephemeral: true);
        }
    }
    
    private async Task HandleSlashSettingsCommandAsync(SocketSlashCommand command)
    {
        try
        {
            var userId = command.User.Id;
            var channelId = command.Channel.Id;
            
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
            
            await command.RespondAsync(
                embed: embed,
                components: componentService.GetSettingsComponents());
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error handling /settings command");
            await command.RespondAsync("❌ An error occurred. Please try again.", ephemeral: true);
        }
    }
    
    private async Task HandleSlashMyMarketsCommandAsync(SocketSlashCommand command)
    {
        try
        {
            var userId = command.User.Id;
            var channelId = command.Channel.Id;
            
            var settings = await userSettingsService.GetOrCreateUserSettingsAsync((long)userId, (long)channelId, Platform.Discord, userId, channelId);
            
            if (!settings.EnabledMarkets.Any())
            {
                await command.RespondAsync(
                    "📈 You haven't selected any markets yet.\n" +
                    "Use Settings → Select Markets to choose markets to monitor.");
                return;
            }
            
            await command.DeferAsync();
            
            var rates = await exchangeApiClient.GetLatestFundingRatesAsync(
                settings.EnabledMarkets, CancellationToken.None);
            
            var formattedText = formatter.FormatMarketsSummary(rates);
            var markdown = ConvertHtmlToMarkdown(formattedText);
            
            var embed = new EmbedBuilder()
                .WithDescription(markdown)
                .WithColor(Color.Green)
                .WithCurrentTimestamp()
                .Build();
            
            await command.FollowupAsync(embed: embed);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error fetching market data");
            if (!command.HasResponded)
                await command.RespondAsync("❌ Failed to fetch market data. Please try again later.", ephemeral: true);
            else
                await command.FollowupAsync("❌ Failed to fetch market data. Please try again later.", ephemeral: true);
        }
    }
    
    private async Task HandleSlashNotificationsCommandAsync(SocketSlashCommand command)
    {
        try
        {
            var userId = command.User.Id;
            var channelId = command.Channel.Id;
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
            
            await command.RespondAsync(
                embed: embed,
                components: componentService.GetNotificationResponseComponents());
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error handling /notifications command");
            await command.RespondAsync("❌ An error occurred. Please try again.", ephemeral: true);
        }
    }
    
    private async Task RespondUnknownCommandAsync(SocketSlashCommand command)
    {
        await command.RespondAsync("Unknown slash command. Available commands: /start, /help, /funding, /overview, /settings, /mymarkets, /notifications", ephemeral: true);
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

    private async Task HandleComponentAsync(SocketMessageComponent component)
    {
        var customId = component.Data.CustomId;
        var userId = component.User.Id;
        
        if (customId.StartsWith("cmd_"))
        {
            await component.DeferAsync();
            var fakeMessage = new FakeSocketMessage(component.User, component.Channel);
            
            var handler = customId switch
            {
                "cmd_top_funding" => commandHandler.HandleGetFundingRatesAsync(fakeMessage),
                "cmd_market_overview" => commandHandler.HandleShowMarketOverviewAsync(fakeMessage),
                "cmd_my_markets" => commandHandler.HandleShowMyMarketsAsync(fakeMessage),
                "cmd_settings" => commandHandler.HandleShowSettingsAsync(fakeMessage),
                "cmd_toggle_notif" => commandHandler.HandleToggleNotificationsAsync(fakeMessage),
                "cmd_help" => commandHandler.HandleHelpCommandAsync(fakeMessage),
                _ => Task.CompletedTask
            };
            
            await handler;
            await component.DeleteOriginalResponseAsync();
        }
        else if (customId == "settings_time")
        {
            await component.UpdateAsync(msg =>
            {
                msg.Content = "⏰ **Select notification time before funding:**";
                msg.Components = componentService.GetTimeSelectionComponents();
                msg.Embed = null;
            });
        }
        else if (customId == "settings_threshold")
        {
            await component.UpdateAsync(msg =>
            {
                msg.Content = "📊 **Select minimum funding rate threshold:**";
                msg.Components = componentService.GetThresholdSelectionComponents();
                msg.Embed = null;
            });
        }
        else if (customId == "settings_markets")
        {
            var settings = await userSettingsService.GetOrCreateUserSettingsAsync((long)userId, 0);
            var components = await componentService.GetMarketsComponentsAsync(settings.EnabledMarkets);
            
            await component.UpdateAsync(msg =>
            {
                msg.Content = "📈 **Select markets to monitor:**\nClick on markets to toggle selection";
                msg.Components = components;
                msg.Embed = null;
            });
        }
        else if (customId == "settings_toggle")
        {
            await component.DeferAsync();
            var fakeMessage = new FakeSocketMessage(component.User, component.Channel);
            await commandHandler.HandleToggleNotificationsAsync(fakeMessage);
            await component.DeleteOriginalResponseAsync();
        }
        else if (customId.StartsWith("time_"))
        {
            var minutes = int.Parse(customId.Replace("time_", ""));
            await userSettingsService.UpdateNotificationTimeAsync((long)userId, minutes);
            
            await component.UpdateAsync(msg =>
            {
                msg.Content = $"✅ Notification time updated to **{minutes} minutes** before funding";
                msg.Components = componentService.GetSettingsComponents();
                msg.Embed = null;
            });
        }
        else if (customId.StartsWith("threshold_"))
        {
            var thresholdStr = customId.Replace("threshold_", "");
            var threshold = double.Parse(thresholdStr) / 100;
            await userSettingsService.UpdateFundingThresholdAsync((long)userId, threshold);
            
            var displayThreshold = threshold == 0 ? "All rates" : $"{threshold * 100:F2}%";
            await component.UpdateAsync(msg =>
            {
                msg.Content = $"✅ Funding threshold updated to **{displayThreshold}**";
                msg.Components = componentService.GetSettingsComponents();
                msg.Embed = null;
            });
        }
        else if (customId.StartsWith("market_"))
        {
            var market = customId.Replace("market_", "");
            
            if (market == "all")
            {
                var settings = await userSettingsService.GetOrCreateUserSettingsAsync((long)userId, 0);
                
                using var scope = serviceProvider.CreateScope();
                await using var context = scope.ServiceProvider.GetRequiredService<Data.BotDbContext>();
                
                var allMarkets = await context.Markets
                    .Where(m => m.IsActive)
                    .Select(m => m.Symbol)
                    .ToListAsync();
                
                if (settings.EnabledMarkets.Count == allMarkets.Count)
                {
                    await userSettingsService.UpdateEnabledMarketsAsync((long)userId, new List<string>());
                }
                else
                {
                    await userSettingsService.UpdateEnabledMarketsAsync((long)userId, allMarkets);
                }
            }
            else
            {
                await userSettingsService.ToggleMarketAsync((long)userId, market);
            }
            
            var updatedSettings = await userSettingsService.GetOrCreateUserSettingsAsync((long)userId, 0);
            var currentPage = 0;
            
            if (component.Message.Content != null && component.Message.Content.Contains("Page"))
            {
                var pageMatch = System.Text.RegularExpressions.Regex.Match(
                    component.Message.Content, @"Page (\d+)/");
                if (pageMatch.Success)
                {
                    currentPage = int.Parse(pageMatch.Groups[1].Value) - 1;
                }
            }
            
            var components = await componentService.GetMarketsComponentsAsync(updatedSettings.EnabledMarkets, currentPage);
            
            await component.UpdateAsync(msg =>
            {
                msg.Components = components;
            });
        }
        else if (customId.StartsWith("markets_page_"))
        {
            var page = int.Parse(customId.Replace("markets_page_", ""));
            var settings = await userSettingsService.GetOrCreateUserSettingsAsync((long)userId, 0);
            var components = await componentService.GetMarketsComponentsAsync(settings.EnabledMarkets, page);
            
            await component.UpdateAsync(msg =>
            {
                msg.Components = components;
            });
        }
        else if (customId == "back_to_main")
        {
            await component.UpdateAsync(msg =>
            {
                msg.Content = "📋 **Main Menu**\nSelect an option:";
                msg.Components = componentService.GetMainMenuComponents();
                msg.Embed = null;
            });
        }
        else if (customId == "back_to_settings")
        {
            await component.DeferAsync();
            var fakeMessage = new FakeSocketMessage(component.User, component.Channel);
            await commandHandler.HandleShowSettingsAsync(fakeMessage);
            await component.DeleteOriginalResponseAsync();
        }
    }
}

internal class FakeSocketMessage : IMessage  
{
    private readonly IUser _author;
    private readonly IMessageChannel _channel;

    public FakeSocketMessage(IUser author, IMessageChannel channel)
    {
        _author = author;
        _channel = channel;
    }

    public IUser Author => _author;
    public IMessageChannel Channel => _channel;
    public string Content => "/fake";
    public string CleanContent => "/fake";
    public DateTimeOffset CreatedAt => DateTimeOffset.UtcNow;
    public bool IsTTS => false;
    public bool IsPinned => false;
    public bool IsSuppressed => false;
    public bool MentionedEveryone => false;
    public MessageType Type => MessageType.Default;
    public MessageSource Source => MessageSource.User;
    public DateTimeOffset Timestamp => DateTimeOffset.UtcNow;
    public ulong Id => 0;
    public DateTimeOffset? EditedTimestamp => null;
    public MessageActivity Activity => null!;
    public MessageApplication Application => null!;
    public IReadOnlyCollection<IAttachment> Attachments => new List<IAttachment>();
    public IReadOnlyCollection<IEmbed> Embeds => new List<IEmbed>();
    public IReadOnlyCollection<ITag> Tags => new List<ITag>();
    public IReadOnlyCollection<ulong> MentionedChannelIds => new List<ulong>();
    public IReadOnlyCollection<ulong> MentionedRoleIds => new List<ulong>();
    public IReadOnlyCollection<ulong> MentionedUserIds => new List<ulong>();
    public MessageReference Reference => null!;
    public IReadOnlyCollection<IStickerItem> Stickers => new List<IStickerItem>();
    public IThreadChannel Thread => null!;
    public IReadOnlyCollection<IMessageComponent> Components => new List<IMessageComponent>();
    public IMessageInteraction Interaction => null!;
    public MessageFlags? Flags => null;
    public IReadOnlyDictionary<IEmote, ReactionMetadata> Reactions => new Dictionary<IEmote, ReactionMetadata>();
    public MessageResolvedData ResolvedData => null!;
    public MessageRoleSubscriptionData RoleSubscriptionData => null!;
    public PurchaseNotification PurchaseNotification => default;
    public MessageCallData? CallData => null;
    
    public Task DeleteAsync(RequestOptions options = null) => Task.CompletedTask;
    public Task AddReactionAsync(IEmote emote, RequestOptions options = null) => Task.CompletedTask;
    public Task RemoveReactionAsync(IEmote emote, IUser user, RequestOptions options = null) => Task.CompletedTask;
    public Task RemoveReactionAsync(IEmote emote, ulong userId, RequestOptions options = null) => Task.CompletedTask;
    public Task RemoveAllReactionsAsync(RequestOptions options = null) => Task.CompletedTask;
    public Task RemoveAllReactionsForEmoteAsync(IEmote emote, RequestOptions options = null) => Task.CompletedTask;
    public IAsyncEnumerable<IReadOnlyCollection<IUser>> GetReactionUsersAsync(IEmote emoji, int limit, RequestOptions options = null, ReactionType type = ReactionType.Normal) => null!;
}