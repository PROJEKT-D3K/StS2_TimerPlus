using timertest.timertestCode.Persistence;
using timertest.timertestCode.Timing;

int passed = 0;
List<string> failures = new();

void Test(string name, Action body)
{
    try
    {
        body();
        passed++;
        Console.WriteLine($"PASS {name}");
    }
    catch (Exception ex)
    {
        failures.Add($"{name}: {ex}");
        Console.WriteLine($"FAIL {name}: {ex}");
    }
}

void Equal<T>(T expected, T actual, string what)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
    {
        throw new Exception($"{what}: expected {expected}, got {actual}");
    }
}

void True(bool condition, string what)
{
    if (!condition)
    {
        throw new Exception(what);
    }
}

Test("New run counts total and floor time and freezes while paused", () =>
{
    RunTimerCore core = new();
    core.StartNewRun(0);
    core.Advance(500_000, paused: false);
    Equal(500_000L, core.TotalMicros, "pre-floor total");

    core.BeginFloor(1, FloorCategory.Normal, 1_000_000);
    core.Advance(2_500_000, paused: false);
    Equal(2_500_000L, core.TotalMicros, "total before pause");
    Equal(1_500_000L, core.CurrentFloorMicros, "floor before pause");

    core.Advance(5_000_000, paused: true);
    Equal(5_000_000L, core.TotalMicros, "total at pause boundary");
    Equal(4_000_000L, core.CurrentFloorMicros, "floor at pause boundary");

    core.Advance(8_000_000, paused: true);
    Equal(5_000_000L, core.TotalMicros, "total while paused");
    Equal(4_000_000L, core.CurrentFloorMicros, "floor while paused");

    core.Advance(9_000_000, paused: false);
    Equal(5_000_000L, core.TotalMicros, "paused interval is not counted");
    core.Advance(10_000_000, paused: false);
    Equal(6_000_000L, core.TotalMicros, "total after resume");
    Equal(5_000_000L, core.CurrentFloorMicros, "floor after resume");
});

Test("Floor changes finalize every tracked category", () =>
{
    RunTimerCore core = new();
    core.StartNewRun(0);
    core.BeginFloor(1, FloorCategory.Normal, 1_000_000); // total becomes 1s
    core.Advance(3_000_000, paused: false);
    core.BeginFloor(2, FloorCategory.Elite, 3_500_000); // normal = 2.5s
    core.Advance(4_000_000, paused: false);
    core.BeginFloor(3, FloorCategory.None, 4_250_000); // elite = 0.75s
    core.Advance(5_000_000, paused: false);
    core.BeginFloor(4, FloorCategory.Boss, 5_000_000); // non-combat = 0.75s
    core.Advance(7_000_000, paused: false);

    RunTimingRecord record = core.FinishRun(7_000_000, 123456);
    Equal(123456L, record.StartTime, "record start time");
    Equal(7_000_000L, record.TotalMicros, "record total");
    True(record.Floors != null, "record floors");
    Equal(4, record.Floors!.Count, "all tracked floor count");
    Equal(FloorCategory.Normal, record.Floors[0].Category, "first category");
    Equal(2_500_000L, record.Floors[0].DurationMicros, "normal duration");
    Equal(FloorCategory.Elite, record.Floors[1].Category, "second category");
    Equal(750_000L, record.Floors[1].DurationMicros, "elite duration");
    Equal(FloorCategory.None, record.Floors[2].Category, "non-combat category");
    Equal(3, record.Floors[2].FloorOrdinal, "non-combat ordinal");
    Equal(750_000L, record.Floors[2].DurationMicros, "non-combat duration");
    Equal(FloorCategory.Boss, record.Floors[3].Category, "fourth category");
    Equal(2_000_000L, record.Floors[3].DurationMicros, "boss duration");
    True(!core.HasFloor, "finished core closes the current floor");
    Equal(4, core.CompletedFloors.Count, "finished core keeps completed floors for the record");
});

Test("Duplicate floor start is ignored and does not reset time", () =>
{
    RunTimerCore core = new();
    core.StartNewRun(0);
    core.BeginFloor(1, FloorCategory.Boss, 0);
    core.Advance(1_000_000, paused: false);
    core.BeginFloor(1, FloorCategory.Boss, 1_500_000);
    Equal(1_500_000L, core.CurrentFloorMicros, "duplicate start must not reset");
    RunTimingRecord record = core.FinishRun(2_000_000, 42);
    Equal(1, record.Floors!.Count, "one boss floor");
    Equal(2_000_000L, record.Floors[0].DurationMicros, "boss duration");
});

