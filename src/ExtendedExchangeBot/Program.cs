using Discord;
using Discord.WebSocket;
using ExtendedExchangeBot.Data;
using ExtendedExchangeBot.Data.Entities;
using ExtendedExchangeBot.Discord.Configuration;
using ExtendedExchangeBot.Discord.Handlers;
using ExtendedExchangeBot.Discord.Services;
using ExtendedExchangeBot.Interfaces;
using ExtendedExchangeBot.Services;
using ExtendedExchangeBot.Shared.Configuration;
using ExtendedExchangeBot.Telegram.Configuration;
using ExtendedExchangeBot.Telegram.Handlers;
using ExtendedExchangeBot.Telegram.Services;
using Microsoft.EntityFrameworkCore;
using Polly;
using Polly.Extensions.Http;
using Quartz;
using Serilog;
using Telegram.Bot;

Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .CreateBootstrapLogger();

try
{
    var builder = Host.CreateApplicationBuilder(args);
    
    var environment = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? "Production";
    Log.Information("Starting application in {Environment} environment", environment);
    
    builder.Configuration
        .SetBasePath(Directory.GetCurrentDirectory())
        .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
        .AddJsonFile($"appsettings.{environment}.json", optional: true, reloadOnChange: true)
        .AddEnvironmentVariables();

    builder.Services.AddSerilog((services, lc) => lc
        .ReadFrom.Configuration(builder.Configuration)
        .ReadFrom.Services(services));

    builder.Services.Configure<TelegramConfiguration>(
        builder.Configuration.GetSection("Telegram"));
    builder.Services.Configure<DiscordConfiguration>(
        builder.Configuration.GetSection("Discord"));
    builder.Services.Configure<ExchangeApiConfiguration>(
        builder.Configuration.GetSection("ExchangeApi"));
    builder.Services.Configure<MonitoringConfiguration>(
        builder.Configuration.GetSection("Monitoring"));

    builder.Services.AddDbContext<BotDbContext>(options =>
        options.UseSqlite(builder.Configuration.GetConnectionString("DefaultConnection") ?? "Data Source=bot.db"));

    builder.Services.AddHttpClient<IExchangeApiClient, ExchangeApiClient>()
        .AddPolicyHandler(GetRetryPolicy())
        .AddPolicyHandler(GetCircuitBreakerPolicy());

    builder.Services.AddHttpClient("telegram_bot_client")
        .AddTypedClient<ITelegramBotClient>((httpClient, sp) =>
        {
            var config = sp.GetRequiredService<IConfiguration>();
            var token = config.GetValue<string>("Telegram:BotToken");
            return new TelegramBotClient(token!, httpClient);
        });

    builder.Services.AddSingleton<IUserSettingsService, UserSettingsService>();
    builder.Services.AddSingleton<INotificationService, NotificationService>();
    builder.Services.AddSingleton<IMessageFormatter, MessageFormatter>();
    builder.Services.AddSingleton<IKeyboardService, TelegramKeyboardService>();
    builder.Services.AddSingleton<IDiscordComponentService, DiscordComponentService>();
    builder.Services.AddSingleton<IDiscordClientService, DiscordClientService>();

    builder.Services.AddScoped<TelegramCommandHandler>();
    builder.Services.AddScoped<TelegramCallbackHandler>();
    builder.Services.AddScoped<TelegramUpdateHandler>();
    
    builder.Services.AddScoped<DiscordCommandHandler>();
    builder.Services.AddScoped<DiscordMessageHandler>();
    builder.Services.AddScoped<DiscordInteractionHandler>();

    builder.Services.AddQuartz(q =>
    {
        var jobKey = new JobKey("FundingMonitorJob");
        q.AddJob<FundingMonitorJob>(opts => opts.WithIdentity(jobKey));

        q.AddTrigger(opts => opts
            .ForJob(jobKey)
            .WithIdentity("FundingMonitorTrigger")
            .WithSimpleSchedule(x => x
                .WithIntervalInSeconds(30)
                .RepeatForever()));
    });

    builder.Services.AddQuartzHostedService(q => q.WaitForJobsToComplete = true);

    builder.Services.AddHostedService<MarketSyncService>();
    builder.Services.AddHostedService<TelegramBotService>();
    builder.Services.AddHostedService<DiscordBotService>();

    var host = builder.Build();
    
    using (var scope = host.Services.CreateScope())
    {
        var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        var telegramToken = configuration.GetValue<string>("Telegram:BotToken");
        var apiKey = configuration.GetValue<string>("ExchangeApi:ApiKey");
        
        Log.Information("Configuration loaded:");
        Log.Information("- Telegram Bot Token: {Configured}", !string.IsNullOrEmpty(telegramToken) ? "Configured" : "Missing");
        Log.Information("- Exchange API Key: {Configured}", !string.IsNullOrEmpty(apiKey) ? "Configured" : "Missing");
        
        if (string.IsNullOrEmpty(telegramToken) || telegramToken.StartsWith("YOUR_"))
        {
            Log.Fatal("Telegram Bot Token is not configured! Please set it in appsettings.json or appsettings.{Environment}.json", environment);
            return;
        }
    }
    
    using (var scope = host.Services.CreateScope())
    {
        var context = scope.ServiceProvider.GetRequiredService<BotDbContext>();
        await context.Database.EnsureCreatedAsync();
        
        var hasMarkets = await context.Markets.AnyAsync();
        if (!hasMarkets)
        {
            Log.Information("No markets found in database. Performing initial sync...");
            var exchangeApiClient = scope.ServiceProvider.GetRequiredService<IExchangeApiClient>();
            
            try
            {
                var markets = await exchangeApiClient.GetAllMarketsAsync();
                foreach (var market in markets)
                {
                    context.Markets.Add(new MarketEntity
                    {
                        Symbol = market,
                        IsActive = true
                    });
                }
                
                await context.SaveChangesAsync();
                Log.Information("Initial market sync completed. Added {Count} markets", markets.Count);
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Failed to sync markets during startup. MarketSyncService will retry later");
            }
        }
    }
    
    await host.RunAsync();
}
catch (Exception ex)
{
    Log.Fatal(ex, "Application terminated unexpectedly");
}
finally
{
    await Log.CloseAndFlushAsync();
}

return;

static IAsyncPolicy<HttpResponseMessage> GetRetryPolicy() =>
    HttpPolicyExtensions
        .HandleTransientHttpError()
        .OrResult(msg => !msg.IsSuccessStatusCode)
        .WaitAndRetryAsync(
            3,
            retryAttempt => TimeSpan.FromSeconds(Math.Pow(2, retryAttempt)));

static IAsyncPolicy<HttpResponseMessage> GetCircuitBreakerPolicy() =>
    HttpPolicyExtensions
        .HandleTransientHttpError()
        .CircuitBreakerAsync(5, TimeSpan.FromSeconds(30));