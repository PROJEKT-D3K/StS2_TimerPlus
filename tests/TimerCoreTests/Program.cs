using timertest.timertestCode.Persistence;
using timertest.timertestCode.Timing;
using timertest.timertestCode.UI;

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

void Near(float expected, float actual, string what, float epsilon = 0.001f)
{
    if (Math.Abs(expected - actual) > epsilon)
    {
        throw new Exception($"{what}: expected {expected}, got {actual}");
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

Test("HUD position normalization round-trips and clamps to the viewport", () =>
{
    HudPoint clamped = HudLayoutMath.ClampPosition(-100f, 2_000f, 1_920f, 1_080f, 396f, 120f);
    Near(8f, clamped.X, "clamp left edge to margin");
    Near(952f, clamped.Y, "clamp bottom edge to viewport minus scaled height and margin");

    HudPoint normalized = HudLayoutMath.Normalize(500f, 400f, 1_920f, 1_080f, 330f, 90f);
    Near((500f - 8f) / (1_920f - 330f - 16f), normalized.X, "normalized X");
    Near((400f - 8f) / (1_080f - 90f - 16f), normalized.Y, "normalized Y");
    HudPoint restored = HudLayoutMath.Denormalize(normalized.X, normalized.Y, 1_920f, 1_080f, 330f, 90f);
    Near(500f, restored.X, "denormalized X");
    Near(400f, restored.Y, "denormalized Y");

    HudPoint topLeft = HudLayoutMath.Denormalize(-2f, -1f, 1_920f, 1_080f, 330f, 90f);
    Near(8f, topLeft.X, "negative anchor clamps to left margin");
    Near(8f, topLeft.Y, "negative anchor clamps to top margin");
    HudPoint bottomRight = HudLayoutMath.Denormalize(3f, 2f, 1_920f, 1_080f, 330f, 90f);
    Near(1_582f, bottomRight.X, "anchor above one clamps to right limit");
    Near(982f, bottomRight.Y, "anchor above one clamps to bottom limit");

    HudPoint tiny = HudLayoutMath.Normalize(50f, 50f, 300f, 70f, 330f, 90f);
    Near(0f, tiny.X, "no horizontal span normalizes to zero");
    Near(0f, tiny.Y, "no vertical span normalizes to zero");
    HudPoint tinyPosition = HudLayoutMath.Denormalize(0.5f, 0.5f, 300f, 70f, 330f, 90f);
    Near(8f, tinyPosition.X, "oversized overlay stays at left margin");
    Near(8f, tinyPosition.Y, "oversized overlay stays at top margin");

    HudPoint normalizedAgain = HudLayoutMath.Normalize(bottomRight.X, bottomRight.Y, 1_920f, 1_080f, 330f, 90f);
    Near(1f, normalizedAgain.X, "right limit normalizes to one");
    Near(1f, normalizedAgain.Y, "bottom limit normalizes to one");
});

Test("HUD hit test separates interior drag from border resize zones", () =>
{
    Equal(HudDragMode.Move, HudLayoutMath.HitTest(165f, 45f, 330f, 90f, 8f), "interior drags");
    Equal(HudDragMode.ResizeLeft, HudLayoutMath.HitTest(2f, 45f, 330f, 90f, 8f), "left edge");
    Equal(HudDragMode.ResizeRight, HudLayoutMath.HitTest(328f, 45f, 330f, 90f, 8f), "right edge");
    Equal(HudDragMode.ResizeTop, HudLayoutMath.HitTest(165f, 2f, 330f, 90f, 8f), "top edge");
    Equal(HudDragMode.ResizeBottom, HudLayoutMath.HitTest(165f, 88f, 330f, 90f, 8f), "bottom edge");
    Equal(HudDragMode.ResizeTopLeft, HudLayoutMath.HitTest(2f, 2f, 330f, 90f, 8f), "top-left corner");
    Equal(HudDragMode.ResizeTopRight, HudLayoutMath.HitTest(328f, 2f, 330f, 90f, 8f), "top-right corner");
    Equal(HudDragMode.ResizeBottomLeft, HudLayoutMath.HitTest(2f, 88f, 330f, 90f, 8f), "bottom-left corner");
    Equal(HudDragMode.ResizeBottomRight, HudLayoutMath.HitTest(328f, 88f, 330f, 90f, 8f), "bottom-right corner");
    Equal(HudDragMode.None, HudLayoutMath.HitTest(-1f, 10f, 330f, 90f, 8f), "outside is ignored");
    Equal(HudDragMode.ResizeLeft, HudLayoutMath.HitTest(9f, 45f, 330f, 90f, 8f / 0.75f), "min scale hit zone grows in local units");
    Equal(HudDragMode.Move, HudLayoutMath.HitTest(6f, 45f, 330f, 90f, 8f / 1.75f), "max scale hit zone shrinks in local units");
    Equal(HudDragMode.ResizeTopLeft, HudLayoutMath.HitTest(10f, 10f, 30f, 30f, 100f), "oversized hit thickness is capped");
});

Test("HUD move clamps translation to the viewport", () =>
{
    HudPoint moved = HudLayoutMath.Move(100f, 100f, 50f, -20f, 1_920f, 1_080f, 330f, 90f);
    Near(150f, moved.X, "move X");
    Near(80f, moved.Y, "move Y");

    HudPoint topLeft = HudLayoutMath.Move(100f, 100f, -1_000f, -1_000f, 1_920f, 1_080f, 330f, 90f);
    Near(8f, topLeft.X, "move clamps left");
    Near(8f, topLeft.Y, "move clamps top");

    HudPoint bottomRight = HudLayoutMath.Move(100f, 100f, 5_000f, 5_000f, 1_920f, 1_080f, 330f, 90f);
    Near(1_582f, bottomRight.X, "move clamps right");
    Near(982f, bottomRight.Y, "move clamps bottom");
});

Test("HUD resize scales uniformly and anchors the opposite edge or corner", () =>
{
    HudResizeResult zoom = HudLayoutMath.Resize(
        HudDragMode.ResizeRight, 1f, 100f, 200f, 330f, 100f, 33f, 0f, 1_920f, 1_080f);
    Near(1.1f, zoom.Scale, "right edge scale");
    Near(100f, zoom.X, "right edge keeps left anchor");
    Near(200f, zoom.Y, "right edge keeps Y");

    HudResizeResult left = HudLayoutMath.Resize(
        HudDragMode.ResizeLeft, 1f, 100f, 200f, 330f, 100f, -33f, 0f, 1_920f, 1_080f);
    Near(1.1f, left.Scale, "left edge scale");
    Near(67f, left.X, "left edge keeps right anchor");
    Near(200f, left.Y, "left edge keeps Y");

    HudResizeResult top = HudLayoutMath.Resize(
        HudDragMode.ResizeTop, 1f, 100f, 200f, 330f, 100f, 0f, -10f, 1_920f, 1_080f);
    Near(1.1f, top.Scale, "top edge scale");
    Near(100f, top.X, "top edge keeps X");
    Near(190f, top.Y, "top edge keeps bottom anchor");

    HudResizeResult bottom = HudLayoutMath.Resize(
        HudDragMode.ResizeBottom, 1f, 100f, 200f, 330f, 100f, 0f, 10f, 1_920f, 1_080f);
    Near(1.1f, bottom.Scale, "bottom edge scale");
    Near(100f, bottom.X, "bottom edge keeps X");
    Near(200f, bottom.Y, "bottom edge keeps top anchor");

    HudResizeResult corner = HudLayoutMath.Resize(
        HudDragMode.ResizeTopLeft, 1f, 100f, 200f, 330f, 100f, -33f, -10f, 1_920f, 1_080f);
    Near(1.1f, corner.Scale, "corner scale");
    Near(67f, corner.X, "corner keeps right anchor");
    Near(190f, corner.Y, "corner keeps bottom anchor");

    HudResizeResult dominant = HudLayoutMath.Resize(
        HudDragMode.ResizeBottomRight, 1f, 100f, 200f, 330f, 100f, 33f, 100f, 1_920f, 1_080f);
    Near(1.75f, dominant.Scale, "corner uses dominant axis and clamps at max scale");
    Near(100f, dominant.X, "max scale keeps left anchor");
    Near(200f, dominant.Y, "max scale keeps top anchor");

    HudResizeResult min = HudLayoutMath.Resize(
        HudDragMode.ResizeTopLeft, 1f, 100f, 200f, 330f, 100f, 1_000f, 1_000f, 1_920f, 1_080f);
    Near(0.75f, min.Scale, "resize clamps at min scale");
    Near(182.5f, min.X, "min scale keeps right anchor");
    Near(225f, min.Y, "min scale keeps bottom anchor");

    HudResizeResult nearViewport = HudLayoutMath.Resize(
        HudDragMode.ResizeBottomRight, 1f, 400f, 100f, 330f, 100f, 300f, 0f, 800f, 600f);
    Near(1.75f, nearViewport.Scale, "resize clamps at max scale near viewport edge");
    Near(800f - 330f * 1.75f - 8f, nearViewport.X, "resize position clamps to right margin");
    Near(100f, nearViewport.Y, "resize keeps top within viewport");

    bool threw = false;
    try
    {
        HudLayoutMath.Resize(HudDragMode.Move, 1f, 0f, 0f, 330f, 100f, 10f, 0f, 1_920f, 1_080f);
    }
    catch (ArgumentOutOfRangeException)
    {
        threw = true;
    }
    True(threw, "non-resize mode is rejected");

    threw = false;
    try
    {
        HudLayoutMath.Resize(HudDragMode.ResizeRight, 1f, 0f, 0f, 0f, 100f, 10f, 0f, 1_920f, 1_080f);
    }
    catch (ArgumentOutOfRangeException)
    {
        threw = true;
    }
    True(threw, "non-positive logical width is rejected");
});

Test("History timeline groups floors into acts and detects partial records", () =>
{
    RunTimingRecord record = new()
    {
        StartTime = 1_230,
        TotalMicros = 160_000_000,
        Floors = new List<FloorRecord>
        {
            new() { FloorOrdinal = 1, Category = FloorCategory.Normal, DurationMicros = 10_000_000 },
            new() { FloorOrdinal = 2, Category = FloorCategory.Elite, DurationMicros = 20_000_000 },
            new() { FloorOrdinal = 2, Category = FloorCategory.Boss, DurationMicros = 999_000_000 },
            new() { FloorOrdinal = 3, Category = FloorCategory.Normal, DurationMicros = 30_000_000 },
            new() { FloorOrdinal = 4, Category = FloorCategory.None, DurationMicros = 5_000_000 },
            new() { FloorOrdinal = 5, Category = FloorCategory.Normal, DurationMicros = 15_000_000 },
            new() { FloorOrdinal = 0, Category = FloorCategory.Normal, DurationMicros = 7_000_000 },
            new() { FloorOrdinal = 6, Category = (FloorCategory)77, DurationMicros = 8_000_000 },
            new() { FloorOrdinal = 6, Category = FloorCategory.Boss, DurationMicros = -1 },
            new() { FloorOrdinal = 7, Category = FloorCategory.Boss, DurationMicros = 40_000_000 },
            new() { FloorOrdinal = 8, Category = FloorCategory.Normal, DurationMicros = 25_000_000 },
        },
    };

    HistoryTimeline timeline = HistoryTimeline.Build(record, new[] { 3, 4 });
    Equal(7, timeline.DeclaredFloorCount, "declared native floor count");
    Equal(7, timeline.RecordedFloorCount, "valid unique recorded floors");
    True(timeline.IsPartial, "missing floor six marks the record partial");
    Equal(145_000_000L, timeline.TotalRecordedMicros, "recorded floor sum");
    True(timeline.HasUnattributedTotalGap, "15s gap from reported total is exposed");
    Equal(3, timeline.Acts.Count, "two acts plus overflow bucket");

    HistoryActTimeline first = timeline.Acts[0];
    Equal(0, first.ActIndex, "first act index");
    True(first.HasDeclaredRange, "first act has native range");
    Equal(1, first.StartOrdinal, "first act start");
    Equal(3, first.EndOrdinal, "first act end");
    Equal(3, first.RecordedFloorCount, "first act recorded count");
    True(first.IsComplete, "first act complete");
    Equal(60_000_000L, first.TotalRecordedMicros, "first act recorded total");
    Equal(20_000_000L, first.Points[1].DurationMicros, "first valid duplicate wins");

    HistoryActTimeline second = timeline.Acts[1];
    Equal(1, second.ActIndex, "second act index");
    Equal(4, second.StartOrdinal, "second act start");
    Equal(7, second.EndOrdinal, "second act end");
    Equal(4, second.DeclaredFloorCount, "second act declared count");
    Equal(3, second.RecordedFloorCount, "second act recorded count");
    True(second.IsPartial, "second act partial");
    True(!second.IsComplete, "partial act is not complete");
    Equal(60_000_000L, second.TotalRecordedMicros, "second act recorded total");

    HistoryActTimeline overflow = timeline.Acts[2];
    Equal(-1, overflow.ActIndex, "overflow bucket index");
    True(!overflow.HasDeclaredRange, "overflow bucket has no native range");
    True(!overflow.IsPartial, "overflow bucket is not declared partial");
    Equal(1, overflow.RecordedFloorCount, "overflow floor count");
    Equal(25_000_000L, overflow.TotalRecordedMicros, "overflow floor total");

    Equal(7, timeline.CumulativePoints.Count, "cumulative point count");
    Equal(10_000_000L, timeline.CumulativePoints[0].CumulativeMicros, "first cumulative");
    Equal(65_000_000L, timeline.CumulativePoints[3].CumulativeMicros, "cumulative with non-combat floor");
    Equal(145_000_000L, timeline.CumulativePoints[^1].CumulativeMicros, "last cumulative");
    Equal(8, timeline.CumulativePoints[^1].FloorOrdinal, "last cumulative ordinal");
});

Test("History timeline filter recomputes average over visible floors", () =>
{
    RunTimingRecord record = new()
    {
        TotalMicros = 60_000_000,
        Floors = new List<FloorRecord>
        {
            new() { FloorOrdinal = 4, Category = FloorCategory.None, DurationMicros = 5_000_000 },
            new() { FloorOrdinal = 5, Category = FloorCategory.Normal, DurationMicros = 15_000_000 },
            new() { FloorOrdinal = 7, Category = FloorCategory.Boss, DurationMicros = 40_000_000 },
        },
    };

    HistoryActTimeline act = HistoryTimeline.Build(record, new[] { 3, 4 }).Acts[1];
    HistoryFloorSeries all = act.Filter(FloorCategoryFilter.All);
    Equal(3, all.Count, "all filter count");
    Equal(60_000_000L, all.TotalMicros, "all filter total");
    Near(20_000_000f, (float)all.AverageMicros, "all filter average");

    HistoryFloorSeries visible = act.Filter(FloorCategoryFilter.Normal | FloorCategoryFilter.Boss);
    Equal(2, visible.Count, "filtered count");
    Equal(55_000_000L, visible.TotalMicros, "filtered total");
    Near(27_500_000f, (float)visible.AverageMicros, "average recomputed after filter");
    Equal(5, visible.Points[0].FloorOrdinal, "filtered order preserved");

    HistoryFloorSeries nonCombat = act.Filter(FloorCategoryFilter.Other);
    Equal(1, nonCombat.Count, "non-combat filter count");
    Near(5_000_000f, (float)nonCombat.AverageMicros, "non-combat average");
    HistoryFloorSeries eliteOnly = act.Filter(FloorCategoryFilter.Elite);
    Equal(0, eliteOnly.Count, "empty filter count");
    Near(0f, (float)eliteOnly.AverageMicros, "empty filter average");
    True(FloorCategoryFilter.Normal.Includes(FloorCategory.Normal), "normal filter includes normal");
    True(!FloorCategoryFilter.Normal.Includes(FloorCategory.Elite), "normal filter excludes elite");
    True(FloorCategoryFilter.Other.Includes(FloorCategory.None), "other filter includes non-combat");
});

Test("History timeline handles missing act counts, empty records, and gap threshold", () =>
{
    RunTimingRecord record = new()
    {
        TotalMicros = 35_000_000,
        Floors = new List<FloorRecord>
        {
            new() { FloorOrdinal = 1, Category = FloorCategory.Normal, DurationMicros = 10_000_000 },
            new() { FloorOrdinal = 2, Category = FloorCategory.Elite, DurationMicros = 20_000_000 },
        },
    };

    HistoryTimeline fallback = HistoryTimeline.Build(record, Array.Empty<int>());
    Equal(1, fallback.Acts.Count, "fallback single act");
    HistoryActTimeline only = fallback.Acts[0];
    True(!only.HasDeclaredRange, "fallback has no declared range");
    Equal(0, only.DeclaredFloorCount, "fallback declared count");
    Equal(2, only.RecordedFloorCount, "fallback point count");
    True(only.IsComplete, "fallback act is complete");
    True(!only.IsPartial, "fallback act not partial");
    True(!fallback.IsPartial, "fallback timeline not partial");
    Equal(0, fallback.DeclaredFloorCount, "no declared floor total");
    Equal(30_000_000L, fallback.TotalRecordedMicros, "fallback recorded total");
    True(!fallback.HasUnattributedTotalGap, "five second gap is below the note threshold");
    Equal(35_000_000L, fallback.ReportedTotalMicros, "reported total preserved");

    HistoryTimeline withGap = HistoryTimeline.Build(
        new RunTimingRecord
        {
            TotalMicros = 36_000_000,
            Floors = record.Floors,
        },
        Array.Empty<int>());
    True(withGap.HasUnattributedTotalGap, "six second gap is reported");

    HistoryTimeline empty = HistoryTimeline.Build(null, new[] { 3 });
    True(!empty.HasRecordedFloors, "null record has no floors");
    True(ReferenceEquals(HistoryTimeline.Empty, empty), "null record returns shared empty timeline");
    HistoryTimeline noFloors = HistoryTimeline.Build(new RunTimingRecord { TotalMicros = 50_000_000 }, new[] { 0, 0 });
    True(!noFloors.HasRecordedFloors, "record without floors has no points");
    Equal(0, noFloors.Acts.Count, "all-zero act counts create no acts");
    Equal(0, noFloors.CumulativePoints.Count, "no cumulative points without floors");
});

Test("History timeline saturating addition does not overflow", () =>
{
    Equal(long.MaxValue, HistoryTimeline.SaturatingAdd(long.MaxValue - 5, 10), "saturates at max");
    Equal(10_000_000L, HistoryTimeline.SaturatingAdd(0, 10_000_000), "ordinary addition");
    Equal(5L, HistoryTimeline.SaturatingAdd(5, -3), "negative addition ignored");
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
