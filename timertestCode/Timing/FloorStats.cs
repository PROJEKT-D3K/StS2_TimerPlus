namespace timertest.timertestCode.Timing;

public readonly record struct FloorStats(int Count, long MinMicros, long MaxMicros, long TotalMicros)
{
    public bool HasSamples => Count > 0;

    public double AverageMicros => Count > 0 ? TotalMicros / (double)Count : 0d;

    public static FloorStats Compute(IEnumerable<FloorRecord> floors, FloorCategory category)
    {
        int count = 0;
        long min = long.MaxValue;
        long max = 0;
        long total = 0;

        foreach (FloorRecord floor in floors)
        {
            if (floor == null || floor.Category != category || floor.DurationMicros < 0)
            {
                continue;
            }

            count++;
            long duration = floor.DurationMicros;
            if (duration < min)
            {
                min = duration;
            }
            if (duration > max)
            {
                max = duration;
            }
            total = total > long.MaxValue - duration ? long.MaxValue : total + duration;
        }

        return count == 0
            ? new FloorStats(0, 0, 0, 0)
            : new FloorStats(count, min, max, total);
    }
}
