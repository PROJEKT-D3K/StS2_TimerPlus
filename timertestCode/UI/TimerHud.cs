using Godot;
using timertest.Config;
using timertest.timertestCode.Game;
using timertest.timertestCode.Timing;

namespace timertest.timertestCode.UI;

public partial class TimerHud : CanvasLayer
{
    public const string NodeName = "FloorTimerHud";
    private const float BaseWidth = 330f;
    private const float EdgeMargin = 24f;
    private const float TopMargin = 96f;

    private readonly record struct HudConfig(
        bool EnableHud,
        bool ShowFloor,
        bool ShowRun,
        bool ShowFloorOnNonCombat,
        bool ShowHundredths,
        HudPosition Position,
        double Scale,
        double Opacity);

    private readonly record struct LayoutKey(
        Vector2 ViewportSize,
        bool FloorVisible,
        bool RunVisible,
        HudPosition Position,
        int ScaleKey,
        int OpacityKey);

    private PanelContainer _panel = null!;
    private HBoxContainer _floorRow = null!;
    private HBoxContainer _runRow = null!;
    private Label _floorValue = null!;
    private Label _runValue = null!;
    private LayoutKey? _lastLayoutKey;

    public static void EnsureAttached(Node run)
    {
        if (run.GetNodeOrNull<TimerHud>(NodeName) != null)
        {
            return;
        }

        TimerHud hud = new() { Name = NodeName };
        run.AddChild(hud);
    }

    public override void _Ready()
    {
        Layer = 20;
        BuildUi();
    }

    public override void _Process(double delta)
    {
        try
        {
            UpdateHud();
        }
        catch (Exception ex)
        {
            MainFile.Logger.Error($"Floor timer HUD update failed: {ex}");
            SetProcess(false);
        }
    }

