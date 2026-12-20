using Godot;
using MegaCrit.Sts2.Core.Nodes.Screens.RunHistoryScreen;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Runs.History;
using timertest.Config;
using timertest.timertestCode.Timing;

namespace timertest.timertestCode.UI;

public static class RunHistoryPanel
{
    private const string PanelName = "FloorTimingPanel";
    private const string ContainerPath = "ScreenContents/Content/Container";

    private static readonly Color TitleColor = new(0.937f, 0.784f, 0.318f, 1f);
    private static readonly Color CreamColor = new(1f, 0.9647f, 0.8863f, 1f);
    private static readonly Color HeaderColor = new(0.84f, 0.79f, 0.68f, 0.9f);
    private static readonly Color DimColor = new(0.75f, 0.72f, 0.65f, 0.85f);

    private static bool _missingContainerLogged;

    public static void Attach(NRunHistory screen, RunHistory history, RunTimingRecord? record)
    {
        try
        {
            Control? container = screen.GetNodeOrNull<Control>(ContainerPath);
            if (container == null)
            {
                if (!_missingContainerLogged)
                {
                    _missingContainerLogged = true;
                    MainFile.Logger.Warn($"Run history container not found at {ContainerPath}; floor timing panel was not injected.");
                }
                return;
            }

            if (!TimerConfig.HistoryEnabled)
            {
                RemoveExisting(container);
                return;
            }

            bool showNormal = TimerConfig.HistoryShowNormal;
            bool showElite = TimerConfig.HistoryShowElite;
            bool showBoss = TimerConfig.HistoryShowBoss;
            if (!showNormal && !showElite && !showBoss)
            {
                RemoveExisting(container);
                return;
            }

            Control panel = BuildPanel(container, history, record, showNormal, showElite, showBoss, TimerConfig.HistoryShowHundredths);
            RemoveExisting(container);
            container.AddChild(panel);
            int targetIndex = Math.Min(1, container.GetChildCount() - 1);
            container.MoveChild(panel, targetIndex);
        }
        catch (Exception ex)
        {
            MainFile.Logger.Error($"Could not inject floor timing into run history: {ex}");
        }
    }

    private static void RemoveExisting(Control container)
    {
        Control? oldPanel = container.GetNodeOrNull<Control>(PanelName);
        if (oldPanel == null)
        {
            return;
        }

        container.RemoveChild(oldPanel);
        oldPanel.QueueFree();
    }

