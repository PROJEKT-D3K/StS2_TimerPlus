namespace timertest.timertestCode.Timing;

/// <summary>
/// Pure timing state for one run. The caller owns the clock and pause state;
/// this type only adds elapsed microseconds to the run and current-floor totals.
/// </summary>
public sealed class RunTimerCore
{
    private readonly List<FloorRecord> _floors = new();
    private long _totalMicros;
    private long _floorMicros;
    private long _anchorMicros;
    private bool _hasFloor;
    private int _floorOrdinal;
    private FloorCategory _floorCategory;
    private bool _currentFloorTracked;

    public bool IsActive { get; private set; }

    public bool IsPaused { get; private set; }

    public bool StartedWithMod { get; private set; }

    public long TotalMicros => _totalMicros;

    public long CurrentFloorMicros => _floorMicros;

    public bool HasFloor => _hasFloor;

    public int CurrentFloorOrdinal => _floorOrdinal;

    public FloorCategory CurrentFloorCategory => _floorCategory;

    public bool CurrentFloorTracked => _currentFloorTracked;

    public IReadOnlyList<FloorRecord> CompletedFloors => _floors;

    public void StartNewRun(long nowMicros)
    {
        ResetState();
        IsActive = true;
        StartedWithMod = true;
        _anchorMicros = nowMicros;
    }

    public void StartLegacyRun(long totalMicros, long nowMicros, bool paused)
    {
        ResetState();
        IsActive = true;
        StartedWithMod = false;
        _totalMicros = Math.Max(0, totalMicros);
        _anchorMicros = nowMicros;
        IsPaused = paused;
    }

    public void RestoreRun(ActiveRunSnapshot snapshot, long nowMicros, bool paused)
    {
        ResetState();
        IsActive = true;
        StartedWithMod = snapshot.StartedWithMod;
        _totalMicros = Math.Max(0, snapshot.TotalMicros);
        _floorMicros = Math.Max(0, snapshot.FloorMicros);
        _hasFloor = snapshot.HasFloor;
        _floorOrdinal = snapshot.HasFloor ? Math.Max(0, snapshot.FloorOrdinal) : 0;
        _floorCategory = Enum.IsDefined(snapshot.FloorCategory) ? snapshot.FloorCategory : FloorCategory.None;
        _currentFloorTracked = snapshot.HasFloor && snapshot.CurrentFloorTracked;
        _anchorMicros = nowMicros;
        IsPaused = paused;

        if (snapshot.Floors == null)
        {
            return;
        }

        foreach (FloorRecord floor in snapshot.Floors)
        {
            if (!IsValidFloorRecord(floor))
            {
                continue;
            }

            _floors.Add(CopyFloor(floor));
        }
    }

    public void Advance(long nowMicros, bool paused)
    {
        if (!IsActive)
        {
            return;
        }

        long deltaMicros = nowMicros - _anchorMicros;
        if (deltaMicros < 0)
        {
            // A monotonic clock should never do this. Keep the timer usable if a
            // custom clock implementation violates the contract.
            deltaMicros = 0;
        }

        if (!IsPaused)
        {
            _totalMicros = SaturatingAdd(_totalMicros, deltaMicros);
            if (_hasFloor)
            {
                _floorMicros = SaturatingAdd(_floorMicros, deltaMicros);
            }
        }

        _anchorMicros = nowMicros;
        IsPaused = paused;
    }

    public void BeginFloor(int floorOrdinal, FloorCategory category, long nowMicros)
    {
        if (!IsActive)
        {
            return;
        }

        Advance(nowMicros, IsPaused);

        if (_hasFloor && _floorOrdinal == floorOrdinal)
        {
            return;
        }

        CloseCurrentFloor();

        _hasFloor = true;
        _floorOrdinal = floorOrdinal;
        _floorCategory = Enum.IsDefined(category) ? category : FloorCategory.None;
        _floorMicros = 0;
        _currentFloorTracked = true;
    }

