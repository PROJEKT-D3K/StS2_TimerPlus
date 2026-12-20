using System.Globalization;
using Godot;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using timertest.timertestCode.Timing;

namespace timertest.timertestCode.UI;

public static class RunHistoryCharts
{
    public static void Add(
        VBoxContainer root,
        Control scrollHost,
        RunHistory history,
        HistoryTimeline timeline,
        bool showHundredths)
    {
        if (!timeline.HasRecordedFloors)
        {
            return;
        }

        new ChartSection(scrollHost, history, timeline, showHundredths).AddTo(root);
    }

    private sealed class ChartSection
    {
        private static readonly Color TitleColor = new(0.937f, 0.784f, 0.318f, 1f);
        private static readonly Color CreamColor = new(1f, 0.9647f, 0.8863f, 1f);
        private static readonly Color HeaderColor = new(0.84f, 0.79f, 0.68f, 0.95f);
        private static readonly Color DimColor = new(0.75f, 0.72f, 0.65f, 0.9f);
        private static readonly Color WarningColor = new(1f, 0.78f, 0.48f, 0.95f);
        private static readonly Color AverageColor = new(0.58f, 0.90f, 0.82f, 1f);

        private readonly Control _scrollHost;
        private readonly RunHistory _history;
        private readonly HistoryTimeline _timeline;
        private readonly bool _showHundredths;
        private readonly List<Button> _actButtons = new();

        private VBoxContainer _body = null!;
        private Button _toggleButton = null!;
        private Label _floorHeaderLabel = null!;
        private Label _averageLabel = null!;
        private Label _partialHintLabel = null!;
        private Label _noFilteredLabel = null!;
        private Label _cumulativeSummaryLabel = null!;
        private Label _cumulativeGapLabel = null!;
        private TimingLineChart _floorChart = null!;
        private TimingLineChart _cumulativeChart = null!;
        private bool _expanded;
        private int _selectedAct;
        private FloorCategoryFilter _filter = FloorCategoryFilter.All;

        public ChartSection(
            Control scrollHost,
            RunHistory history,
            HistoryTimeline timeline,
            bool showHundredths)
        {
            _scrollHost = scrollHost;
            _history = history;
            _timeline = timeline;
            _showHundredths = showHundredths;
            _selectedAct = FindInitialActIndex();
        }