    private void BuildUi()
    {
        _panel = new PanelContainer
        {
            Name = "HudPanel",
            CustomMinimumSize = new Vector2(BaseWidth, 0),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _panel.AddThemeStyleboxOverride("panel", CreatePanelStyle());
        AddChild(_panel);

        VBoxContainer box = new()
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        box.AddThemeConstantOverride("separation", 2);
        _panel.AddChild(box);

        _floorRow = CreateRow(TimerLoc.Get(TimerLoc.Keys.FloorLabel, "Floor"), out _floorValue);
        _runRow = CreateRow(TimerLoc.Get(TimerLoc.Keys.RunLabel, "Run"), out _runValue);
        box.AddChild(_floorRow);
        box.AddChild(_runRow);
    }

    private void UpdateHud()
    {
        HudConfig config = new(
            TimerConfig.EnableHud,
            TimerConfig.ShowFloorTimer,
            TimerConfig.ShowRunTimer,
            TimerConfig.ShowFloorOnNonCombat,
            TimerConfig.ShowHundredths,
            TimerConfig.HudPosition,
            TimerConfig.HudScale,
            TimerConfig.HudOpacity);

        bool floatingMode = TimerConfig.DisplayMode == TimerDisplayMode.FloatingHud;
        TimerViewState view = TimerService.Instance.GetView();
        bool floorVisible = floatingMode && config.EnableHud && view.IsActive && config.ShowFloor
                            && (config.ShowFloorOnNonCombat
                                || (view.HasFloor && view.FloorCategory != FloorCategory.None));
        bool runVisible = floatingMode && config.EnableHud && view.IsActive && config.ShowRun;
        bool panelVisible = floorVisible || runVisible;

        _panel.Visible = panelVisible;
        if (!panelVisible)
        {
            return;
        }

        _floorRow.Visible = floorVisible;
        _runRow.Visible = runVisible;

        if (floorVisible)
        {
            _floorValue.Text = view.HasFloor
                ? DurationFormatter.FormatDuration(view.FloorMicros, config.ShowHundredths)
                : DurationFormatter.Placeholder(config.ShowHundredths);
        }

        if (runVisible)
        {
            _runValue.Text = DurationFormatter.FormatDuration(view.TotalMicros, config.ShowHundredths);
        }

        Vector2 viewportSize = GetViewport().GetVisibleRect().Size;
        LayoutKey layoutKey = new(
            viewportSize,
            floorVisible,
            runVisible,
            config.Position,
            (int)Math.Round(Math.Clamp(config.Scale, 0.75, 1.75) * 1000),
            (int)Math.Round(Math.Clamp(config.Opacity, 0.3, 1.0) * 1000));

        if (_lastLayoutKey == layoutKey)
        {
            return;
        }

        _lastLayoutKey = layoutKey;
        ApplyLayout(viewportSize, config);
    }

    private void ApplyLayout(Vector2 viewportSize, HudConfig config)
    {
        float scale = (float)Math.Clamp(config.Scale, 0.75, 1.75);
        float opacity = (float)Math.Clamp(config.Opacity, 0.3, 1.0);
        _panel.Scale = new Vector2(scale, scale);
        _panel.Modulate = new Color(1f, 1f, 1f, opacity);

        Vector2 unscaledSize = _panel.GetCombinedMinimumSize();
        float width = Math.Max(BaseWidth, unscaledSize.X);
        float height = unscaledSize.Y;
        _panel.Size = new Vector2(width, height);

        float scaledWidth = width * scale;
        float scaledHeight = height * scale;
        float left = EdgeMargin;
        float centerX = (viewportSize.X - scaledWidth) * 0.5f;
        float right = viewportSize.X - scaledWidth - EdgeMargin;
        float top = TopMargin;
        float bottom = viewportSize.Y - scaledHeight - EdgeMargin;

        Vector2 position = config.Position switch
        {
            HudPosition.TopLeft => new Vector2(left, top),
            HudPosition.TopCenter => new Vector2(centerX, top),
            HudPosition.TopRight => new Vector2(right, top),
            HudPosition.BottomLeft => new Vector2(left, bottom),
            HudPosition.BottomCenter => new Vector2(centerX, bottom),
            HudPosition.BottomRight => new Vector2(right, bottom),
            _ => new Vector2(left, top),
        };

        position.X = Math.Clamp(position.X, 8f, Math.Max(8f, viewportSize.X - scaledWidth - 8f));
        position.Y = Math.Clamp(position.Y, 8f, Math.Max(8f, viewportSize.Y - scaledHeight - 8f));
        _panel.Position = position;
    }

    private static HBoxContainer CreateRow(string captionText, out Label valueLabel)
    {
        HBoxContainer row = new()
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        row.AddThemeConstantOverride("separation", 12);

        Label caption = CreateLabel(captionText, 21, new Color(0.84f, 0.79f, 0.68f, 1f), bold: false);
        caption.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;

        valueLabel = CreateLabel("--:--.--", 25, new Color(1f, 0.96f, 0.80f, 1f), bold: true);
        valueLabel.HorizontalAlignment = HorizontalAlignment.Right;
        valueLabel.CustomMinimumSize = new Vector2(170, 0);

        row.AddChild(caption);
        row.AddChild(valueLabel);
        return row;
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

    private static StyleBoxFlat CreatePanelStyle()
    {
        return new StyleBoxFlat
        {
            BgColor = new Color(0.055f, 0.065f, 0.075f, 0.86f),
            BorderColor = new Color(0.73f, 0.58f, 0.24f, 0.7f),
            BorderWidthLeft = 2,
            BorderWidthTop = 2,
            BorderWidthRight = 2,
            BorderWidthBottom = 2,
            CornerRadiusTopLeft = 8,
            CornerRadiusTopRight = 8,
            CornerRadiusBottomLeft = 8,
            CornerRadiusBottomRight = 8,
            ContentMarginLeft = 16,
            ContentMarginTop = 10,
            ContentMarginRight = 16,
            ContentMarginBottom = 10,
            ShadowColor = new Color(0f, 0f, 0f, 0.35f),
            ShadowSize = 4,
        };
    }
}
