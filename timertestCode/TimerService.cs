using System.Text.Json;
using BaseLib.Patches.Saves;
using HarmonyLib;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Runs.History;
using MegaCrit.Sts2.Core.Saves;
using Godot;
using timertest.Config;
using timertest.timertestCode.Persistence;
using timertest.timertestCode.Timing;

namespace timertest.timertestCode.Game;

public readonly record struct TimerViewState(
    bool IsActive,
    long TotalMicros,
    long FloorMicros,
    bool HasFloor,
    FloorCategory FloorCategory,
    bool IsPaused)
{
    public static readonly TimerViewState Inactive =
        new(false, 0, 0, false, FloorCategory.None, false);
}

/// <summary>
/// Connects the pure timing core to the running game: RunState lifecycle events,
/// pause changes, run-save persistence, and per-run history records.
/// </summary>
public sealed class TimerService
{
    public const string SaveDataId = "timertest.floor_timer.v1";
    private const string LegacyModId = "timertest";
    private const long MicrosPerSecond = 1_000_000L;

    private static readonly Func<RunManager, RunState?> StateGetter =
        (Func<RunManager, RunState?>)AccessTools.PropertyGetter(typeof(RunManager), "State")
            .CreateDelegate(typeof(Func<RunManager, RunState?>));

    private static readonly Lazy<TimerService> LazyInstance =
        new(() => new TimerService(new StopwatchTimerClock()));

    private readonly ITimerClock _clock;
    private readonly RunTimerCore _core = new();
    private readonly Dictionary<IRunState, ActiveRunSnapshot> _pendingImports =
        new(ReferenceEqualityComparer.Instance);
    private readonly HashSet<string> _loggedErrors = new();
    private readonly object _errorLogLock = new();

    private RunState? _boundState;
    private RunState? _endedState;
    private bool _eligible;
    private bool _ineligibleWarningLogged;
    private bool _multiplayerNoticeLogged;
    private bool _runEventsAttached;

    private TimerService(ITimerClock clock)
    {
        _clock = clock;
    }

    public static TimerService Instance => LazyInstance.Value;

    private static RunState? CurrentState => StateGetter(RunManager.Instance);

    public void RegisterSaveData()
    {
        bool registered = ExtendedSaveTypes.RegisterSavedValue<IRunState, string>(
            SaveDataId,
            state => ExportForState(state),
            (state, json) => ImportForState(state, json),
            (value, writer) => writer.WriteString(value),
            reader => reader.ReadString());

        if (!registered)
        {
            MainFile.Logger.Error("Could not register active-run timer save data; floor toggle times will not survive save and quit.");
        }
    }

    /// <summary>
    /// BaseLib serializes registered extended run data into packets as soon as any
    /// gameplay-affecting mod that depends on BaseLib is loaded. In that setup a peer
    /// without TimerPlus could not parse our extra field, so keep the network format untouched.
    /// Singleplayer with only non-gameplay mods keeps the existing save-and-quit restoration.
    /// </summary>
    public static bool ShouldRegisterExtendedSaveData()
    {
        try
        {
            IEnumerable<ModSaveImpact> impacts = ModManager.Mods.Select(CreateModSaveImpact);
            return SaveCompatibilityPolicy.CanRegisterExtendedSaveData(impacts);
        }
        catch (Exception ex)
        {
            MainFile.Logger.Warn($"Could not inspect loaded mods; skipping active-run timer save data for network safety: {ex.Message}");
            return false;
        }
    }

    private static ModSaveImpact CreateModSaveImpact(Mod mod)
    {
        ModManifest? manifest = mod.manifest;
        bool mayLoad = mod.state is ModLoadState.None or ModLoadState.Loaded;
        bool dependsOnBaseLib = manifest?.dependencies?.Any(
            dependency => string.Equals(dependency.id, "BaseLib", StringComparison.OrdinalIgnoreCase)) == true;
        return new ModSaveImpact(manifest?.affectsGameplay ?? true, dependsOnBaseLib, mayLoad);
    }

