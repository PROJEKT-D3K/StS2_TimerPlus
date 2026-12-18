using System.Text.Json.Serialization;

namespace timertest.timertestCode.Timing;

public sealed class FloorRecord
{
    public const int CurrentSchemaVersion = 1;

    [JsonPropertyName("schema_version")]
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    [JsonPropertyName("floor_ordinal")]
    public int FloorOrdinal { get; set; }

    [JsonPropertyName("category")]
    public FloorCategory Category { get; set; }

    [JsonPropertyName("duration_micros")]
    public long DurationMicros { get; set; }
}

public sealed class ActiveRunSnapshot
{
    public const int CurrentSchemaVersion = 1;

    [JsonPropertyName("schema_version")]
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    [JsonPropertyName("total_micros")]
    public long TotalMicros { get; set; }

    [JsonPropertyName("floor_micros")]
    public long FloorMicros { get; set; }

    [JsonPropertyName("has_floor")]
    public bool HasFloor { get; set; }

    [JsonPropertyName("floor_ordinal")]
    public int FloorOrdinal { get; set; }

    [JsonPropertyName("floor_category")]
    public FloorCategory FloorCategory { get; set; }

    [JsonPropertyName("current_floor_tracked")]
    public bool CurrentFloorTracked { get; set; }

    [JsonPropertyName("started_with_mod")]
    public bool StartedWithMod { get; set; } = true;

    [JsonPropertyName("floors")]
    public List<FloorRecord>? Floors { get; set; } = new();
}

public sealed class RunTimingRecord
{
    public const int CurrentSchemaVersion = 1;

    [JsonPropertyName("schema_version")]
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    [JsonPropertyName("start_time")]
    public long StartTime { get; set; }

    [JsonPropertyName("total_micros")]
    public long TotalMicros { get; set; }

    [JsonPropertyName("floors")]
    public List<FloorRecord>? Floors { get; set; } = new();
}
