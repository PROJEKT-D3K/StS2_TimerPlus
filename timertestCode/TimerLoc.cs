using MegaCrit.Sts2.Core.Localization;

namespace timertest.timertestCode;

public static class TimerLoc
{
    public static class Keys
    {
        public const string FloorLabel = "FLOOR_LABEL";
        public const string RunLabel = "RUN_LABEL";
        public const string HistoryTitle = "HISTORY_TITLE";
        public const string HistoryNoData = "HISTORY_NO_DATA";
        public const string HistoryNoFloors = "HISTORY_NO_FLOORS";
        public const string ColumnCategory = "COLUMN_CATEGORY";
        public const string ColumnMax = "COLUMN_MAX";
        public const string ColumnMin = "COLUMN_MIN";
        public const string ColumnAverage = "COLUMN_AVERAGE";
        public const string ColumnSamples = "COLUMN_SAMPLES";
        public const string CategoryNormal = "CATEGORY_NORMAL";
        public const string CategoryElite = "CATEGORY_ELITE";
        public const string CategoryBoss = "CATEGORY_BOSS";
    }

    private static readonly HashSet<string> LoggedErrors = new();

    public static string Get(string key, string fallback)
    {
        return Get("timer_ui", key, fallback);
    }

    public static string Get(string table, string key, string fallback)
    {
        try
        {
            LocString? locString = LocString.GetIfExists(table, key);
            return locString?.GetFormattedText() ?? fallback;
        }
        catch (Exception ex)
        {
            string errorKey = $"{table}:{key}";
            if (LoggedErrors.Add(errorKey))
            {
                MainFile.Logger.Warn($"Could not read localization key {table}/{key}: {ex.Message}");
            }
            return fallback;
        }
    }
}
