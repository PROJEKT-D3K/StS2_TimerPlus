using BaseLib.Config;

namespace timertest.Config;

public enum HudPosition
{
    TopLeft,
    TopCenter,
    TopRight,
    BottomLeft,
    BottomCenter,
    BottomRight,
    Custom,
}

public enum TimerDisplayMode
{
    FloatingHud,
    NativeTopBar,
}

public class TimerConfig : SimpleModConfig
{
    [ConfigSection("Hud")]
    public static bool EnableHud { get; set; } = true;

    public static TimerDisplayMode DisplayMode { get; set; } = TimerDisplayMode.FloatingHud;

    public static bool ShowFloorTimer { get; set; } = true;

    public static bool ShowRunTimer { get; set; } = true;

    public static bool ShowFloorOnNonCombat { get; set; } = true;

    public static bool ShowHundredths { get; set; } = true;

    public static HudPosition HudPosition { get; set; } = HudPosition.TopLeft;

    [ConfigSlider(0.75, 1.75, 0.05, Format = "{0:0.00}")]
    public static double HudScale { get; set; } = 1.0;

    [ConfigHideInUI]
    public static double HudCustomX { get; set; } = 0.0;

    [ConfigHideInUI]
    public static double HudCustomY { get; set; } = 0.0;

    [ConfigSlider(0.3, 1.0, 0.05, Format = "{0:0.00}")]
    public static double HudOpacity { get; set; } = 0.9;

    [ConfigSection("History")]
    public static bool HistoryEnabled { get; set; } = true;

    public static bool HistoryShowHundredths { get; set; } = true;

    public static bool HistoryShowFloorTimeOnHover { get; set; } = true;

    public static bool HistoryShowNormal { get; set; } = true;

    public static bool HistoryShowElite { get; set; } = true;

    public static bool HistoryShowBoss { get; set; } = true;
}