    public void AttachToRunEvents()
    {
        if (_runEventsAttached)
        {
            return;
        }

        _runEventsAttached = true;
        RunManager.Instance.RunStarted += OnRunStarted;
    }

    public void OnRunStarted(RunState state)
    {
        try
        {
            long now = _clock.NowMicros;
            RunManager manager = RunManager.Instance;
            EnsureBound(state, now);
            if (_eligible && ReferenceEquals(_boundState, state) && _core.IsActive)
            {
                _core.Advance(now, IsTimerPaused(state, manager));
            }
        }
        catch (Exception ex)
        {
            LogErrorOnce("run-started", "Failed to initialize floor timer on run start", ex);
        }
    }

    /// <summary>
    /// Flushes elapsed time up to this instant. Called on pause transitions
    /// so the exact boundary is not lost between frames.
    /// </summary>
    public void SyncNow()
    {
        try
        {
            SyncAt(_clock.NowMicros);
        }
        catch (Exception ex)
        {
            LogErrorOnce("sync", "Failed to update floor timer", ex);
        }
    }

    public TimerViewState GetView()
    {
        try
        {
            long now = _clock.NowMicros;
            SyncAt(now);
            if (!_eligible || _boundState == null || !_core.IsActive)
            {
                return TimerViewState.Inactive;
            }

            return new TimerViewState(
                true,
                _core.TotalMicros,
                _core.CurrentFloorMicros,
                _core.HasFloor,
                _core.CurrentFloorCategory,
                _core.IsPaused);
        }
        catch (Exception ex)
        {
            LogErrorOnce("view", "Failed to read floor timer view", ex);
            return TimerViewState.Inactive;
        }
    }

    public void OnFloorStarting(RunState state, RoomType initialRoomType)
    {
        try
        {
            RunManager manager = RunManager.Instance;
            if (CurrentState != null && !ReferenceEquals(CurrentState, state))
            {
                return;
            }

            if (ReferenceEquals(state, _endedState))
            {
                return;
            }

            long now = _clock.NowMicros;
            EnsureBound(state, now);
            if (!_eligible || !_core.IsActive || !ReferenceEquals(_boundState, state))
            {
                return;
            }

            _core.Advance(now, IsTimerPaused(state, manager));
            _core.BeginFloor(state.TotalFloor + 1, FloorClassifier.Classify(initialRoomType), now);
        }
        catch (Exception ex)
        {
            LogErrorOnce("floor-start", "Failed to start floor timer", ex);
        }
    }

    public void OnRunHistorySaving(RunHistory history)
    {
        try
        {
            RunManager manager = RunManager.Instance;
            RunState? state = CurrentState;
            if (state == null)
            {
                _core.Deactivate();
                _boundState = null;
                _eligible = false;
                return;
            }

            if (ReferenceEquals(state, _endedState))
            {
                return;
            }

            long now = _clock.NowMicros;
            EnsureBound(state, now);
            if (!_eligible || !_core.IsActive || !ReferenceEquals(_boundState, state))
            {
                _endedState = state;
                _boundState = null;
                _eligible = false;
                return;
            }

            _core.Advance(now, IsTimerPaused(state, manager));
            RunTimingRecord record = _core.FinishRun(now, history.StartTime);
            _boundState = null;
            _endedState = state;
            _eligible = false;

            if (!TimerConfig.HistoryEnabled)
            {
                return;
            }

            string? directory = ResolveHistoryDirectory(MainFile.ModId);
            if (directory == null)
            {
                MainFile.Logger.Warn("Could not resolve the profile directory; floor timing history was not saved for this run.");
                return;
            }

            RunTimingHistoryStore.Save(directory, record);
            int recordedFloors = record.Floors?.Count ?? 0;
            MainFile.Logger.Info($"Saved floor timing for run {record.StartTime}: {recordedFloors} floor(s), " +
                                 $"{DurationFormatter.FormatDuration(record.TotalMicros, showHundredths: false)} total.");
        }
        catch (Exception ex)
        {
            LogErrorOnce("history-save", "Failed to save floor timing history", ex);
        }
    }

