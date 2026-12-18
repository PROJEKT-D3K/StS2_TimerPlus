namespace timertest.timertestCode.Timing;

/// <summary>
/// Read-only lookup from a floor ordinal to its recorded duration.
/// Invalid entries are ignored and the first valid record for an ordinal wins.
/// </summary>
public sealed class FloorTimingIndex
{
    private readonly Dictionary<int, long> _durations;

    private FloorTimingIndex(Dictionary<int, long> durations)
    {
        _durations = durations;
    }

    public int Count => _durations.Count;

    public static FloorTimingIndex Build(IEnumerable<FloorRecord>? floors)
    {
        Dictionary<int, long> durations = new();
        if (floors == null)
        {
            return new FloorTimingIndex(durations);
        }

        foreach (FloorRecord floor in floors)
        {
            if (floor == null
                || floor.FloorOrdinal <= 0
                || !Enum.IsDefined(floor.Category)
                || floor.DurationMicros < 0)
            {
                continue;
            }

            durations.TryAdd(floor.FloorOrdinal, floor.DurationMicros);
        }

        return new FloorTimingIndex(durations);
    }

    public bool TryGetDurationMicros(int floorOrdinal, out long durationMicros)
    {
        return _durations.TryGetValue(floorOrdinal, out durationMicros);
    }
}