Test("Event-to-combat subroom does not split the floor", () =>
{
    RunTimerCore core = new();
    core.StartNewRun(0);
    core.BeginFloor(1, FloorCategory.None, 0); // event map point with a subroom combat
    core.Advance(2_000_000, paused: false);
    core.BeginFloor(2, FloorCategory.Normal, 2_000_000); // real next map point
    core.Advance(3_000_000, paused: false);
    RunTimingRecord record = core.FinishRun(3_000_000, 43);
    Equal(2, record.Floors!.Count, "event and next floor recorded");
    Equal(1, record.Floors[0].FloorOrdinal, "event floor ordinal");
    Equal(FloorCategory.None, record.Floors[0].Category, "event floor category");
    Equal(2_000_000L, record.Floors[0].DurationMicros, "event floor duration");
    Equal(2, record.Floors[1].FloorOrdinal, "next floor ordinal");
    Equal(1_000_000L, record.Floors[1].DurationMicros, "normal floor duration");
    Equal(3_000_000L, record.TotalMicros, "total includes event floor");
});

Test("Restore keeps non-combat floors and drops invalid records", () =>
{
    ActiveRunSnapshot snapshot = new()
    {
        TotalMicros = 20_000_000,
        FloorMicros = 1_000_000,
        HasFloor = true,
        FloorOrdinal = 4,
        FloorCategory = FloorCategory.None,
        CurrentFloorTracked = true,
        Floors = new List<FloorRecord>
        {
            new() { FloorOrdinal = 1, Category = FloorCategory.Normal, DurationMicros = 1_000_000 },
            new() { FloorOrdinal = 2, Category = FloorCategory.None, DurationMicros = 2_000_000 },
            new() { FloorOrdinal = 3, Category = (FloorCategory)99, DurationMicros = 3_000_000 },
            new() { FloorOrdinal = 0, Category = FloorCategory.Normal, DurationMicros = 4_000_000 },
            new() { FloorOrdinal = 4, Category = FloorCategory.Elite, DurationMicros = -1 },
        },
    };

    RunTimerCore restored = new();
    restored.RestoreRun(snapshot, 0, paused: false);
    Equal(2, restored.CompletedFloors.Count, "only valid completed floors are restored");
    Equal(FloorCategory.None, restored.CompletedFloors[1].Category, "non-combat record retained");
    Equal(2_000_000L, restored.CompletedFloors[1].DurationMicros, "non-combat duration retained");

    restored.ReconcileRestoredFloor(4, FloorCategory.None, 0);
    Equal(1_000_000L, restored.CurrentFloorMicros, "matching non-combat floor keeps elapsed time");
    restored.Advance(500_000, paused: false);
    RunTimingRecord record = restored.FinishRun(500_000, 77);
    Equal(3, record.Floors!.Count, "restored non-combat current floor is finalized");
    Equal(FloorCategory.None, record.Floors[2].Category, "final non-combat category");
    Equal(1_500_000L, record.Floors[2].DurationMicros, "final non-combat duration");
});

Test("Floor timing index resolves recorded ordinals and ignores invalid entries", () =>
{
    List<FloorRecord> floors = new()
    {
        new FloorRecord { FloorOrdinal = 1, Category = FloorCategory.Normal, DurationMicros = 1_000_000 },
        new FloorRecord { FloorOrdinal = 2, Category = FloorCategory.None, DurationMicros = 2_000_000 },
        new FloorRecord { FloorOrdinal = 2, Category = FloorCategory.Elite, DurationMicros = 9_000_000 },
        new FloorRecord { FloorOrdinal = 3, Category = FloorCategory.Normal, DurationMicros = -1 },
        new FloorRecord { FloorOrdinal = 0, Category = FloorCategory.Boss, DurationMicros = 4_000_000 },
        new FloorRecord { FloorOrdinal = 4, Category = (FloorCategory)42, DurationMicros = 5_000_000 },
    };

    FloorTimingIndex index = FloorTimingIndex.Build(floors);
    Equal(2, index.Count, "valid unique ordinals");
    True(index.TryGetDurationMicros(1, out long normal) && normal == 1_000_000L, "normal floor lookup");
    True(index.TryGetDurationMicros(2, out long nonCombat) && nonCombat == 2_000_000L, "first valid duplicate wins");
    True(!index.TryGetDurationMicros(3, out _), "negative duration ignored");
    True(!index.TryGetDurationMicros(4, out _), "undefined category ignored");
    True(!index.TryGetDurationMicros(5, out _), "missing floor is reported");
    Equal(0, FloorTimingIndex.Build(null).Count, "null list yields empty index");
});