    private static Control BuildPanel(
        Control container,
        RunHistory history,
        RunTimingRecord? record,
        bool showNormal,
        bool showElite,
        bool showBoss,
        bool showHundredths)
    {
        MarginContainer margin = new()
        {
            Name = PanelName,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        margin.AddThemeConstantOverride("margin_left", 64);
        margin.AddThemeConstantOverride("margin_right", 64);
        margin.AddThemeConstantOverride("margin_top", 2);
        margin.AddThemeConstantOverride("margin_bottom", 6);

        VBoxContainer root = new()
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        root.AddThemeConstantOverride("separation", 6);
        margin.AddChild(root);

        root.AddChild(CreateLabel(
            TimerLoc.Get(TimerLoc.Keys.HistoryTitle, "Floor Timing"),
            26,
            TitleColor,
            bold: true));

        if (record == null)
        {
            root.AddChild(CreateLabel(
                TimerLoc.Get(TimerLoc.Keys.HistoryNoData, "No floor timing data was recorded for this run."),
                22,
                DimColor,
                bold: false));
            return margin;
        }

        List<FloorRecord> floors = record.Floors ?? new List<FloorRecord>();
        FloorStats normalStats = FloorStats.Compute(floors, FloorCategory.Normal);
        FloorStats eliteStats = FloorStats.Compute(floors, FloorCategory.Elite);
        FloorStats bossStats = FloorStats.Compute(floors, FloorCategory.Boss);

        if (normalStats.Count + eliteStats.Count + bossStats.Count == 0)
        {
            root.AddChild(CreateLabel(
                TimerLoc.Get(TimerLoc.Keys.HistoryNoFloors, "No combat floors were recorded for this run."),
                22,
                DimColor,
                bold: false));
        }
        else
        {
            GridContainer grid = new()
            {
                Columns = 5,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            grid.AddThemeConstantOverride("h_separation", 18);
            grid.AddThemeConstantOverride("v_separation", 4);
            root.AddChild(grid);

            AddHeaderCell(grid, TimerLoc.Get(TimerLoc.Keys.ColumnCategory, "Floor Type"), HorizontalAlignment.Left);
            AddHeaderCell(grid, TimerLoc.Get(TimerLoc.Keys.ColumnMax, "Longest"), HorizontalAlignment.Right);
            AddHeaderCell(grid, TimerLoc.Get(TimerLoc.Keys.ColumnMin, "Shortest"), HorizontalAlignment.Right);
            AddHeaderCell(grid, TimerLoc.Get(TimerLoc.Keys.ColumnAverage, "Average"), HorizontalAlignment.Right);
            AddHeaderCell(grid, TimerLoc.Get(TimerLoc.Keys.ColumnSamples, "Floors"), HorizontalAlignment.Right);

            AddStatRow(
                grid,
                showNormal,
                TimerLoc.Get(TimerLoc.Keys.CategoryNormal, "Normal Combat"),
                normalStats,
                showHundredths);
            AddStatRow(
                grid,
                showElite,
                TimerLoc.Get(TimerLoc.Keys.CategoryElite, "Elite"),
                eliteStats,
                showHundredths);
            AddStatRow(
                grid,
                showBoss,
                TimerLoc.Get(TimerLoc.Keys.CategoryBoss, "Boss"),
                bossStats,
                showHundredths);
        }

        List<int> actFloorCounts = new();
        if (history.MapPointHistory != null)
        {
            foreach (List<MapPointHistoryEntry>? actEntries in history.MapPointHistory)
            {
                actFloorCounts.Add(actEntries?.Count ?? 0);
            }
        }

        HistoryTimeline timeline = HistoryTimeline.Build(record, actFloorCounts);
        RunHistoryCharts.Add(root, container, history, timeline, showHundredths);
        return margin;
    }

    private static void AddHeaderCell(GridContainer grid, string text, HorizontalAlignment alignment)
    {
        Label label = CreateLabel(text, 20, HeaderColor, bold: true);
        label.HorizontalAlignment = alignment;
        label.SizeFlagsHorizontal = alignment == HorizontalAlignment.Left
            ? Control.SizeFlags.ExpandFill
            : Control.SizeFlags.ShrinkEnd;
        label.CustomMinimumSize = alignment == HorizontalAlignment.Left
            ? new Vector2(260, 0)
            : new Vector2(150, 0);
        grid.AddChild(label);
    }

    private static void AddStatRow(
        GridContainer grid,
        bool visible,
        string categoryName,
        FloorStats stats,
        bool showHundredths)
    {
        if (!visible)
        {
            return;
        }

        string placeholder = DurationFormatter.Placeholder(showHundredths);
        string max = stats.HasSamples ? DurationFormatter.FormatDuration(stats.MaxMicros, showHundredths) : placeholder;
        string min = stats.HasSamples ? DurationFormatter.FormatDuration(stats.MinMicros, showHundredths) : placeholder;
        string average = stats.HasSamples
            ? DurationFormatter.FormatAverage(stats.TotalMicros, stats.Count, showHundredths)
            : placeholder;

        Label category = CreateLabel(categoryName, 22, CreamColor, bold: true);
        category.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        category.CustomMinimumSize = new Vector2(260, 0);
        grid.AddChild(category);

        grid.AddChild(CreateNumericCell(max, 22, CreamColor, 150));
        grid.AddChild(CreateNumericCell(min, 22, CreamColor, 150));
        grid.AddChild(CreateNumericCell(average, 22, CreamColor, 150));
        grid.AddChild(CreateNumericCell(stats.Count.ToString(), 22, DimColor, 100));
    }

    private static Label CreateNumericCell(string text, int fontSize, Color color, float minimumWidth)
    {
        Label label = CreateLabel(text, fontSize, color, bold: false);
        label.HorizontalAlignment = HorizontalAlignment.Right;
        label.SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd;
        label.CustomMinimumSize = new Vector2(minimumWidth, 0);
        return label;
    }

    private static Label CreateLabel(string text, int fontSize, Color color, bool bold)
    {
        Label label = new()
        {
            Text = text,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };

        Font? font = TimerUiResources.GetFont(bold);
        if (font != null)
        {
            label.AddThemeFontOverride("font", font);
        }

        label.AddThemeFontSizeOverride("font_size", fontSize);
        label.AddThemeColorOverride("font_color", color);
        label.AddThemeColorOverride("font_shadow_color", new Color(0f, 0f, 0f, 0.55f));
        label.AddThemeConstantOverride("shadow_offset_x", 2);
        label.AddThemeConstantOverride("shadow_offset_y", 2);
        label.AddThemeConstantOverride("shadow_outline_size", 0);
        return label;
    }
}