    /// <summary>
    /// Makes the restored floor match the loaded RunState. A matching floor keeps
    /// its elapsed time; a missing or mismatched floor restarts at zero and is
    /// excluded from statistics so incomplete measurements are never recorded.
    /// </summary>
    public void ReconcileRestoredFloor(int expectedOrdinal, FloorCategory actualCategory, long nowMicros)
    {
        if (!IsActive)
        {
            return;
        }

        Advance(nowMicros, IsPaused);
        FloorCategory normalizedCategory = Enum.IsDefined(actualCategory) ? actualCategory : FloorCategory.None;

        if (expectedOrdinal <= 0)
        {
            _hasFloor = false;
            _floorOrdinal = 0;
            _floorCategory = FloorCategory.None;
            _floorMicros = 0;
            _currentFloorTracked = false;
            return;
        }

        if (_hasFloor && _floorOrdinal == expectedOrdinal)
        {
            _floorCategory = normalizedCategory;
            return;
        }

        _hasFloor = true;
        _floorOrdinal = expectedOrdinal;
        _floorCategory = normalizedCategory;
        _floorMicros = 0;
        _currentFloorTracked = false;
    }

    public ActiveRunSnapshot CreateActiveSnapshot()
    {
        return new ActiveRunSnapshot
        {
            SchemaVersion = ActiveRunSnapshot.CurrentSchemaVersion,
            TotalMicros = _totalMicros,
            FloorMicros = _floorMicros,
            HasFloor = _hasFloor,
            FloorOrdinal = _floorOrdinal,
            FloorCategory = _floorCategory,
            CurrentFloorTracked = _currentFloorTracked,
            StartedWithMod = StartedWithMod,
            Floors = _floors.ConvertAll(CopyFloor),
        };
    }

    public RunTimingRecord FinishRun(long nowMicros, long startTime)
    {
        if (IsActive)
        {
            Advance(nowMicros, IsPaused);
            CloseCurrentFloor();
            IsActive = false;
        }

        return new RunTimingRecord
        {
            SchemaVersion = RunTimingRecord.CurrentSchemaVersion,
            StartTime = startTime,
            TotalMicros = _totalMicros,
            Floors = _floors.ConvertAll(CopyFloor),
        };
    }

    /// <summary>
    /// Stops tracking without recording the current floor. Used when a run is
    /// saved and left, or when a multiplayer state is encountered.
    /// </summary>
    public void Deactivate()
    {
        IsActive = false;
        _hasFloor = false;
        _floorOrdinal = 0;
        _floorCategory = FloorCategory.None;
        _floorMicros = 0;
        _currentFloorTracked = false;
    }

    private void CloseCurrentFloor()
    {
        if (_hasFloor && _currentFloorTracked)
        {
            _floors.Add(new FloorRecord
            {
                SchemaVersion = FloorRecord.CurrentSchemaVersion,
                FloorOrdinal = _floorOrdinal,
                Category = _floorCategory,
                DurationMicros = Math.Max(0, _floorMicros),
            });
        }

        _hasFloor = false;
        _floorOrdinal = 0;
        _floorCategory = FloorCategory.None;
        _floorMicros = 0;
        _currentFloorTracked = false;
    }

    private void ResetState()
    {
        _floors.Clear();
        _totalMicros = 0;
        _floorMicros = 0;
        _anchorMicros = 0;
        _hasFloor = false;
        _floorOrdinal = 0;
        _floorCategory = FloorCategory.None;
        _currentFloorTracked = false;
        IsActive = false;
        IsPaused = false;
        StartedWithMod = false;
    }

    private static bool IsValidFloorRecord(FloorRecord? floor)
    {
        return floor != null
               && floor.FloorOrdinal > 0
               && Enum.IsDefined(floor.Category)
               && floor.DurationMicros >= 0;
    }

    private static FloorRecord CopyFloor(FloorRecord floor)
    {
        return new FloorRecord
        {
            SchemaVersion = floor.SchemaVersion,
            FloorOrdinal = floor.FloorOrdinal,
            Category = floor.Category,
            DurationMicros = floor.DurationMicros,
        };
    }

    private static long SaturatingAdd(long left, long right)
    {
        if (right <= 0)
        {
            return left;
        }

        return left > long.MaxValue - right ? long.MaxValue : left + right;
    }
}