Test("Active snapshot round-trips through JSON and resumes paused state", () =>
{
    RunTimerCore core = new();
    core.StartNewRun(0);
    core.BeginFloor(1, FloorCategory.Normal, 0);
    core.Advance(2_000_000, paused: false);
    core.BeginFloor(2, FloorCategory.Elite, 2_000_000);
    core.Advance(2_700_000, paused: true);

    ActiveRunSnapshot snapshot = core.CreateActiveSnapshot();
    string json = TimingJson.Serialize(snapshot);
    ActiveRunSnapshot? decoded = TimingJson.Deserialize<ActiveRunSnapshot>(json);
    True(decoded != null, "snapshot deserializes");
    True(decoded!.StartedWithMod, "snapshot keeps started-with-mod flag");
    Equal(1, decoded.Floors!.Count, "snapshot keeps completed floors");
    Equal(2_000_000L, decoded.Floors[0].DurationMicros, "snapshot floor duration");

    RunTimerCore restored = new();
    restored.RestoreRun(decoded, 100_000_000, paused: true);
    restored.ReconcileRestoredFloor(2, FloorCategory.Elite, 100_000_000);
    restored.Advance(105_000_000, paused: true);
    Equal(700_000L, restored.CurrentFloorMicros, "paused restore does not add time");
    restored.Advance(105_000_000, paused: false);
    restored.Advance(106_000_000, paused: false);
    Equal(1_700_000L, restored.CurrentFloorMicros, "restored floor continues");
    Equal(3_700_000L, restored.TotalMicros, "restored total continues");

    RunTimingRecord record = restored.FinishRun(106_000_000, 99);
    Equal(2, record.Floors!.Count, "restored run includes old and new floor");
    Equal(2_000_000L, record.Floors[0].DurationMicros, "old normal floor");
    Equal(1_700_000L, record.Floors[1].DurationMicros, "elite floor spans save and resume");
});

Test("Restored mismatched floor and legacy floor are excluded", () =>
{
    ActiveRunSnapshot snapshot = new()
    {
        TotalMicros = 10_000_000,
        FloorMicros = 4_000_000,
        HasFloor = true,
        FloorOrdinal = 3,
        FloorCategory = FloorCategory.Normal,
        CurrentFloorTracked = true,
    };

    RunTimerCore core = new();
    core.RestoreRun(snapshot, 0, paused: false);
    core.ReconcileRestoredFloor(4, FloorCategory.Boss, 0); // saved floor does not match loaded state
    Equal(0L, core.CurrentFloorMicros, "mismatched floor elapsed resets");
    True(!core.CurrentFloorTracked, "mismatched floor is not tracked");
    core.Advance(1_000_000, paused: false);
    core.BeginFloor(5, FloorCategory.Normal, 1_000_000);
    core.Advance(2_000_000, paused: false);
    RunTimingRecord record = core.FinishRun(2_000_000, 7);
    Equal(1, record.Floors!.Count, "only fully tracked floor is recorded");
    Equal(1_000_000L, record.Floors[0].DurationMicros, "recorded floor duration");

    RunTimerCore legacy = new();
    legacy.StartLegacyRun(42_000_000, 0, paused: false);
    legacy.ReconcileRestoredFloor(3, FloorCategory.Elite, 0);
    legacy.Advance(2_000_000, paused: false);
    legacy.BeginFloor(4, FloorCategory.Normal, 2_000_000);
    legacy.Advance(3_000_000, paused: false);
    RunTimingRecord legacyRecord = legacy.FinishRun(3_000_000, 8);
    Equal(1, legacyRecord.Floors!.Count, "legacy partial floor is excluded");
    Equal(45_000_000L, legacyRecord.TotalMicros, "legacy total keeps native seed");
    Equal(1_000_000L, legacyRecord.Floors[0].DurationMicros, "newly tracked floor recorded");
});

