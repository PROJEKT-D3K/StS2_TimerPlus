using System.Globalization;
using Godot;
using timertest.timertestCode.Timing;

namespace timertest.timertestCode.UI;

public partial class TimingLineChart : Control
{
    public enum ChartMode
    {
        FloorDurations,
        Cumulative,
    }

    private const float AxisFontSize = 14f;
    private const float PlotLeft = 78f;
    private const float PlotRight = 20f;
    private const float PlotTop = 14f;
    private const float PlotBottom = 32f;

    private static readonly Color LineColor = new(0.96f, 0.84f, 0.55f, 1f);
    private static readonly Color AverageColor = new(0.58f, 0.90f, 0.82f, 0.95f);
    private static readonly Color GridColor = new(0.84f, 0.79f, 0.68f, 0.14f);
    private static readonly Color AxisColor = new(0.84f, 0.79f, 0.68f, 0.4f);
    private static readonly Color AxisTextColor = new(0.84f, 0.80f, 0.72f, 0.9f);
    private static readonly Color MarkerOutlineColor = new(0.04f, 0.05f, 0.06f, 0.95f);

    private ChartMode _mode = ChartMode.FloorDurations;
    private IReadOnlyList<HistoryFloorPoint> _floorPoints = Array.Empty<HistoryFloorPoint>();
    private IReadOnlyList<HistoryCumulativePoint> _cumulativePoints = Array.Empty<HistoryCumulativePoint>();
    private double? _averageMicros;
    private int _domainStart;
    private int _domainEnd;
    private Font? _font;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        FocusMode = FocusModeEnum.None;
        Resized += QueueRedraw;
        _font ??= TimerUiResources.GetFont(false) ?? GetThemeDefaultFont();
    }

    public void ConfigureFloorSeries(
        IReadOnlyList<HistoryFloorPoint> points,
        double? averageMicros,
        int domainStart,
        int domainEnd)
    {
        _mode = ChartMode.FloorDurations;
        _floorPoints = points;
        _cumulativePoints = Array.Empty<HistoryCumulativePoint>();
        _averageMicros = averageMicros;
        _domainStart = domainStart;
        _domainEnd = domainEnd;
        QueueRedraw();
    }

    public void ConfigureCumulativeSeries(IReadOnlyList<HistoryCumulativePoint> points)
    {
        _mode = ChartMode.Cumulative;
        _floorPoints = Array.Empty<HistoryFloorPoint>();
        _cumulativePoints = points;
        _averageMicros = null;
        _domainStart = points.Count > 0 ? points[0].FloorOrdinal : 1;
        _domainEnd = points.Count > 0 ? points[^1].FloorOrdinal : 2;
        QueueRedraw();
    }

    public static Color ColorForCategory(FloorCategory category)
    {
        return category switch
        {
            FloorCategory.Normal => new Color(0.42f, 0.72f, 1f, 1f),
            FloorCategory.Elite => new Color(1f, 0.70f, 0.32f, 1f),
            FloorCategory.Boss => new Color(1f, 0.42f, 0.48f, 1f),
            _ => new Color(0.68f, 0.76f, 0.73f, 1f),
        };
    }

    public override void _Draw()
    {
        if (_mode == ChartMode.FloorDurations)
        {
            DrawFloorDurations();
        }
        else
        {
            DrawCumulative();
        }
    }

    private void DrawFloorDurations()
    {
        if (_floorPoints.Count == 0 || Size.X < PlotLeft + PlotRight + 24f || Size.Y < PlotTop + PlotBottom + 24f)
        {
            return;
        }

        double maxValue = 0d;
        foreach (HistoryFloorPoint point in _floorPoints)
        {
            maxValue = Math.Max(maxValue, point.DurationMicros);
        }
        if (_averageMicros.HasValue)
        {
            maxValue = Math.Max(maxValue, _averageMicros.Value);
        }

        (int start, int end) = ResolveDomain(_domainStart, _domainEnd, _floorPoints[0].FloorOrdinal, _floorPoints[^1].FloorOrdinal);
        (double maxSeconds, double stepSeconds) = NiceScale(Math.Max(0.001d, maxValue / 1_000_000d), 4);
        Rect2 plot = BuildPlotRect();
        Font font = ResolveFont();
        DrawAxesAndGrid(plot, font, maxSeconds, stepSeconds);

        foreach (int ordinal in PickLabelOrdinals(_floorPoints.Select(point => point.FloorOrdinal), 6))
        {
            DrawXAxisLabel(plot, font, ordinal, start, end);
        }

        Vector2[] screenPoints = new Vector2[_floorPoints.Count];
        for (int i = 0; i < _floorPoints.Count; i++)
        {
            HistoryFloorPoint point = _floorPoints[i];
            screenPoints[i] = new Vector2(
                MapX(point.FloorOrdinal, start, end, plot),
                MapY(point.DurationMicros, maxSeconds, plot));
        }

        if (_averageMicros.HasValue)
        {
            float averageY = MapY(_averageMicros.Value, maxSeconds, plot);
            DrawDashedLine(
                new Vector2(plot.Position.X, averageY),
                new Vector2(plot.End.X, averageY),
                AverageColor,
                width: 2f,
                dash: 9f,
                aligned: true,
                antialiased: true);
        }

        if (screenPoints.Length > 1)
        {
            for (int i = 1; i < screenPoints.Length; i++)
            {
                DrawLine(screenPoints[i - 1], screenPoints[i], LineColor, 2.2f, antialiased: true);
            }
        }

        float radius = _floorPoints.Count > 40 ? 3.4f : 4.4f;
        for (int i = 0; i < screenPoints.Length; i++)
        {
            DrawCircle(screenPoints[i], radius + 1.3f, MarkerOutlineColor);
            DrawCircle(screenPoints[i], radius, ColorForCategory(_floorPoints[i].Category));
        }
    }

    private void DrawCumulative()
    {
        if (_cumulativePoints.Count == 0 || Size.X < PlotLeft + PlotRight + 24f || Size.Y < PlotTop + PlotBottom + 24f)
        {
            return;
        }

        double maxValue = Math.Max(0d, _cumulativePoints[^1].CumulativeMicros);
        int start = _domainStart;
        int end = _domainEnd;
        (start, end) = ResolveDomain(start, end, _cumulativePoints[0].FloorOrdinal, _cumulativePoints[^1].FloorOrdinal);
        (double maxSeconds, double stepSeconds) = NiceScale(Math.Max(0.001d, maxValue / 1_000_000d), 4);
        Rect2 plot = BuildPlotRect();
        Font font = ResolveFont();
        DrawAxesAndGrid(plot, font, maxSeconds, stepSeconds);

        foreach (int ordinal in PickLabelOrdinals(_cumulativePoints.Select(point => point.FloorOrdinal), 6))
        {
            DrawXAxisLabel(plot, font, ordinal, start, end);
        }

        Vector2[] screenPoints = new Vector2[_cumulativePoints.Count];
        for (int i = 0; i < _cumulativePoints.Count; i++)
        {
            HistoryCumulativePoint point = _cumulativePoints[i];
            screenPoints[i] = new Vector2(
                MapX(point.FloorOrdinal, start, end, plot),
                MapY(point.CumulativeMicros, maxSeconds, plot));
        }

        if (screenPoints.Length > 1)
        {
            for (int i = 1; i < screenPoints.Length; i++)
            {
                DrawLine(screenPoints[i - 1], screenPoints[i], LineColor, 2.2f, antialiased: true);
            }
        }

        float radius = _cumulativePoints.Count > 40 ? 3f : 3.8f;
        foreach (Vector2 screenPoint in screenPoints)
        {
            DrawCircle(screenPoint, radius + 1.2f, MarkerOutlineColor);
            DrawCircle(screenPoint, radius, LineColor);
        }
    }

    private void DrawAxesAndGrid(Rect2 plot, Font font, double maxSeconds, double stepSeconds)
    {
        int tickCount = Math.Max(1, (int)Math.Round(maxSeconds / stepSeconds));
        for (int tick = 0; tick <= tickCount; tick++)
        {
            double seconds = tick * stepSeconds;
            float y = plot.End.Y - (float)(seconds / maxSeconds) * plot.Size.Y;
            DrawLine(new Vector2(plot.Position.X, y), new Vector2(plot.End.X, y), GridColor, 1f);

            string label = DurationFormatter.FormatDuration(
                (long)Math.Round(seconds * 1_000_000d),
                showHundredths: false);
            Vector2 labelSize = font.GetStringSize(label, HorizontalAlignment.Left, -1f, (int)AxisFontSize);
            DrawString(
                font,
                new Vector2(plot.Position.X - 10f - labelSize.X, y + AxisFontSize * 0.34f),
                label,
                HorizontalAlignment.Left,
                -1f,
                (int)AxisFontSize,
                AxisTextColor);
        }

        DrawLine(new Vector2(plot.Position.X, plot.Position.Y), new Vector2(plot.Position.X, plot.End.Y), AxisColor, 1.4f);
        DrawLine(new Vector2(plot.Position.X, plot.End.Y), new Vector2(plot.End.X, plot.End.Y), AxisColor, 1.4f);
    }

    private void DrawXAxisLabel(Rect2 plot, Font font, int ordinal, int domainStart, int domainEnd)
    {
        float x = MapX(ordinal, domainStart, domainEnd, plot);
        DrawLine(
            new Vector2(x, plot.End.Y),
            new Vector2(x, plot.End.Y + 4f),
            AxisColor,
            1.2f);
        string label = ordinal.ToString(CultureInfo.InvariantCulture);
        Vector2 labelSize = font.GetStringSize(label, HorizontalAlignment.Left, -1f, (int)AxisFontSize);
        DrawString(
            font,
            new Vector2(x - labelSize.X * 0.5f, plot.End.Y + AxisFontSize + 10f),
            label,
            HorizontalAlignment.Left,
            -1f,
            (int)AxisFontSize,
            AxisTextColor);
    }

    private Rect2 BuildPlotRect()
    {
        return new Rect2(
            PlotLeft,
            PlotTop,
            Math.Max(10f, Size.X - PlotLeft - PlotRight),
            Math.Max(10f, Size.Y - PlotTop - PlotBottom));
    }

    private Font ResolveFont()
    {
        return _font ??= TimerUiResources.GetFont(false) ?? GetThemeDefaultFont();
    }

    private static float MapX(int ordinal, int domainStart, int domainEnd, Rect2 plot)
    {
        int span = Math.Max(1, domainEnd - domainStart);
        float normalized = Math.Clamp((ordinal - domainStart) / (float)span, 0f, 1f);
        return plot.Position.X + normalized * plot.Size.X;
    }

    private static float MapY(double micros, double maxSeconds, Rect2 plot)
    {
        double normalized = Math.Clamp(micros / 1_000_000d / maxSeconds, 0d, 1d);
        return plot.End.Y - (float)normalized * plot.Size.Y;
    }

    private static (int Start, int End) ResolveDomain(int domainStart, int domainEnd, int firstOrdinal, int lastOrdinal)
    {
        int start = domainStart;
        int end = domainEnd;
        if (start <= 0 || end <= 0 || end < start)
        {
            start = firstOrdinal;
            end = lastOrdinal;
        }

        if (end <= start)
        {
            start--;
            end++;
        }

        return (start, end);
    }

    private static IEnumerable<int> PickLabelOrdinals(IEnumerable<int> ordinals, int maxLabels)
    {
        List<int> unique = ordinals.Distinct().OrderBy(value => value).ToList();
        if (unique.Count <= maxLabels)
        {
            return unique;
        }

        List<int> picked = new(maxLabels);
        for (int i = 0; i < maxLabels; i++)
        {
            int index = (int)Math.Round(i * (unique.Count - 1) / (double)(maxLabels - 1));
            int value = unique[index];
            if (picked.Count == 0 || picked[^1] != value)
            {
                picked.Add(value);
            }
        }

        return picked;
    }

    private static (double MaxSeconds, double StepSeconds) NiceScale(double maxValue, int targetTicks)
    {
        double safeMax = Math.Max(0.001d, maxValue);
        double rawStep = safeMax / Math.Max(1, targetTicks);
        double magnitude = Math.Pow(10d, Math.Floor(Math.Log10(rawStep)));
        double normalized = rawStep / magnitude;
        double niceNormalized = normalized <= 1d ? 1d : normalized <= 2d ? 2d : normalized <= 5d ? 5d : 10d;
        double step = niceNormalized * magnitude;
        double max = Math.Ceiling(safeMax / step - 1e-9d) * step;
        return (max, step);
    }
}
