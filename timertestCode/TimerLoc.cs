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
        public const string HoverFloorTime = "HOVER_FLOOR_TIME";
        public const string HoverFloorTimeMissing = "HOVER_FLOOR_TIME_MISSING";
        public const string ColumnCategory = "COLUMN_CATEGORY";
        public const string ColumnMax = "COLUMN_MAX";
        public const string ColumnMin = "COLUMN_MIN";
        public const string ColumnAverage = "COLUMN_AVERAGE";
        public const string ColumnSamples = "COLUMN_SAMPLES";
        public const string CategoryNormal = "CATEGORY_NORMAL";
        public const string CategoryElite = "CATEGORY_ELITE";
        public const string CategoryBoss = "CATEGORY_BOSS";
        public const string ChartToggleShow = "CHART_TOGGLE_SHOW";
        public const string ChartToggleHide = "CHART_TOGGLE_HIDE";
        public const string ChartActsTitle = "CHART_ACTS_TITLE";
        public const string ChartFloorTitle = "CHART_FLOOR_TITLE";
        public const string ChartTotalTitle = "CHART_TOTAL_TITLE";
        public const string ChartActChip = "CHART_ACT_CHIP";
        public const string ChartAllFloors = "CHART_ALL_FLOORS";
        public const string ChartOverflowFloors = "CHART_OVERFLOW_FLOORS";
        public const string ChartFilterNormal = "CHART_FILTER_NORMAL";
        public const string ChartFilterElite = "CHART_FILTER_ELITE";
        public const string ChartFilterBoss = "CHART_FILTER_BOSS";
        public const string ChartFilterOther = "CHART_FILTER_OTHER";
        public const string ChartAverageValue = "CHART_AVERAGE_VALUE";
        public const string ChartAverageEmpty = "CHART_AVERAGE_EMPTY";
        public const string ChartActCount = "CHART_ACT_COUNT";
        public const string ChartActPartial = "CHART_ACT_PARTIAL";
        public const string ChartPartialHint = "CHART_PARTIAL_HINT";
        public const string ChartCumulativeSummary = "CHART_CUMULATIVE_SUMMARY";
        public const string ChartCumulativeGap = "CHART_CUMULATIVE_GAP";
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
            LogError(table, key, ex);
            return fallback;
        }
    }

    public static string GetFormatted(string key, string fallback, string variableName, string variableValue)
    {
        return GetFormatted(key, fallback, new[] { (variableName, variableValue) });
    }

    public static string GetFormatted(string key, string fallback, params (string Name, string Value)[] variables)
    {
        try
        {
            LocString? locString = LocString.GetIfExists("timer_ui", key);
            if (locString == null)
            {
                return ReplaceFallback(fallback, variables);
            }

            foreach ((string name, string value) in variables)
            {
                locString.Add(name, value);
            }

            return locString.GetFormattedText();
        }
        catch (Exception ex)
        {
            LogError("timer_ui", key, ex);
            return ReplaceFallback(fallback, variables);
        }
    }

    private static string ReplaceFallback(string fallback, (string Name, string Value)[] variables)
    {
        string text = fallback;
        foreach ((string name, string value) in variables)
        {
            text = text.Replace("{" + name + "}", value, StringComparison.Ordinal);
        }

        return text;
    }

    private static void LogError(string table, string key, Exception ex)
    {
        string errorKey = $"{table}:{key}";
        if (LoggedErrors.Add(errorKey))
        {
            MainFile.Logger.Warn($"Could not read localization key {table}/{key}: {ex.Message}");
        }
    }
}