        public void AddTo(VBoxContainer root)
        {
            _toggleButton = CreateToggleButton();
            _toggleButton.Pressed += OnTogglePressed;
            root.AddChild(_toggleButton);

            _body = new VBoxContainer
            {
                Name = "TimingChartsBody",
                Visible = false,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            _body.AddThemeConstantOverride("separation", 10);
            root.AddChild(_body);

            AddActCards();
            AddFloorChartCard();
            AddCumulativeCard();
            RefreshFloorChart();
            UpdateToggleButton();
        }

        private int FindInitialActIndex()
        {
            for (int i = 0; i < _timeline.Acts.Count; i++)
            {
                if (_timeline.Acts[i].HasPoints)
                {
                    return i;
                }
            }

            return 0;
        }

        private void OnTogglePressed()
        {
            _expanded = !_expanded;
            _body.Visible = _expanded;
            UpdateToggleButton();
            RefreshScrollLayoutSoon();
        }

        private void UpdateToggleButton()
        {
            string fallback = _expanded ? "Hide timing charts" : "Show timing charts";
            string key = _expanded ? TimerLoc.Keys.ChartToggleHide : TimerLoc.Keys.ChartToggleShow;
            _toggleButton.Text = (_expanded ? "[-] " : "[+] ") + TimerLoc.Get(key, fallback);
        }

        private void RefreshScrollLayoutSoon()
        {
            Callable.From(() =>
            {
                try
                {
                    if (!GodotObject.IsInstanceValid(_scrollHost) || !_scrollHost.IsInsideTree())
                    {
                        return;
                    }

                    (_scrollHost.GetParent() as Control)?.ResetSize();
                }
                catch (Exception ex)
                {
                    MainFile.Logger.Warn($"Could not refresh run history scroll after toggling charts: {ex.Message}");
                }
            }).CallDeferred();
        }

        private void AddActCards()
        {
            _body.AddChild(CreateSectionLabel(
                TimerLoc.Get(TimerLoc.Keys.ChartActsTitle, "Act times"),
                22,
                HeaderColor));

            GridContainer grid = new()
            {
                Columns = Math.Min(Math.Max(1, _timeline.Acts.Count), 4),
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            grid.AddThemeConstantOverride("h_separation", 10);
            grid.AddThemeConstantOverride("v_separation", 10);
            _body.AddChild(grid);

            for (int i = 0; i < _timeline.Acts.Count; i++)
            {
                HistoryActTimeline act = _timeline.Acts[i];
                PanelContainer card = new()
                {
                    SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                    MouseFilter = Control.MouseFilterEnum.Ignore,
                };
                card.AddThemeStyleboxOverride("panel", CreateCardStyle());

                VBoxContainer content = new()
                {
                    MouseFilter = Control.MouseFilterEnum.Ignore,
                };
                content.AddThemeConstantOverride("separation", 2);
                card.AddChild(content);

                content.AddChild(CreateLabel(
                    ResolveActTitle(act, i),
                    20,
                    TitleColor,
                    bold: true));

                content.AddChild(CreateLabel(
                    DurationFormatter.FormatDuration(act.TotalRecordedMicros, _showHundredths),
                    24,
                    CreamColor,
                    bold: true));

                string countText = act.IsPartial
                    ? TimerLoc.GetFormatted(
                        TimerLoc.Keys.ChartActPartial,
                        "{Recorded}/{Declared} floors recorded",
                        ("Recorded", act.RecordedFloorCount.ToString(CultureInfo.InvariantCulture)),
                        ("Declared", act.DeclaredFloorCount.ToString(CultureInfo.InvariantCulture)))
                    : TimerLoc.GetFormatted(
                        TimerLoc.Keys.ChartActCount,
                        "{Count} recorded floors",
                        "Count",
                        act.RecordedFloorCount.ToString(CultureInfo.InvariantCulture));
                content.AddChild(CreateLabel(
                    countText,
                    16,
                    act.IsPartial ? WarningColor : DimColor,
                    bold: false));

                grid.AddChild(card);
            }
        }

        private void AddFloorChartCard()
        {
            PanelContainer card = CreateChartCard();
            _body.AddChild(card);

            VBoxContainer content = new()
            {
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            content.AddThemeConstantOverride("separation", 8);
            card.AddChild(content);

            _floorHeaderLabel = CreateLabel(
                TimerLoc.Get(TimerLoc.Keys.ChartFloorTitle, "Floor time curve"),
                22,
                HeaderColor,
                bold: true);
            content.AddChild(_floorHeaderLabel);

            HBoxContainer actRow = new()
            {
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            actRow.AddThemeConstantOverride("separation", 8);
            content.AddChild(actRow);

            for (int i = 0; i < _timeline.Acts.Count; i++)
            {
                int actPosition = i;
                Button button = CreateChipButton(ResolveActChipTitle(_timeline.Acts[i], i), TitleColor, 17);
                button.Pressed += () => SelectAct(actPosition);
                _actButtons.Add(button);
                actRow.AddChild(button);
            }

            HBoxContainer filterRow = new()
            {
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            filterRow.AddThemeConstantOverride("separation", 8);
            content.AddChild(filterRow);

            AddFilterButton(filterRow, FloorCategoryFilter.Normal, FloorCategory.Normal, "Normal");
            AddFilterButton(filterRow, FloorCategoryFilter.Elite, FloorCategory.Elite, "Elite");
            AddFilterButton(filterRow, FloorCategoryFilter.Boss, FloorCategory.Boss, "Boss");
            AddFilterButton(filterRow, FloorCategoryFilter.Other, FloorCategory.None, "Non-combat");

            _floorChart = new TimingLineChart
            {
                CustomMinimumSize = new Vector2(0f, 215f),
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                MouseFilter = Control.MouseFilterEnum.Ignore,
                FocusMode = Control.FocusModeEnum.None,
            };
            content.AddChild(_floorChart);

            _noFilteredLabel = CreateLabel(
                TimerLoc.Get(TimerLoc.Keys.ChartAverageEmpty, "No floors match the current filter"),
                18,
                DimColor,
                bold: false);
            _noFilteredLabel.Visible = false;
            content.AddChild(_noFilteredLabel);

            _averageLabel = CreateLabel(string.Empty, 18, AverageColor, bold: true);
            content.AddChild(_averageLabel);

            _partialHintLabel = CreateLabel(string.Empty, 17, WarningColor, bold: false);
            _partialHintLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            _partialHintLabel.Visible = false;
            content.AddChild(_partialHintLabel);
        }

        private void AddFilterButton(
            HBoxContainer row,
            FloorCategoryFilter bit,
            FloorCategory category,
            string fallbackName)
        {
            string text = category switch
            {
                FloorCategory.Normal => TimerLoc.Get(TimerLoc.Keys.ChartFilterNormal, "Normal"),
                FloorCategory.Elite => TimerLoc.Get(TimerLoc.Keys.ChartFilterElite, "Elite"),
                FloorCategory.Boss => TimerLoc.Get(TimerLoc.Keys.ChartFilterBoss, "Boss"),
                _ => TimerLoc.Get(TimerLoc.Keys.ChartFilterOther, fallbackName),
            };

            Button button = CreateChipButton(text, TimingLineChart.ColorForCategory(category), 17);
            button.ToggleMode = true;
            button.ButtonPressed = true;
            button.Toggled += pressed =>
            {
                if (pressed)
                {
                    _filter |= bit;
                }
                else
                {
                    _filter &= ~bit;
                }

                RefreshFloorChart();
            };
            row.AddChild(button);
        }

        private void AddCumulativeCard()
        {
            PanelContainer card = CreateChartCard();
            _body.AddChild(card);

            VBoxContainer content = new()
            {
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            content.AddThemeConstantOverride("separation", 8);
            card.AddChild(content);

            content.AddChild(CreateLabel(
                TimerLoc.Get(TimerLoc.Keys.ChartTotalTitle, "Total time trend"),
                22,
                HeaderColor,
                bold: true));

            _cumulativeSummaryLabel = CreateLabel(
                TimerLoc.GetFormatted(
                    TimerLoc.Keys.ChartCumulativeSummary,
                    "Run total: {Total} · Recorded floors: {Recorded}",
                    ("Total", DurationFormatter.FormatDuration(_timeline.ReportedTotalMicros, _showHundredths)),
                    ("Recorded", DurationFormatter.FormatDuration(_timeline.TotalRecordedMicros, _showHundredths))),
                18,
                CreamColor,
                bold: false);
            content.AddChild(_cumulativeSummaryLabel);

            _cumulativeChart = new TimingLineChart
            {
                CustomMinimumSize = new Vector2(0f, 195f),
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                MouseFilter = Control.MouseFilterEnum.Ignore,
                FocusMode = Control.FocusModeEnum.None,
            };
            _cumulativeChart.ConfigureCumulativeSeries(_timeline.CumulativePoints);
            content.AddChild(_cumulativeChart);

            _cumulativeGapLabel = CreateLabel(
                TimerLoc.Get(
                    TimerLoc.Keys.ChartCumulativeGap,
                    "The cumulative line only includes recorded floors; older records may be missing non-combat floors."),
                17,
                WarningColor,
                bold: false);
            _cumulativeGapLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            _cumulativeGapLabel.Visible = _timeline.IsPartial || _timeline.HasUnattributedTotalGap;
            content.AddChild(_cumulativeGapLabel);
        }

        private void SelectAct(int actPosition)
        {
            if (actPosition < 0 || actPosition >= _timeline.Acts.Count || _selectedAct == actPosition)
            {
                return;
            }

            _selectedAct = actPosition;
            RefreshFloorChart();
        }

        private void RefreshFloorChart()
        {
            if (_timeline.Acts.Count == 0)
            {
                return;
            }

            _selectedAct = Math.Clamp(_selectedAct, 0, _timeline.Acts.Count - 1);
            for (int i = 0; i < _actButtons.Count; i++)
            {
                ApplyChipStyle(_actButtons[i], TitleColor, selected: i == _selectedAct, toggle: false);
            }

            HistoryActTimeline act = _timeline.Acts[_selectedAct];
            string actTitle = ResolveActTitle(act, _selectedAct);
            _floorHeaderLabel.Text = $"{TimerLoc.Get(TimerLoc.Keys.ChartFloorTitle, "Floor time curve")} · {actTitle}";

            HistoryFloorSeries series = act.Filter(_filter);
            bool hasPoints = series.Count > 0;
            _floorChart.Visible = hasPoints;
            _noFilteredLabel.Visible = !hasPoints;
            _averageLabel.Visible = hasPoints;
            _floorChart.ConfigureFloorSeries(
                series.Points,
                hasPoints ? series.AverageMicros : null,
                act.StartOrdinal,
                act.EndOrdinal);

            if (hasPoints)
            {
                _averageLabel.Text = TimerLoc.GetFormatted(
                    TimerLoc.Keys.ChartAverageValue,
                    "Filtered average: {Time} ({Count} floors)",
                    ("Time", DurationFormatter.FormatAverage(series.TotalMicros, series.Count, _showHundredths)),
                    ("Count", series.Count.ToString(CultureInfo.InvariantCulture)));
            }

            _partialHintLabel.Visible = act.IsPartial;
            if (act.IsPartial)
            {
                _partialHintLabel.Text = TimerLoc.GetFormatted(
                    TimerLoc.Keys.ChartPartialHint,
                    "Only {Recorded}/{Declared} floors are recorded for this act; the curve and average use recorded floors only.",
                    ("Recorded", act.RecordedFloorCount.ToString(CultureInfo.InvariantCulture)),
                    ("Declared", act.DeclaredFloorCount.ToString(CultureInfo.InvariantCulture)));
            }
        }

        private string ResolveActTitle(HistoryActTimeline act, int position)
        {
            if (act.HasDeclaredRange && act.ActIndex >= 0 && act.ActIndex < _history.Acts.Count)
            {
                try
                {
                    string title = SaveUtil.ActOrDeprecated(_history.Acts[act.ActIndex]).Title.GetFormattedText();
                    if (!string.IsNullOrWhiteSpace(title))
                    {
                        return title;
                    }
                }
                catch (Exception ex)
                {
                    MainFile.Logger.Warn($"Could not resolve act title at index {act.ActIndex}: {ex.Message}");
                }
            }

            if (!act.HasDeclaredRange && act.ActIndex < 0)
            {
                return TimerLoc.Get(TimerLoc.Keys.ChartOverflowFloors, "Other floors");
            }

            return TimerLoc.Get(TimerLoc.Keys.ChartAllFloors, "All floors");
        }

        private string ResolveActChipTitle(HistoryActTimeline act, int position)
        {
            if (act.HasDeclaredRange)
            {
                return TimerLoc.GetFormatted(
                    TimerLoc.Keys.ChartActChip,
                    "Act {Number}",
                    "Number",
                    (position + 1).ToString(CultureInfo.InvariantCulture));
            }

            return act.ActIndex < 0
                ? TimerLoc.Get(TimerLoc.Keys.ChartOverflowFloors, "Other floors")
                : TimerLoc.Get(TimerLoc.Keys.ChartAllFloors, "All floors");
        }

        private Button CreateToggleButton()
        {
            Button button = new()
            {
                Name = "TimingChartsToggle",
                FocusMode = Control.FocusModeEnum.None,
                MouseFilter = Control.MouseFilterEnum.Stop,
                MouseDefaultCursorShape = Control.CursorShape.PointingHand,
                Alignment = HorizontalAlignment.Left,
                CustomMinimumSize = new Vector2(0f, 42f),
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            };
            button.AddThemeStyleboxOverride("normal", CreateToggleStyle(hovered: false));
            button.AddThemeStyleboxOverride("hover", CreateToggleStyle(hovered: true));
            button.AddThemeStyleboxOverride("pressed", CreateToggleStyle(hovered: true));
            button.AddThemeStyleboxOverride("hover_pressed", CreateToggleStyle(hovered: true));
            button.AddThemeStyleboxOverride("focus", CreateToggleStyle(hovered: false));
            ApplyButtonFont(button, 20, TitleColor, bold: true);
            button.AddThemeColorOverride("font_hover_color", CreamColor);
            button.AddThemeColorOverride("font_pressed_color", CreamColor);
            button.AddThemeColorOverride("font_hover_pressed_color", CreamColor);
            return button;
        }

        private static Button CreateChipButton(string text, Color accent, int fontSize)
        {
            Button button = new()
            {
                Text = text,
                FocusMode = Control.FocusModeEnum.None,
                MouseFilter = Control.MouseFilterEnum.Stop,
                MouseDefaultCursorShape = Control.CursorShape.PointingHand,
                CustomMinimumSize = new Vector2(0f, 34f),
            };
            ApplyButtonFont(button, fontSize, accent, bold: false);
            ApplyChipStyle(button, accent, selected: false, toggle: true);
            return button;
        }

        private static void ApplyChipStyle(Button button, Color accent, bool selected, bool toggle)
        {
            if (toggle)
            {
                StyleBoxFlat active = CreateChipStyle(accent, active: true);
                StyleBoxFlat inactive = CreateChipStyle(accent, active: false);
                button.AddThemeStyleboxOverride("normal", inactive);
                button.AddThemeStyleboxOverride("hover", CreateChipStyle(accent, active: false, hovered: true));
                button.AddThemeStyleboxOverride("pressed", active);
                button.AddThemeStyleboxOverride("hover_pressed", CreateChipStyle(accent, active: true, hovered: true));
                button.AddThemeStyleboxOverride("focus", inactive);
                button.AddThemeColorOverride("font_color", DimColor);
                button.AddThemeColorOverride("font_hover_color", CreamColor);
                button.AddThemeColorOverride("font_pressed_color", accent);
                button.AddThemeColorOverride("font_hover_pressed_color", accent.Lightened(0.25f));
                return;
            }

            StyleBoxFlat selectedStyle = CreateChipStyle(accent, active: true);
            StyleBoxFlat unselectedStyle = CreateChipStyle(accent, active: false);
            button.AddThemeStyleboxOverride("normal", selected ? selectedStyle : unselectedStyle);
            button.AddThemeStyleboxOverride("hover", selected ? CreateChipStyle(accent, active: true, hovered: true)
                : CreateChipStyle(accent, active: false, hovered: true));
            button.AddThemeStyleboxOverride("pressed", selectedStyle);
            button.AddThemeStyleboxOverride("hover_pressed", selectedStyle);
            button.AddThemeStyleboxOverride("focus", selected ? selectedStyle : unselectedStyle);
            Color fontColor = selected ? accent : DimColor;
            button.AddThemeColorOverride("font_color", fontColor);
            button.AddThemeColorOverride("font_hover_color", selected ? accent.Lightened(0.25f) : CreamColor);
            button.AddThemeColorOverride("font_pressed_color", accent);
            button.AddThemeColorOverride("font_hover_pressed_color", accent.Lightened(0.25f));
        }

        private static void ApplyButtonFont(Button button, int fontSize, Color color, bool bold)
        {
            Font? font = TimerUiResources.GetFont(bold);
            if (font != null)
            {
                button.AddThemeFontOverride("font", font);
            }

            button.AddThemeFontSizeOverride("font_size", fontSize);
            button.AddThemeColorOverride("font_color", color);
            button.AddThemeColorOverride("font_outline_color", new Color(0f, 0f, 0f, 0.4f));
            button.AddThemeConstantOverride("outline_size", 0);
        }

        private static PanelContainer CreateChartCard()
        {
            PanelContainer card = new()
            {
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            card.AddThemeStyleboxOverride("panel", CreateCardStyle());
            return card;
        }

        private static StyleBoxFlat CreateCardStyle()
        {
            return new StyleBoxFlat
            {
                BgColor = new Color(0.055f, 0.065f, 0.075f, 0.60f),
                BorderColor = new Color(0.73f, 0.58f, 0.24f, 0.32f),
                BorderWidthLeft = 1,
                BorderWidthTop = 1,
                BorderWidthRight = 1,
                BorderWidthBottom = 1,
                CornerRadiusTopLeft = 8,
                CornerRadiusTopRight = 8,
                CornerRadiusBottomLeft = 8,
                CornerRadiusBottomRight = 8,
                ContentMarginLeft = 14,
                ContentMarginTop = 10,
                ContentMarginRight = 14,
                ContentMarginBottom = 10,
            };
        }

        private static StyleBoxFlat CreateToggleStyle(bool hovered)
        {
            return new StyleBoxFlat
            {
                BgColor = hovered ? new Color(0.10f, 0.115f, 0.125f, 0.82f) : new Color(0.055f, 0.065f, 0.075f, 0.66f),
                BorderColor = hovered ? new Color(0.93f, 0.78f, 0.32f, 0.75f) : new Color(0.73f, 0.58f, 0.24f, 0.42f),
                BorderWidthLeft = 1,
                BorderWidthTop = 1,
                BorderWidthRight = 1,
                BorderWidthBottom = 1,
                CornerRadiusTopLeft = 8,
                CornerRadiusTopRight = 8,
                CornerRadiusBottomLeft = 8,
                CornerRadiusBottomRight = 8,
                ContentMarginLeft = 14,
                ContentMarginTop = 6,
                ContentMarginRight = 14,
                ContentMarginBottom = 6,
            };
        }

        private static StyleBoxFlat CreateChipStyle(Color accent, bool active, bool hovered = false)
        {
            return new StyleBoxFlat
            {
                BgColor = active
                    ? new Color(accent.R * 0.22f, accent.G * 0.22f, accent.B * 0.22f, hovered ? 0.95f : 0.85f)
                    : new Color(0.08f, 0.09f, 0.10f, hovered ? 0.90f : 0.70f),
                BorderColor = active
                    ? new Color(accent.R, accent.G, accent.B, 0.85f)
                    : new Color(0.84f, 0.79f, 0.68f, hovered ? 0.50f : 0.26f),
                BorderWidthLeft = 1,
                BorderWidthTop = 1,
                BorderWidthRight = 1,
                BorderWidthBottom = 1,
                CornerRadiusTopLeft = 6,
                CornerRadiusTopRight = 6,
                CornerRadiusBottomLeft = 6,
                CornerRadiusBottomRight = 6,
                ContentMarginLeft = 12,
                ContentMarginTop = 5,
                ContentMarginRight = 12,
                ContentMarginBottom = 5,
            };
        }

        private static Label CreateSectionLabel(string text, int fontSize, Color color)
        {
            return CreateLabel(text, fontSize, color, bold: true);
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
}
