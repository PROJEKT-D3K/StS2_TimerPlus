using BaseLib.Config;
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
        double Opacity,
        double CustomX,
        double CustomY);

    private readonly record struct LayoutKey(
        Vector2 ViewportSize,
        bool FloorVisible,
        bool RunVisible,
        HudPosition Position,
        int ScaleKey,
        int OpacityKey,
        int CustomXKey,
        int CustomYKey);

    private PanelContainer _panel = null!;
    private HBoxContainer _floorRow = null!;
    private HBoxContainer _runRow = null!;
    private Label _floorValue = null!;
    private Label _runValue = null!;
    private LayoutKey? _lastLayoutKey;

    private HudDragMode _dragMode = HudDragMode.None;
    private Vector2 _dragStartMouse;
    private Vector2 _dragStartPosition;
    private float _dragStartScale = 1f;
    private float _dragLogicalWidth = BaseWidth;
    private float _dragLogicalHeight;
    private bool _dragMoved;
    private Control.CursorShape _cursorShape = Control.CursorShape.Arrow;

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
            if (_dragMode != HudDragMode.None && !Input.IsMouseButtonPressed(MouseButton.Left))
            {
                FinishDrag(persist: _dragMoved);
                RefreshCursorFromMouse();
            }
            UpdateHud();
        }
        catch (Exception ex)
        {
            _dragMode = HudDragMode.None;
            _dragMoved = false;
            MainFile.Logger.Error($"Floor timer HUD update failed: {ex}");
            SetProcess(false);
        }
    }

    public override void _ExitTree()
    {
        if (_dragMode != HudDragMode.None)
        {
            FinishDrag(persist: _dragMoved);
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
        _panel.GuiInput += OnPanelGuiInput;
        _panel.MouseExited += OnPanelMouseExited;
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
            TimerConfig.HudOpacity,
            TimerConfig.HudCustomX,
            TimerConfig.HudCustomY);

        bool floatingMode = TimerConfig.DisplayMode == TimerDisplayMode.FloatingHud;
        TimerViewState view = TimerService.Instance.GetView();
        bool floorVisible = floatingMode && config.EnableHud && view.IsActive && config.ShowFloor
                            && (config.ShowFloorOnNonCombat
                                || (view.HasFloor && view.FloorCategory != FloorCategory.None));
        bool runVisible = floatingMode && config.EnableHud && view.IsActive && config.ShowRun;
        bool panelVisible = floorVisible || runVisible;

        if (!panelVisible)
        {
            FinishDrag(persist: _dragMoved);
            _panel.Visible = false;
            _panel.MouseFilter = Control.MouseFilterEnum.Ignore;
            SetCursorShape(Control.CursorShape.Arrow);
            return;
        }

        _panel.Visible = true;
        _panel.MouseFilter = Control.MouseFilterEnum.Stop;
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
            (int)Math.Round(HudLayoutMath.ClampScale((float)config.Scale) * 1000),
            (int)Math.Round(Math.Clamp(config.Opacity, 0.3, 1.0) * 1000),
            (int)Math.Round(Math.Clamp(config.CustomX, 0.0, 1.0) * 10000),
            (int)Math.Round(Math.Clamp(config.CustomY, 0.0, 1.0) * 10000));

        if (_lastLayoutKey == layoutKey)
        {
            return;
        }

        _lastLayoutKey = layoutKey;
        ApplyLayout(viewportSize, config);
    }

    private void ApplyLayout(Vector2 viewportSize, HudConfig config)
    {
        float scale = HudLayoutMath.ClampScale((float)config.Scale);
        float opacity = (float)Math.Clamp(config.Opacity, 0.3, 1.0);
        _panel.Scale = new Vector2(scale, scale);
        _panel.Modulate = new Color(1f, 1f, 1f, opacity);

        Vector2 unscaledSize = _panel.GetCombinedMinimumSize();
        float width = Math.Max(BaseWidth, unscaledSize.X);
        float height = unscaledSize.Y;
        _panel.Size = new Vector2(width, height);

        float scaledWidth = width * scale;
        float scaledHeight = height * scale;
        HudPoint position;
        if (config.Position == HudPosition.Custom)
        {
            position = HudLayoutMath.Denormalize(
                (float)config.CustomX,
                (float)config.CustomY,
                viewportSize.X,
                viewportSize.Y,
                scaledWidth,
                scaledHeight);
        }
        else
        {
            float left = EdgeMargin;
            float centerX = (viewportSize.X - scaledWidth) * 0.5f;
            float right = viewportSize.X - scaledWidth - EdgeMargin;
            float top = TopMargin;
            float bottom = viewportSize.Y - scaledHeight - EdgeMargin;
            Vector2 preset = config.Position switch
            {
                HudPosition.TopLeft => new Vector2(left, top),
                HudPosition.TopCenter => new Vector2(centerX, top),
                HudPosition.TopRight => new Vector2(right, top),
                HudPosition.BottomLeft => new Vector2(left, bottom),
                HudPosition.BottomCenter => new Vector2(centerX, bottom),
                HudPosition.BottomRight => new Vector2(right, bottom),
                _ => new Vector2(left, top),
            };
            position = HudLayoutMath.ClampPosition(
                preset.X,
                preset.Y,
                viewportSize.X,
                viewportSize.Y,
                scaledWidth,
                scaledHeight);
        }

        _panel.Position = new Vector2(position.X, position.Y);
    }

    private void OnPanelGuiInput(InputEvent @event)
    {
        try
        {
            if (@event is InputEventMouseButton button && button.ButtonIndex == MouseButton.Left)
            {
                if (button.Pressed)
                {
                    BeginDrag(_panel.GetLocalMousePosition());
                }
                else if (_dragMode != HudDragMode.None)
                {
                    FinishDrag(persist: _dragMoved);
                    RefreshCursorFromMouse();
                }

                _panel.AcceptEvent();
                return;
            }

            if (@event is InputEventMouseMotion)
            {
                if (_dragMode != HudDragMode.None)
                {
                    if (Input.IsMouseButtonPressed(MouseButton.Left))
                    {
                        ContinueDrag();
                        _panel.AcceptEvent();
                        return;
                    }

                    FinishDrag(persist: _dragMoved);
                }

                UpdateHoverCursor(_panel.GetLocalMousePosition());
            }
        }
        catch (Exception ex)
        {
            _dragMode = HudDragMode.None;
            _dragMoved = false;
            SetCursorShape(Control.CursorShape.Arrow);
            MainFile.Logger.Error($"Floor timer HUD pointer handling failed: {ex}");
        }
    }

    private void OnPanelMouseExited()
    {
        if (_dragMode == HudDragMode.None)
        {
            SetCursorShape(Control.CursorShape.Arrow);
        }
    }

    private void BeginDrag(Vector2 localPosition)
    {
        float scale = HudLayoutMath.ClampScale((float)TimerConfig.HudScale);
        Vector2 size = _panel.Size;
        float hitThickness = HudLayoutMath.ResizeHitSize / scale;
        HudDragMode mode = HudLayoutMath.HitTest(localPosition.X, localPosition.Y, size.X, size.Y, hitThickness);
        if (mode == HudDragMode.None)
        {
            return;
        }

        _dragMode = mode;
        _dragMoved = false;
        _dragStartMouse = GetViewport().GetMousePosition();
        _dragStartPosition = _panel.Position;
        _dragStartScale = scale;
        _dragLogicalWidth = Math.Max(1f, size.X);
        _dragLogicalHeight = Math.Max(1f, size.Y);
        SetCursorShape(CursorShapeFor(mode));
    }

    private void ContinueDrag()
    {
        Vector2 mouse = GetViewport().GetMousePosition();
        Vector2 delta = mouse - _dragStartMouse;
        if (!_dragMoved && delta.LengthSquared() < 0.01f)
        {
            return;
        }

        _dragMoved = true;
        Vector2 viewport = GetViewport().GetVisibleRect().Size;
        if (_dragMode == HudDragMode.Move)
        {
            HudPoint position = HudLayoutMath.Move(
                _dragStartPosition.X,
                _dragStartPosition.Y,
                delta.X,
                delta.Y,
                viewport.X,
                viewport.Y,
                _dragLogicalWidth * _dragStartScale,
                _dragLogicalHeight * _dragStartScale);
            ApplyCustomLayout(position.X, position.Y, _dragStartScale);
            return;
        }

        HudResizeResult result = HudLayoutMath.Resize(
            _dragMode,
            _dragStartScale,
            _dragStartPosition.X,
            _dragStartPosition.Y,
            _dragLogicalWidth,
            _dragLogicalHeight,
            delta.X,
            delta.Y,
            viewport.X,
            viewport.Y);
        ApplyCustomLayout(result.X, result.Y, result.Scale);
    }

    private void ApplyCustomLayout(float x, float y, float scale)
    {
        Vector2 viewport = GetViewport().GetVisibleRect().Size;
        HudPoint normalized = HudLayoutMath.Normalize(
            x,
            y,
            viewport.X,
            viewport.Y,
            _dragLogicalWidth * scale,
            _dragLogicalHeight * scale);

        TimerConfig.HudPosition = HudPosition.Custom;
        TimerConfig.HudScale = scale;
        TimerConfig.HudCustomX = normalized.X;
        TimerConfig.HudCustomY = normalized.Y;

        _lastLayoutKey = null;
        UpdateHud();
    }

    private void FinishDrag(bool persist)
    {
        if (_dragMode == HudDragMode.None)
        {
            return;
        }

        bool moved = _dragMoved;
        _dragMode = HudDragMode.None;
        _dragMoved = false;
        if (persist && moved)
        {
            PersistHudConfig();
        }
    }

    private static void PersistHudConfig()
    {
        try
        {
            ModConfigRegistry.Get<TimerConfig>()?.SaveDebounced(500);
        }
        catch (Exception ex)
        {
            MainFile.Logger.Warn($"Could not save floating timer HUD layout: {ex.Message}");
        }
    }

    private void RefreshCursorFromMouse()
    {
        if (!_panel.Visible)
        {
            SetCursorShape(Control.CursorShape.Arrow);
            return;
        }

        Vector2 local = _panel.GetLocalMousePosition();
        Vector2 size = _panel.Size;
        if (local.X >= 0f && local.Y >= 0f && local.X <= size.X && local.Y <= size.Y)
        {
            UpdateHoverCursor(local);
        }
        else
        {
            SetCursorShape(Control.CursorShape.Arrow);
        }
    }

    private void UpdateHoverCursor(Vector2 localPosition)
    {
        if (_dragMode != HudDragMode.None)
        {
            return;
        }

        float scale = HudLayoutMath.ClampScale((float)TimerConfig.HudScale);
        Vector2 size = _panel.Size;
        HudDragMode mode = HudLayoutMath.HitTest(
            localPosition.X,
            localPosition.Y,
            size.X,
            size.Y,
            HudLayoutMath.ResizeHitSize / scale);
        SetCursorShape(CursorShapeFor(mode));
    }

    private static Control.CursorShape CursorShapeFor(HudDragMode mode)
    {
        return mode switch
        {
            HudDragMode.ResizeLeft or HudDragMode.ResizeRight => Control.CursorShape.Hsize,
            HudDragMode.ResizeTop or HudDragMode.ResizeBottom => Control.CursorShape.Vsize,
            HudDragMode.ResizeTopLeft or HudDragMode.ResizeBottomRight => Control.CursorShape.Fdiagsize,
            HudDragMode.ResizeTopRight or HudDragMode.ResizeBottomLeft => Control.CursorShape.Bdiagsize,
            HudDragMode.Move => Control.CursorShape.Drag,
            _ => Control.CursorShape.Arrow,
        };
    }

    private void SetCursorShape(Control.CursorShape shape)
    {
        if (_cursorShape == shape)
        {
            return;
        }

        _cursorShape = shape;
        _panel.MouseDefaultCursorShape = shape;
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
