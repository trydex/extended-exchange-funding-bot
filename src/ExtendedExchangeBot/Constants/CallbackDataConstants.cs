namespace ExtendedExchangeBot.Constants;

public static class CallbackDataConstants
{
    public const string Settings = "settings";
    public const string BackToMain = "back_to_main";
    
    public static class SettingsMenu
    {
        public const string Time = "settings_time";
        public const string Threshold = "settings_threshold";
        public const string Markets = "settings_markets";
        public const string Toggle = "settings_toggle";
        public const string Timezone = "settings_timezone";
    }
    
    public static class Prefixes
    {
        public const string Time = "time_";
        public const string Threshold = "threshold_";
        public const string Market = "market_";
    }
    
    public static class TimeOptions
    {
        public const string Min5 = "time_5";
        public const string Min10 = "time_10";
        public const string Min15 = "time_15";
        public const string Min30 = "time_30";
        public const string Min45 = "time_45";
        public const string Min60 = "time_60";
    }
    
    public static class ThresholdOptions
    {
        public const string Percent0 = "threshold_0";
        public const string Percent001 = "threshold_0.0001";
        public const string Percent005 = "threshold_0.0005";
        public const string Percent01 = "threshold_0.001";
        public const string Percent05 = "threshold_0.005";
        public const string Percent1 = "threshold_0.01";
        public const string Percent2 = "threshold_0.02";
    }
}