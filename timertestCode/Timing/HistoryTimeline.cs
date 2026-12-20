namespace timertest.timertestCode.Timing;

[Flags]
public enum FloorCategoryFilter
{
    None = 0,
    Normal = 1 << 0,
    Elite = 1 << 1,
    Boss = 1 << 2,
    Other = 1 << 3,
    All = Normal | Elite | Boss | Other,
}

public static class FloorCategoryFilterExtensions
{
    public static FloorCategoryFilter Bit(FloorCategory category)
    {
        return category switch
        {
            FloorCategory.Normal => FloorCategoryFilter.Normal,
            FloorCategory.Elite => FloorCategoryFilter.Elite,
            FloorCategory.Boss => FloorCategoryFilter.Boss,
            _ => FloorCategoryFilter.Other,
        };
    }

    public static bool Includes(this FloorCategoryFilter filter, FloorCategory category)
    {
        return (filter & Bit(category)) != 0;
    }
}

public readonly record struct HistoryFloorPoint(int FloorOrdinal, FloorCategory Category, long DurationMicros);

public readonly record struct HistoryCumulativePoint(int FloorOrdinal, long CumulativeMicros);

public readonly record struct HistoryFloorSeries(
    IReadOnlyList<HistoryFloorPoint> Points,
    long TotalMicros,
    double AverageMicros)
{
    public int Count => Points.Count;
}

public sealed class HistoryActTimeline
{
    public HistoryActTimeline(
        int actIndex,
        bool hasDeclaredRange,
        int startOrdinal,
        int endOrdinal,
        int declaredFloorCount,
        IReadOnlyList<HistoryFloorPoint> points,
        long totalRecordedMicros)
    {
        ActIndex = actIndex;
        HasDeclaredRange = hasDeclaredRange;
        StartOrdinal = startOrdinal;
        EndOrdinal = endOrdinal;
        DeclaredFloorCount = declaredFloorCount;
        Points = points;
        TotalRecordedMicros = totalRecordedMicros;
    }

    public int ActIndex { get; }

    public bool HasDeclaredRange { get; }

    public int StartOrdinal { get; }

    public int EndOrdinal { get; }

    public int DeclaredFloorCount { get; }

    public IReadOnlyList<HistoryFloorPoint> Points { get; }

    public int RecordedFloorCount => Points.Count;

    public long TotalRecordedMicros { get; }

    public bool IsComplete => !HasDeclaredRange || Points.Count >= DeclaredFloorCount;

    public bool IsPartial => HasDeclaredRange && Points.Count < DeclaredFloorCount;

    public bool HasPoints => Points.Count > 0;

    public HistoryFloorSeries Filter(FloorCategoryFilter filter)
    {
        List<HistoryFloorPoint> filtered = new(Points.Count);
        long total = 0;
        foreach (HistoryFloorPoint point in Points)
        {
            if (!filter.Includes(point.Category))
            {
                continue;
            }

            filtered.Add(point);
            total = HistoryTimeline.SaturatingAdd(total, point.DurationMicros);
        }

        double average = filtered.Count > 0 ? total / (double)filtered.Count : 0d;
        return new HistoryFloorSeries(filtered, total, average);
    }
}

/// <summary>
/// Pure, view-independent timeline for a run history record. Act boundaries come from
/// the native run history (cumulative floor counts); the record only stores floor times.
/// </summary>
public sealed class HistoryTimeline
{
    private const long UnattributedGapThresholdMicros = 5_000_000L;

    private HistoryTimeline(
        IReadOnlyList<HistoryActTimeline> acts,
        IReadOnlyList<HistoryFloorPoint> allPoints,
        IReadOnlyList<HistoryCumulativePoint> cumulativePoints,
        int declaredFloorCount,
        long totalRecordedMicros,
        long reportedTotalMicros)
    {
        Acts = acts;
        AllPoints = allPoints;
        CumulativePoints = cumulativePoints;
        DeclaredFloorCount = declaredFloorCount;
        TotalRecordedMicros = totalRecordedMicros;
        ReportedTotalMicros = reportedTotalMicros;
        IsPartial = acts.Any(act => act.IsPartial);
    }

    public static HistoryTimeline Empty { get; } = new(
        Array.Empty<HistoryActTimeline>(),
        Array.Empty<HistoryFloorPoint>(),
        Array.Empty<HistoryCumulativePoint>(),
        0,
        0,
        0);

    public IReadOnlyList<HistoryActTimeline> Acts { get; }

    public IReadOnlyList<HistoryFloorPoint> AllPoints { get; }

    public IReadOnlyList<HistoryCumulativePoint> CumulativePoints { get; }

    public int DeclaredFloorCount { get; }

    public int RecordedFloorCount => AllPoints.Count;

    public long TotalRecordedMicros { get; }

    public long ReportedTotalMicros { get; }

