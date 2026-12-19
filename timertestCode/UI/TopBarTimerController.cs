using Godot;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.TopBar;
using timertest.Config;
using timertest.timertestCode.Game;
using timertest.timertestCode.Timing;

namespace timertest.timertestCode.UI;

/// <summary>
/// Replaces the native top bar timer slot while the NativeTopBar display mode is
/// active. In every other mode the native NRunTimer is left completely untouched.
/// </summary>
public partial class TopBarTimerController : Node
{
    public const string NodeName = "FloorTimerTopBarController";
    private const string WidgetName = "FloorTimerTopBarWidget";
    private const float WidgetHeight = 80f;
    private const int CaptionFontSize = 18;
    private const int ValueFontSize = 22;
    private const float CaptionColumnWidth = 46f;
    private const float ValueColumnWidth = 124f;

    private static readonly Color FallbackGold = new(0.937255f, 0.784314f, 0.317647f, 1f);
    private static readonly Color FallbackOutline = new(0.0980392f, 0.160784f, 0.188235f, 1f);
    private static readonly Color FallbackShadow = new(0f, 0f, 0f, 0.5f);

    private static TopBarTimerController? _active;

    private NTopBar _topBar = null!;
    private NRunTimer _nativeTimer = null!;
    private HBoxContainer _widget = null!;
    private Label _floorCaption = null!;
    private Label _floorValue = null!;
    private Label _runCaption = null!;
    private Label _runValue = null!;

    private bool _isTakeoverActive;
    private bool _lastFloorVisible;
    private bool _lastRunVisible;
    private string _lastFloorText = string.Empty;
    private string _lastRunText = string.Empty;

    public static bool IsTakeoverRequested =>
        TimerConfig.EnableHud
        && TimerConfig.DisplayMode == TimerDisplayMode.NativeTopBar
        && (TimerConfig.ShowFloorTimer || TimerConfig.ShowRunTimer);

    public static void EnsureAttached(NRun run)
    {
        NTopBar? topBar = run.GlobalUi?.TopBar;
        if (topBar == null)
        {
            return;
        }

        if (topBar.GetNodeOrNull<TopBarTimerController>(NodeName) != null)
        {
            return;
        }

        TopBarTimerController controller = new() { Name = NodeName };
        topBar.AddChild(controller);
    }

    public static bool IsTakeoverActiveFor(NRunTimer timer)
    {
        TopBarTimerController? active = _active;
        return active != null
               && GodotObject.IsInstanceValid(active)
               && ReferenceEquals(active._nativeTimer, timer)
               && active._isTakeoverActive;
    }

    public override void _Ready()
    {
        _topBar = GetParent<NTopBar>();
        NRunTimer? nativeTimer = _topBar.Timer ?? _topBar.GetNodeOrNull<NRunTimer>("%TimerContainer");
        if (nativeTimer == null)
        {
            MainFile.Logger.Warn("Native top bar timer container not found; NativeTopBar timer mode is unavailable.");
            QueueFree();
            return;
        }

        if (nativeTimer.GetParent() is not HBoxContainer nativeParent)
        {
            MainFile.Logger.Warn("Native top bar timer parent is not an HBoxContainer; NativeTopBar timer mode is unavailable.");
            QueueFree();
            return;
        }

        _nativeTimer = nativeTimer;
        BuildWidget(nativeTimer, nativeParent);
        _active = this;
        UpdateTopBar();
    }

    public override void _Process(double delta)
    {
        try
        {
            UpdateTopBar();
        }
        catch (Exception ex)
        {
            MainFile.Logger.Error($"Top bar floor timer update failed: {ex}");
            SetProcess(false);
            if (ReferenceEquals(_active, this))
            {
                _active = null;
            }
            RestoreNativeTimer();
        }
    }

    public override void _ExitTree()
    {
        if (ReferenceEquals(_active, this))
        {
            _active = null;
        }

        _isTakeoverActive = false;
        if (_widget != null && GodotObject.IsInstanceValid(_widget))
        {
            _widget.QueueFree();
        }
    }

    private void BuildWidget(NRunTimer nativeTimer, HBoxContainer nativeParent)
    {
        _widget = new HBoxContainer
        {
            Name = WidgetName,
            CustomMinimumSize = new Vector2(0f, WidgetHeight),
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Visible = false,
        };
        _widget.AddThemeConstantOverride("separation", 4);

        TextureRect? nativeIcon = nativeTimer.GetNodeOrNull<TextureRect>("TimerIcon");
        TextureRect icon = new()
        {
            Name = "TimerIcon",
            CustomMinimumSize = new Vector2(40f, WidgetHeight),
            MouseFilter = Control.MouseFilterEnum.Ignore,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
        };
        if (nativeIcon?.Texture != null)
        {
            icon.Texture = nativeIcon.Texture;
        }
        _widget.AddChild(icon);

        Label? nativeLabel = nativeTimer.GetNodeOrNull<Label>("TimerLabel");
        GridContainer grid = new()
        {
            Name = "Lines",
            Columns = 2,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
        };
        grid.AddThemeConstantOverride("h_separation", 4);
        grid.AddThemeConstantOverride("v_separation", -4);

        _floorCaption = CreateStyledLabel(nativeLabel, TimerLoc.Get(TimerLoc.Keys.FloorLabel, "Floor"), CaptionFontSize, CaptionColumnWidth, HorizontalAlignment.Left);
        _floorValue = CreateStyledLabel(nativeLabel, "--:--.--", ValueFontSize, ValueColumnWidth, HorizontalAlignment.Right);
        _runCaption = CreateStyledLabel(nativeLabel, TimerLoc.Get(TimerLoc.Keys.RunLabel, "Run"), CaptionFontSize, CaptionColumnWidth, HorizontalAlignment.Left);
        _runValue = CreateStyledLabel(nativeLabel, "--:--.--", ValueFontSize, ValueColumnWidth, HorizontalAlignment.Right);
        _floorCaption.Visible = false;
        _floorValue.Visible = false;
        _runCaption.Visible = false;
        _runValue.Visible = false;

        grid.AddChild(_floorCaption);
        grid.AddChild(_floorValue);
        grid.AddChild(_runCaption);
        grid.AddChild(_runValue);
        _widget.AddChild(grid);

        int nativeIndex = nativeTimer.GetIndex();
        nativeParent.AddChild(_widget);
        nativeParent.MoveChild(_widget, nativeIndex);
    }

