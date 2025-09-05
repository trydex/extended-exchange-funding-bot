using ExtendedExchangeBot.Data.Entities;
using ExtendedExchangeBot.Models;

namespace ExtendedExchangeBot.Interfaces;

public interface IExchangeApiClient
{
    Task<List<string>> GetAllMarketsAsync(CancellationToken cancellationToken = default);
    
    Task<List<FundingRateSnapshot>> GetLatestFundingRatesAsync(
        List<string>? markets = null,
        CancellationToken cancellationToken = default);
    
    Task<TopFundingRates> GetTopFundingRatesAsync(
        int n = 5,
        List<string>? markets = null,
        CancellationToken cancellationToken = default);
    
    Task<(List<string> markets, List<FundingRateSnapshot> snapshots)> GetMarketsWithFundingAsync(
        CancellationToken cancellationToken = default);
}

public interface IUserSettingsService
{
    Task<UserSettings?> GetUserSettingsAsync(long userId);
    Task<UserSettings> GetOrCreateUserSettingsAsync(long userId, long chatId);
    Task<UserSettings> GetOrCreateUserSettingsAsync(long userId, long chatId, Platform platform, ulong? discordUserId = null, ulong? discordChannelId = null);
    Task SaveUserSettingsAsync(UserSettings settings);
    Task<bool> UpdateNotificationTimeAsync(long userId, int minutes);
    Task<bool> UpdateFundingThresholdAsync(long userId, double threshold);
    Task<bool> ToggleNotificationsAsync(long userId);
    Task<bool> UpdateEnabledMarketsAsync(long userId, List<string> markets);
    Task<bool> ToggleMarketAsync(long userId, string market);
    Task<List<UserSettings>> GetAllActiveUsersAsync();
}

public interface INotificationService
{
    Task CheckAndSendNotificationsAsync(List<FundingRateSnapshot> fundingRates);
}

public interface IMessageFormatter
{
    string FormatFundingRates(TopFundingRates topRates);
    string FormatUserSettings(UserSettings settings);
    string FormatNotificationAlert(string market, decimal rate, int timeUntil, AlertType alertType);
    string FormatBatchedNotificationAlert(List<NotificationAlert> alerts);
    string FormatHelpMessage();
    string FormatMarketsSummary(List<FundingRateSnapshot> markets);
    string FormatMarketOverview(List<FundingRateSnapshot> allMarkets);
}

public interface IKeyboardService
{
    object GetMainMenuKeyboard();
    object GetSettingsKeyboard();
    object GetTimeSelectionKeyboard();
    object GetThresholdSelectionKeyboard();
    Task<object> GetMarketsKeyboardAsync(List<string> selectedMarkets, bool allMarketsEnabled = false, int page = 0, CancellationToken cancellationToken = default);
    object GetNotificationResponseKeyboard();
}