    public RunTimingRecord? LoadHistoryRecord(long startTime)
    {
        try
        {
            string? directory = ResolveHistoryDirectory(MainFile.ModId);
            if (directory == null)
            {
                return null;
            }

            HistoryLoadResult result = RunTimingHistoryStore.Load(directory, startTime);
            if (result.Status == HistoryLoadStatus.Loaded)
            {
                return result.Record;
            }
            if (result.Status == HistoryLoadStatus.Invalid)
            {
                MainFile.Logger.Warn($"Ignoring invalid floor timing record {startTime}: {result.Error}");
            }

            // Records created before the mod id was renamed to TimerPlus live under the
            // old sidecar directory. Read them as a fallback without moving or rewriting files.
            string? legacyDirectory = ResolveHistoryDirectory(LegacyModId);
            if (legacyDirectory == null
                || string.Equals(legacyDirectory, directory, StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            HistoryLoadResult legacyResult = RunTimingHistoryStore.Load(legacyDirectory, startTime);
            if (legacyResult.Status == HistoryLoadStatus.Invalid && result.Status != HistoryLoadStatus.Invalid)
            {
                MainFile.Logger.Warn($"Ignoring invalid legacy floor timing record {startTime}: {legacyResult.Error}");
            }

            return legacyResult.Status == HistoryLoadStatus.Loaded ? legacyResult.Record : null;
        }
        catch (Exception ex)
        {
            LogErrorOnce("history-load", "Failed to load floor timing history", ex);
            return null;
        }
    }

    private string? ExportForState(IRunState state)
    {
        try
        {
            if (state is not RunState runState)
            {
                return null;
            }

            RunManager manager = RunManager.Instance;
            if (CurrentState != null && !ReferenceEquals(CurrentState, state))
            {
                return null;
            }

            if (ReferenceEquals(runState, _endedState))
            {
                return null;
            }

            long now = _clock.NowMicros;
            EnsureBound(runState, now);
            if (!_eligible || !_core.IsActive || !ReferenceEquals(_boundState, runState))
            {
                return null;
            }

            _core.Advance(now, IsTimerPaused(runState, manager));
            ActiveRunSnapshot snapshot = _core.CreateActiveSnapshot();
            return TimingJson.Serialize(snapshot);
        }
        catch (Exception ex)
        {
            LogErrorOnce("save-data-export", "Failed to serialize floor timer state", ex);
            return null;
        }
    }

    private void ImportForState(IRunState state, string? json)
    {
        try
        {
            if (state == null || string.IsNullOrWhiteSpace(json))
            {
                return;
            }

            ActiveRunSnapshot? snapshot;
            try
            {
                snapshot = TimingJson.Deserialize<ActiveRunSnapshot>(json);
            }
            catch (JsonException ex)
            {
                MainFile.Logger.Warn($"Ignoring unreadable floor timer save data: {ex.Message}");
                return;
            }

            if (snapshot == null)
            {
                return;
            }

            if (snapshot.SchemaVersion != ActiveRunSnapshot.CurrentSchemaVersion)
            {
                MainFile.Logger.Warn(
                    $"Ignoring floor timer save data with unsupported schema version {snapshot.SchemaVersion}.");
                return;
            }

            _pendingImports[state] = snapshot;
        }
        catch (Exception ex)
        {
            LogErrorOnce("save-data-import", "Failed to deserialize floor timer state", ex);
        }
    }

    private void SyncAt(long now)
    {
        RunManager manager = RunManager.Instance;
        RunState? state = CurrentState;
        if (state == null)
        {
            if (_core.IsActive || _boundState != null)
            {
                _core.Deactivate();
                _boundState = null;
                _eligible = false;
            }
            _endedState = null;
            return;
        }

        if (ReferenceEquals(state, _endedState))
        {
            return;
        }

        if (_endedState != null)
        {
            _endedState = null;
        }

        EnsureBound(state, now);
        if (!_eligible || _core.IsActive == false || !ReferenceEquals(_boundState, state))
        {
            return;
        }

        _core.Advance(now, IsTimerPaused(state, manager));
    }

    private static bool IsTimerPaused(RunState state, RunManager manager)
    {
        return TimerPausePolicy.ShouldFreeze(state.Players?.Count ?? 0, manager.IsPaused);
    }

    private void EnsureBound(RunState state, long now)
    {
        if (ReferenceEquals(state, _endedState))
        {
            return;
        }

        if (ReferenceEquals(_boundState, state) && _core.IsActive)
        {
            return;
        }

        _boundState = state;
        _pendingImports.Remove(state, out ActiveRunSnapshot? imported);
        int playerCount = state.Players?.Count ?? 0;
        _eligible = playerCount > 0;

        if (!_eligible)
        {
            _core.Deactivate();
            if (!_ineligibleWarningLogged)
            {
                _ineligibleWarningLogged = true;
                MainFile.Logger.Warn("Floor timer has no local players and is inactive for this run.");
            }
            return;
        }

        if (playerCount > 1 && !_multiplayerNoticeLogged)
        {
            _multiplayerNoticeLogged = true;
            MainFile.Logger.Info($"Floor timer runs locally for {playerCount} players in multiplayer; timings are not synchronized between players.");
        }

        RunManager manager = RunManager.Instance;
        bool paused = IsTimerPaused(state, manager);

        if (imported != null)
        {
            _core.RestoreRun(imported, now, paused);
            _core.ReconcileRestoredFloor(state.TotalFloor, ClassifyStateFloor(state), now);
            MainFile.Logger.Info($"Restored floor timer for run at floor {state.TotalFloor} " +
                                 $"({_core.CompletedFloors.Count} completed floors).");
            return;
        }

        if (state.TotalFloor == 0)
        {
            _core.StartNewRun(now);
            _core.Advance(now, paused);
            return;
        }

        long legacyTotalMicros = Math.Max(0, manager.RunTime) * MicrosPerSecond;
        _core.StartLegacyRun(legacyTotalMicros, now, paused);
        _core.ReconcileRestoredFloor(state.TotalFloor, ClassifyStateFloor(state), now);
        MainFile.Logger.Info($"Resumed a run without saved floor timer data; total time seeded from the native timer " +
                             $"and the current floor is excluded from statistics until the next floor.");
    }

    private static FloorCategory ClassifyStateFloor(RunState state)
    {
        MapPointHistoryEntry? entry = state.CurrentMapPointHistoryEntry;
        if (entry == null || entry.Rooms.Count == 0)
        {
            return FloorCategory.None;
        }

        return FloorClassifier.Classify(entry.Rooms[0].RoomType);
    }

    private static string? ResolveHistoryDirectory(string modId)
    {
        SaveManager saveManager = SaveManager.Instance;
        if (!saveManager.IsProfileInitialized)
        {
            return null;
        }

        string profileBase = UserDataPathProvider.GetProfileScopedBasePath(saveManager.CurrentProfileId);
        string globalProfileBase = ProjectSettings.GlobalizePath(profileBase);
        if (string.IsNullOrWhiteSpace(globalProfileBase))
        {
            return null;
        }

        return Path.Combine(globalProfileBase, modId, "history");
    }

    private void LogErrorOnce(string key, string message, Exception ex)
    {
        lock (_errorLogLock)
        {
            if (!_loggedErrors.Add(key))
            {
                return;
            }
        }

        MainFile.Logger.Error($"{message}: {ex}");
    }
}