    public bool HasRecordedFloors => AllPoints.Count > 0;

    public bool HasDeclaredFloorCounts => DeclaredFloorCount > 0;

    public bool IsPartial { get; }

    public bool HasUnattributedTotalGap =>
        ReportedTotalMicros - TotalRecordedMicros > UnattributedGapThresholdMicros;

    public static HistoryTimeline Build(RunTimingRecord? record, IReadOnlyList<int>? actFloorCounts)
    {
        if (record == null)
        {
            return Empty;
        }

        Dictionary<int, FloorRecord> uniqueFloors = new();
        if (record.Floors != null)
        {
            foreach (FloorRecord floor in record.Floors)
            {
                if (!IsValidFloor(floor))
                {
                    continue;
                }

                uniqueFloors.TryAdd(floor.FloorOrdinal, floor);
            }
        }

        List<FloorRecord> sortedFloors = uniqueFloors.Values
            .OrderBy(floor => floor.FloorOrdinal)
            .ToList();
        List<HistoryFloorPoint> allPoints = new(sortedFloors.Count);
        List<HistoryCumulativePoint> cumulativePoints = new(sortedFloors.Count);
        long cumulative = 0;
        foreach (FloorRecord floor in sortedFloors)
        {
            HistoryFloorPoint point = new(floor.FloorOrdinal, floor.Category, Math.Max(0, floor.DurationMicros));
            allPoints.Add(point);
            cumulative = SaturatingAdd(cumulative, point.DurationMicros);
            cumulativePoints.Add(new HistoryCumulativePoint(point.FloorOrdinal, cumulative));
        }

        List<(int ActIndex, int StartOrdinal, int EndOrdinal)> ranges = new();
        int declaredCount = 0;
        if (actFloorCounts != null)
        {
            int nextOrdinal = 1;
            for (int actIndex = 0; actIndex < actFloorCounts.Count; actIndex++)
            {
                int count = Math.Max(0, actFloorCounts[actIndex]);
                if (count <= 0)
                {
                    continue;
                }

                int start = nextOrdinal;
                int end = start + count - 1;
                ranges.Add((actIndex, start, end));
                declaredCount = (int)Math.Min(int.MaxValue, (long)declaredCount + count);
                nextOrdinal = end + 1;
            }
        }

        List<HistoryActTimeline> acts = new();
        if (ranges.Count == 0)
        {
            if (allPoints.Count > 0)
            {
                acts.Add(new HistoryActTimeline(
                    actIndex: 0,
                    hasDeclaredRange: false,
                    startOrdinal: 0,
                    endOrdinal: 0,
                    declaredFloorCount: 0,
                    points: allPoints,
                    totalRecordedMicros: cumulative));
            }
        }
        else
        {
            foreach ((int actIndex, int startOrdinal, int endOrdinal) in ranges)
            {
                List<HistoryFloorPoint> points = new();
                long total = 0;
                foreach (HistoryFloorPoint point in allPoints)
                {
                    if (point.FloorOrdinal < startOrdinal || point.FloorOrdinal > endOrdinal)
                    {
                        continue;
                    }

                    points.Add(point);
                    total = SaturatingAdd(total, point.DurationMicros);
                }

                acts.Add(new HistoryActTimeline(
                    actIndex,
                    hasDeclaredRange: true,
                    startOrdinal,
                    endOrdinal,
                    declaredFloorCount: endOrdinal - startOrdinal + 1,
                    points,
                    total));
            }

            int declaredEnd = ranges[^1].EndOrdinal;
            List<HistoryFloorPoint> overflowPoints = allPoints
                .Where(point => point.FloorOrdinal > declaredEnd)
                .ToList();
            if (overflowPoints.Count > 0)
            {
                long overflowTotal = 0;
                foreach (HistoryFloorPoint point in overflowPoints)
                {
                    overflowTotal = SaturatingAdd(overflowTotal, point.DurationMicros);
                }

                acts.Add(new HistoryActTimeline(
                    actIndex: -1,
                    hasDeclaredRange: false,
                    startOrdinal: 0,
                    endOrdinal: 0,
                    declaredFloorCount: 0,
                    overflowPoints,
                    overflowTotal));
            }
        }

        return new HistoryTimeline(
            acts,
            allPoints,
            cumulativePoints,
            declaredCount,
            cumulative,
            Math.Max(0, record.TotalMicros));
    }

    public static long SaturatingAdd(long left, long right)
    {
        if (right <= 0)
        {
            return left;
        }

        return left > long.MaxValue - right ? long.MaxValue : left + right;
    }

    private static bool IsValidFloor(FloorRecord? floor)
    {
        return floor != null
               && floor.FloorOrdinal > 0
               && Enum.IsDefined(floor.Category)
               && floor.DurationMicros >= 0;
    }
}
