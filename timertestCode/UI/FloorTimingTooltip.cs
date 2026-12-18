using Godot;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using timertest.Config;
using timertest.timertestCode.Timing;

namespace timertest.timertestCode.UI;

public static class FloorTimingTooltip
{
    public const string FloorMicrosMetaKey = "timertest_floor_time_micros";
    private const string MissingColor = "#B8B0A3";

    private static bool _errorLogged;

    public static void TryAppend(Control owner, NMapPointHistoryHoverTip tooltip)
    {
        try
        {
            if (!TimerConfig.HistoryEnabled || !TimerConfig.HistoryShowFloorTimeOnHover)
            {
                return;
            }

            if (!owner.HasMeta(FloorMicrosMetaKey))
            {
                return;
            }

            RichTextLabel? stats = tooltip.GetNodeOrNull<RichTextLabel>("%PlayerStats");
            if (stats == null)
            {
                return;
            }

            long micros = owner.GetMeta(FloorMicrosMetaKey).AsInt64();
            string line;
            if (micros < 0)
            {
                string missing = TimerLoc.Get(TimerLoc.Keys.HoverFloorTimeMissing, "Floor time: not recorded");
                line = $"[color={MissingColor}]{missing}[/color]";
            }
            else
            {
                string time = DurationFormatter.FormatDuration(micros, TimerConfig.HistoryShowHundredths);
                line = TimerLoc.GetFormatted(TimerLoc.Keys.HoverFloorTime, "Floor time: {Time}", "Time", time);
            }

            string current = stats.Text.TrimEnd('\n');
            stats.Text = current.Length == 0 ? line : $"{current}\n{line}";
        }
        catch (Exception ex)
        {
            if (!_errorLogged)
            {
                _errorLogged = true;
                MainFile.Logger.Error($"Could not append floor time to run history hover tip: {ex}");
            }
        }
    }
}
