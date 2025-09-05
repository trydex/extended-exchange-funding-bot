using Discord;
using Discord.WebSocket;
using ExtendedExchangeBot.Discord.Configuration;
using ExtendedExchangeBot.Discord.Handlers;
using Microsoft.Extensions.Options;

namespace ExtendedExchangeBot.Discord.Services;

public class DiscordBotService(
    IOptions<DiscordConfiguration> config,
    IServiceProvider serviceProvider,
    IDiscordClientService discordClientService,
    ILogger<DiscordBotService> logger) : BackgroundService
{
    private DiscordSocketClient? _client;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var token = config.Value.BotToken;
        
        if (string.IsNullOrEmpty(token) || token.StartsWith("YOUR_"))
        {
            logger.LogWarning("Discord bot token is not configured. Discord bot will not start");
            return;
        }

        try
        {
            _client = new DiscordSocketClient(new DiscordSocketConfig
            {
                GatewayIntents = GatewayIntents.AllUnprivileged | 
                               GatewayIntents.MessageContent | 
                               GatewayIntents.DirectMessages,
                LogLevel = LogSeverity.Debug,
                AlwaysDownloadUsers = true,
                MessageCacheSize = 100
            });

            _client.Log += LogAsync;
            _client.Ready += ReadyAsync;
            _client.MessageReceived += MessageReceivedAsync;
            _client.InteractionCreated += InteractionCreatedAsync;
            _client.SlashCommandExecuted += SlashCommandExecutedAsync;
            _client.Connected += () =>
            {
                logger.LogInformation("Discord bot connected to gateway");
                return Task.CompletedTask;
            };
            _client.Disconnected += (exception) =>
            {
                logger.LogError(exception, "Discord bot disconnected");
                return Task.CompletedTask;
            };

            discordClientService.SetClient(_client);
            
            logger.LogInformation("Logging in to Discord with token: {TokenPreview}...", 
                token.Length > 10 ? token.Substring(0, 10) : "SHORT_TOKEN");
            
            await _client.LoginAsync(TokenType.Bot, token);
            await _client.StartAsync();

            logger.LogInformation("Discord bot start command sent, waiting for connection...");

            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to start Discord bot. Token might be invalid or bot lacks required permissions");
            throw;
        }
    }

    private Task LogAsync(LogMessage log)
    {
        var message = string.IsNullOrEmpty(log.Message) ? "Discord.NET internal message" : log.Message;
        
        switch (log.Severity)
        {
            case LogSeverity.Critical:
            case LogSeverity.Error:
                if (log.Exception != null)
                {
                    logger.LogError(log.Exception, "Discord Error: {Message}", message);
                }
                else
                {
                    logger.LogError("Discord Error: {Message}", message);
                }
                break;
            case LogSeverity.Warning:
                if (log.Exception != null)
                {
                    logger.LogWarning(log.Exception, "Discord Warning: {Message}", message);
                }
                else
                {
                    logger.LogWarning("Discord Warning: {Message}", message);
                }
                break;
            case LogSeverity.Info:
                logger.LogInformation("Discord: {Message}", message);
                break;
            case LogSeverity.Verbose:
            case LogSeverity.Debug:
                logger.LogDebug("Discord Debug: {Message} {Source}", message, log.Source);
                break;
        }
        return Task.CompletedTask;
    }

    private async Task ReadyAsync()
    {
        logger.LogInformation("Discord bot {Username} is ready", _client?.CurrentUser?.Username);
        
        if (_client == null) return;

        var slashCommands = new List<SlashCommandBuilder>
        {
            new SlashCommandBuilder()
                .WithName("start")
                .WithDescription("Start the bot and show main menu"),
            new SlashCommandBuilder()
                .WithName("help")
                .WithDescription("Show help information"),
            new SlashCommandBuilder()
                .WithName("funding")
                .WithDescription("Show top funding rates"),
            new SlashCommandBuilder()
                .WithName("overview")
                .WithDescription("Show market overview"),
            new SlashCommandBuilder()
                .WithName("settings")
                .WithDescription("Open settings menu"),
            new SlashCommandBuilder()
                .WithName("mymarkets")
                .WithDescription("Show your selected markets"),
            new SlashCommandBuilder()
                .WithName("notifications")
                .WithDescription("Toggle notifications on/off")
        };

        try
        {
            logger.LogInformation("Starting to register slash commands...");
            
            if (config.Value.GuildId.HasValue)
            {
                var guild = _client.GetGuild(config.Value.GuildId.Value);
                if (guild != null)
                {
                    var existingCommands = await guild.GetApplicationCommandsAsync();
                    foreach (var existingCommand in existingCommands)
                    {
                        await existingCommand.DeleteAsync();
                    }
                    
                    foreach (var command in slashCommands)
                    {
                        var createdCommand = await guild.CreateApplicationCommandAsync(command.Build());
                        logger.LogInformation("Registered guild command: {CommandName} with ID {CommandId}", 
                            createdCommand.Name, createdCommand.Id);
                    }
                    logger.LogInformation("Successfully registered {Count} slash commands for guild {GuildId}", 
                        slashCommands.Count, config.Value.GuildId.Value);
                }
                else
                {
                    logger.LogWarning("Could not find guild with ID {GuildId}", config.Value.GuildId.Value);
                }
            }
            else
            {
                var existingCommands = await _client.GetGlobalApplicationCommandsAsync();
                foreach (var existingCommand in existingCommands)
                {
                    await existingCommand.DeleteAsync();
                }
                
                foreach (var command in slashCommands)
                {
                    var createdCommand = await _client.CreateGlobalApplicationCommandAsync(command.Build());
                    logger.LogInformation("Registered global command: {CommandName} with ID {CommandId}", 
                        createdCommand.Name, createdCommand.Id);
                }
                logger.LogInformation("Successfully registered {Count} global slash commands", slashCommands.Count);
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to register slash commands: {Message}", ex.Message);
        }
    }

    private async Task MessageReceivedAsync(SocketMessage message)
    {
        if (message.Author.IsBot || message.Author.IsWebhook) return;
        
        if (message.Channel is not IDMChannel && message.Channel is not ITextChannel) return;

        try
        {
            using var scope = serviceProvider.CreateScope();
            var messageHandler = scope.ServiceProvider.GetRequiredService<DiscordMessageHandler>();
            await messageHandler.HandleMessageAsync(message);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error handling Discord message");
        }
    }

    private async Task SlashCommandExecutedAsync(SocketSlashCommand command)
    {
        logger.LogInformation("Slash command executed: {CommandName} by {User}", command.Data.Name, command.User.Username);
        
        try
        {
            using var scope = serviceProvider.CreateScope();
            var interactionHandler = scope.ServiceProvider.GetRequiredService<DiscordInteractionHandler>();
            await interactionHandler.HandleInteractionAsync(command);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error handling slash command");
            if (!command.HasResponded)
            {
                await command.RespondAsync("An error occurred while processing the command.", ephemeral: true);
            }
        }
    }
    
    private async Task InteractionCreatedAsync(SocketInteraction interaction)
    {
        try
        {
            if (interaction is SocketSlashCommand)
            {
                return;
            }
            
            using var scope = serviceProvider.CreateScope();
            var interactionHandler = scope.ServiceProvider.GetRequiredService<DiscordInteractionHandler>();
            await interactionHandler.HandleInteractionAsync(interaction);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error handling Discord interaction");
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_client != null)
        {
            await _client.LogoutAsync();
            await _client.StopAsync();
            _client.Dispose();
        }
        await base.StopAsync(cancellationToken);
    }
}