Test("Statistics compute min, max, average and ignore other categories", () =>
{
    List<FloorRecord> floors = new()
    {
        new FloorRecord { FloorOrdinal = 1, Category = FloorCategory.Normal, DurationMicros = 1_000_000 },
        new FloorRecord { FloorOrdinal = 2, Category = FloorCategory.Normal, DurationMicros = 3_000_000 },
        new FloorRecord { FloorOrdinal = 3, Category = FloorCategory.Normal, DurationMicros = 2_000_000 },
        new FloorRecord { FloorOrdinal = 4, Category = FloorCategory.None, DurationMicros = 9_000_000 },
        new FloorRecord { FloorOrdinal = 5, Category = FloorCategory.Elite, DurationMicros = 5_000_000 },
        new FloorRecord { FloorOrdinal = 6, Category = FloorCategory.Normal, DurationMicros = -1 },
    };

    FloorStats normal = FloorStats.Compute(floors, FloorCategory.Normal);
    Equal(3, normal.Count, "normal count");
    Equal(1_000_000L, normal.MinMicros, "normal min");
    Equal(3_000_000L, normal.MaxMicros, "normal max");
    Equal(6_000_000L, normal.TotalMicros, "normal total");
    Equal(2_000_000d, normal.AverageMicros, "normal average");

    FloorStats elite = FloorStats.Compute(floors, FloorCategory.Elite);
    Equal(1, elite.Count, "elite count");
    Equal(5_000_000L, elite.MinMicros, "elite min");
    Equal("00:05.00", DurationFormatter.FormatAverage(elite.TotalMicros, elite.Count, true), "elite average format");

    FloorStats boss = FloorStats.Compute(floors, FloorCategory.Boss);
    True(!boss.HasSamples, "no boss samples");
    Equal("--:--.--", DurationFormatter.FormatAverage(boss.TotalMicros, boss.Count, true), "missing average placeholder");
});

Test("Duration formatting truncates displays and rounds averages", () =>
{
    Equal("00:00.00", DurationFormatter.FormatDuration(0, true), "zero");
    Equal("00:09.99", DurationFormatter.FormatDuration(9_999_999, true), "centiseconds truncate");
    Equal("00:00.01", DurationFormatter.FormatDuration(10_000, true), "one centisecond");
    Equal("01:01.23", DurationFormatter.FormatDuration(61_234_567, true), "minutes and seconds only");
    Equal("1:01:01.23", DurationFormatter.FormatDuration(3_661_234_567, true), "hours included");
    Equal("01:01", DurationFormatter.FormatDuration(61_999_999, false), "no hundredths");
    Equal("1:01:01", DurationFormatter.FormatDuration(3_661_000_000, false), "hours without hundredths");
    Equal("00:01.67", DurationFormatter.FormatAverage(5_000_000, 3, true), "average rounds half away from zero");
    Equal("00:01.66", DurationFormatter.FormatDuration(1_669_999, true), "duration truncates");
    Equal("--:--", DurationFormatter.FormatAverage(0, 0, false), "no hundredths placeholder");
});

Test("History store round-trips and rejects corrupt or unsupported files", () =>
{
    string directory = Path.Combine(AppContext.BaseDirectory, "test-temp-" + Guid.NewGuid().ToString("N"));
    try
    {
        RunTimingRecord record = new()
        {
            StartTime = 1_760_000_000,
            TotalMicros = 12_345_678,
            Floors = new List<FloorRecord>
            {
                new() { FloorOrdinal = 1, Category = FloorCategory.Normal, DurationMicros = 2_345_678 },
                new() { FloorOrdinal = 2, Category = FloorCategory.Boss, DurationMicros = 9_000_000 },
            },
        };

        RunTimingHistoryStore.Save(directory, record);
        True(File.Exists(RunTimingHistoryStore.GetFilePath(directory, record.StartTime)), "record file exists");
        Equal(1, Directory.GetFiles(directory).Length, "no temporary file remains");

        HistoryLoadResult loaded = RunTimingHistoryStore.Load(directory, record.StartTime);
        Equal(HistoryLoadStatus.Loaded, loaded.Status, "load status");
        True(loaded.Record != null, "loaded record");
        Equal(12_345_678L, loaded.Record!.TotalMicros, "loaded total");
        Equal(2, loaded.Record.Floors!.Count, "loaded floor count");
        Equal(FloorCategory.Boss, loaded.Record.Floors[1].Category, "enum round-trip");

        HistoryLoadResult missing = RunTimingHistoryStore.Load(directory, 111);
        Equal(HistoryLoadStatus.NotFound, missing.Status, "missing record status");

        string corruptPath = RunTimingHistoryStore.GetFilePath(directory, 222);
        File.WriteAllText(corruptPath, "{ not json");
        HistoryLoadResult corrupt = RunTimingHistoryStore.Load(directory, 222);
        Equal(HistoryLoadStatus.Invalid, corrupt.Status, "corrupt status");
        True(!string.IsNullOrWhiteSpace(corrupt.Error), "corrupt error is reported");

        string futurePath = RunTimingHistoryStore.GetFilePath(directory, 333);
        File.WriteAllText(futurePath, TimingJson.Serialize(new RunTimingRecord { SchemaVersion = 99, StartTime = 333 }));
        HistoryLoadResult future = RunTimingHistoryStore.Load(directory, 333);
        Equal(HistoryLoadStatus.Invalid, future.Status, "unsupported schema status");
    }
    finally
    {
        TryDeleteDirectory(directory);
    }
});

