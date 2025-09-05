# Extended Exchange Funding Rate Bot

Telegram bot for monitoring funding rates on Extended Exchange.

## Features

- 📊 Real-time funding rate monitoring
- 🔔 Notifications (time-based and threshold-based)
- 📈 Market selection and filtering
- ⏰ Configurable alert timing

## Prerequisites

- .NET 9.0 SDK or later
- Extended Exchange API key
- Discord Bot Token
- Telegram Bot Token

## Configuration

### 1. Extended Exchange API Key

Get your API key from Extended Exchange and configure it in `appsettings.json`:

```json
"ExchangeApi": {
  "ApiKey": "YOUR_API_KEY_HERE"
}
```

### 2. Telegram Bot Token

1. Create a bot via [@BotFather](https://t.me/botfather) on Telegram
2. Get your bot token
3. Add it to `appsettings.json`:

```json
"Telegram": {
  "BotToken": "YOUR_BOT_TOKEN_HERE"
}
```

### 3. Discord Bot Token

1. Create a bot via [@Discord developer portal](https://discord.com/developers/applications)
2. Get your bot token
3. Add it to `appsettings.json`:

```json
"Discord": {
  "BotToken": "YOUR_BOT_TOKEN_HERE"
}
```

## Running the Bot


```bash
cd src/ExtendedExchangeBot
dotnet publish -c Release
./bin/Release/net9.0/publish/ExtendedExchangeBot
```

## Main Menu Options

- 📊 **Get Current Funding Rates** - View top 5 funding rates
- ⚙️ **Settings** - Configure notifications and preferences
- 📈 **My Markets** - View your selected markets
- 🔔 **Notifications** - Toggle notifications on/off
- ℹ️ **Help** - Get help information

## Settings

- **Notification Time** - Set how many minutes before funding to receive alerts (5-60 min)
- **Funding Threshold** - Set minimum funding rate for alerts (0.01% - 2%)
- **Select Markets** - Choose which markets to monitor
- **Toggle Notifications** - Enable/disable all notifications
