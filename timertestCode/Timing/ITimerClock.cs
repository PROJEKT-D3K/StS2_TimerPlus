using System.Diagnostics;

namespace timertest.timertestCode.Timing;

public interface ITimerClock
{
    long NowMicros { get; }
}

public sealed class StopwatchTimerClock : ITimerClock
{
    private static readonly double MicrosPerTick = 1_000_000d / Stopwatch.Frequency;

    public long NowMicros => (long)(Stopwatch.GetTimestamp() * MicrosPerTick);
}