    private void UpdateTopBar()
    {
        TimerViewState view = TimerService.Instance.GetView();
        bool takeover = IsTakeoverRequested && view.IsActive;
        if (takeover != _isTakeoverActive)
        {
            _isTakeoverActive = takeover;
            if (takeover)
            {
                _nativeTimer.Visible = false;
            }
            else
            {
                RestoreNativeTimer();
            }
        }

        if (!takeover)
        {
            _widget.Visible = false;
            return;
        }

        _nativeTimer.Visible = false;
        bool floorVisible = view.IsActive
                            && TimerConfig.ShowFloorTimer
                            && (TimerConfig.ShowFloorOnNonCombat
                                || (view.HasFloor && view.FloorCategory != FloorCategory.None));
        bool runVisible = view.IsActive && TimerConfig.ShowRunTimer;
        bool widgetVisible = floorVisible || runVisible;
        _widget.Visible = widgetVisible;
        if (!widgetVisible)
        {
            return;
        }

        if (floorVisible)
        {
            string floorText = view.HasFloor
                ? DurationFormatter.FormatDuration(view.FloorMicros, TimerConfig.ShowHundredths)
                : DurationFormatter.Placeholder(TimerConfig.ShowHundredths);
            if (!_lastFloorVisible || !string.Equals(_lastFloorText, floorText, StringComparison.Ordinal))
            {
                _floorValue.Text = floorText;
                _lastFloorText = floorText;
            }
        }

        if (runVisible)
        {
            string runText = DurationFormatter.FormatDuration(view.TotalMicros, TimerConfig.ShowHundredths);
            if (!_lastRunVisible || !string.Equals(_lastRunText, runText, StringComparison.Ordinal))
            {
                _runValue.Text = runText;
                _lastRunText = runText;
            }
        }

        if (floorVisible != _lastFloorVisible)
        {
            _floorCaption.Visible = floorVisible;
            _floorValue.Visible = floorVisible;
            _lastFloorVisible = floorVisible;
        }

        if (runVisible != _lastRunVisible)
        {
            _runCaption.Visible = runVisible;
            _runValue.Visible = runVisible;
            _lastRunVisible = runVisible;
        }
    }

    private void RestoreNativeTimer()
    {
        _isTakeoverActive = false;
        try
        {
            _nativeTimer.RefreshVisibility();
        }
        catch (Exception ex)
        {
            MainFile.Logger.Error($"Could not restore native top bar timer: {ex}");
        }
    }

    private static Label CreateStyledLabel(
        Label? nativeLabel,
        string text,
        int fontSize,
        float minimumWidth,
        HorizontalAlignment alignment)
    {
        Label label = new()
        {
            Text = text,
            CustomMinimumSize = new Vector2(minimumWidth, 0f),
            HorizontalAlignment = alignment,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };

        Font? font = nativeLabel?.GetThemeFont("font") ?? TimerUiResources.GetFont(bold: true);
        if (font != null)
        {
            label.AddThemeFontOverride("font", font);
        }

        Color fontColor = nativeLabel?.GetThemeColor("font_color") ?? FallbackGold;
        Color shadowColor = nativeLabel?.GetThemeColor("font_shadow_color") ?? FallbackShadow;
        Color outlineColor = nativeLabel?.GetThemeColor("font_outline_color") ?? FallbackOutline;
        int outlineSize = nativeLabel != null
            ? Math.Max(6, (int)Math.Round(nativeLabel.GetThemeConstant("outline_size") * fontSize / 32f))
            : Math.Max(6, (int)Math.Round(12f * fontSize / 32f));

        label.AddThemeFontSizeOverride("font_size", fontSize);
        label.AddThemeColorOverride("font_color", fontColor);
        label.AddThemeColorOverride("font_shadow_color", shadowColor);
        label.AddThemeColorOverride("font_outline_color", outlineColor);
        label.AddThemeConstantOverride("shadow_offset_x", Math.Max(2, (int)Math.Round(fontSize * 5f / 32f)));
        label.AddThemeConstantOverride("shadow_offset_y", Math.Max(2, (int)Math.Round(fontSize * 4f / 32f)));
        label.AddThemeConstantOverride("outline_size", outlineSize);
        label.AddThemeConstantOverride("shadow_outline_size", 0);
        return label;
    }
}