Test("Pause policy freezes local time only in singleplayer", () =>
{
    True(TimerPausePolicy.ShouldFreeze(1, isPaused: true), "singleplayer pause freezes");
    True(!TimerPausePolicy.ShouldFreeze(1, isPaused: false), "singleplayer resume counts");
    True(!TimerPausePolicy.ShouldFreeze(2, isPaused: true), "multiplayer local pause does not freeze");
    True(!TimerPausePolicy.ShouldFreeze(4, isPaused: true), "four-player local pause does not freeze");
    True(!TimerPausePolicy.ShouldFreeze(2, isPaused: false), "multiplayer keeps counting");
    True(!TimerPausePolicy.ShouldFreeze(0, isPaused: true), "empty player list never freezes");
});

Test("Extended save is skipped when a loadable BaseLib gameplay mod is present", () =>
{
    ModSaveImpact baseLib = new(AffectsGameplay: false, DependsOnBaseLib: false, MayLoad: true);
    ModSaveImpact timerPlus = new(AffectsGameplay: false, DependsOnBaseLib: true, MayLoad: true);
    ModSaveImpact gameplayWithBaseLib = new(AffectsGameplay: true, DependsOnBaseLib: true, MayLoad: true);
    ModSaveImpact gameplayWithoutBaseLib = new(AffectsGameplay: true, DependsOnBaseLib: false, MayLoad: true);
    ModSaveImpact pendingGameplayWithBaseLib = new(AffectsGameplay: true, DependsOnBaseLib: true, MayLoad: true);
    ModSaveImpact disabledGameplayWithBaseLib = new(AffectsGameplay: true, DependsOnBaseLib: true, MayLoad: false);

    True(SaveCompatibilityPolicy.CanRegisterExtendedSaveData(Array.Empty<ModSaveImpact>()), "no mods keeps extended save");
    True(SaveCompatibilityPolicy.CanRegisterExtendedSaveData(new[] { baseLib, timerPlus }), "BaseLib and TimerPlus are non-gameplay");
    True(SaveCompatibilityPolicy.CanRegisterExtendedSaveData(new[] { baseLib, timerPlus, gameplayWithoutBaseLib }),
        "gameplay mod without a BaseLib dependency does not enable BaseLib packet fields");
    True(SaveCompatibilityPolicy.CanRegisterExtendedSaveData(new[] { baseLib, timerPlus, disabledGameplayWithBaseLib }),
        "disabled or unloaded gameplay mod does not block extended save");
    True(!SaveCompatibilityPolicy.CanRegisterExtendedSaveData(new[] { baseLib, timerPlus, gameplayWithBaseLib }),
        "gameplay mod depending on BaseLib skips extended save");
    True(!SaveCompatibilityPolicy.CanRegisterExtendedSaveData(new[] { baseLib, timerPlus, pendingGameplayWithBaseLib }),
        "pending gameplay mod that will load also skips extended save");
    bool threw = false;
    try
    {
        SaveCompatibilityPolicy.CanRegisterExtendedSaveData(null!);
    }
    catch (ArgumentNullException)
    {
        threw = true;
    }
    True(threw, "null mod list is rejected");
});

static void TryDeleteDirectory(string directory)
{
    for (int attempt = 0; attempt < 5; attempt++)
    {
        try
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
            return;
        }
        catch (Exception) when (attempt < 4)
        {
            Thread.Sleep(50);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Warning: could not remove test directory {directory}: {ex.Message}");
        }
    }
}

Console.WriteLine();
Console.WriteLine($"{passed} passed, {failures.Count} failed.");
if (failures.Count > 0)
{
    foreach (string failure in failures)
    {
        Console.WriteLine(failure);
    }
    return 1;
}

return 0;
