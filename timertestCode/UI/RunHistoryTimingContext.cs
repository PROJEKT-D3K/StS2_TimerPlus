using System.Runtime.CompilerServices;
using MegaCrit.Sts2.Core.Runs;
using timertest.Config;
using timertest.timertestCode.Game;
using timertest.timertestCode.Timing;

namespace timertest.timertestCode.UI;

public sealed class RunHistoryTimingContext
{
    public RunHistoryTimingContext(RunTimingRecord record)
    {
        Record = record;
        Index = FloorTimingIndex.Build(record.Floors);
    }

    public RunTimingRecord Record { get; }

    public FloorTimingIndex Index { get; }
}

/// <summary>
/// Associates the sidecar timing record with the exact RunHistory instance that
/// NRunHistory is about to display. Entries are created during DisplayRun, so the
/// context must be registered before the original method runs.
/// </summary>
public static class RunHistoryTimingRegistry
{
    private static readonly ConditionalWeakTable<RunHistory, RunHistoryTimingContext> Contexts = new();

    public static void Prepare(RunHistory history)
    {
        Contexts.Remove(history);
        if (!TimerConfig.HistoryEnabled)
        {
            return;
        }

        RunTimingRecord? record = TimerService.Instance.LoadHistoryRecord(history.StartTime);
        if (record == null)
        {
            return;
        }

        Contexts.Add(history, new RunHistoryTimingContext(record));
    }

    public static RunHistoryTimingContext? Get(RunHistory history)
    {
        return Contexts.TryGetValue(history, out RunHistoryTimingContext? context) ? context : null;
    }
}
