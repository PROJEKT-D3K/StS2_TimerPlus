using System.Text;
using System.Text.Json;
using timertest.timertestCode.Timing;

namespace timertest.timertestCode.Persistence;

public enum HistoryLoadStatus
{
    Loaded,
    NotFound,
    Invalid,
}

public readonly record struct HistoryLoadResult(HistoryLoadStatus Status, RunTimingRecord? Record, string? Error);

public static class RunTimingHistoryStore
{
    public static string GetFilePath(string directory, long startTime)
    {
        return Path.Combine(directory, $"{startTime.ToString("D", System.Globalization.CultureInfo.InvariantCulture)}.json");
    }

    public static void Save(string directory, RunTimingRecord record)
    {
        if (record.StartTime <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(record), "StartTime must be positive.");
        }

        Directory.CreateDirectory(directory);
        string path = GetFilePath(directory, record.StartTime);
        string temporaryPath = path + ".tmp";
        string json = TimingJson.Serialize(record, indented: true);

        try
        {
            File.WriteAllText(temporaryPath, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            File.Move(temporaryPath, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                try
                {
                    File.Delete(temporaryPath);
                }
                catch
                {
                    // The primary write result is already known; temporary cleanup is best effort.
                }
            }
        }
    }

    public static HistoryLoadResult Load(string directory, long startTime)
    {
        if (startTime <= 0)
        {
            return new HistoryLoadResult(HistoryLoadStatus.NotFound, null, null);
        }

        string path = GetFilePath(directory, startTime);
        if (!File.Exists(path))
        {
            return new HistoryLoadResult(HistoryLoadStatus.NotFound, null, null);
        }

        try
        {
            string json = File.ReadAllText(path, Encoding.UTF8);
            RunTimingRecord? record = TimingJson.Deserialize<RunTimingRecord>(json);
            if (record == null)
            {
                return new HistoryLoadResult(HistoryLoadStatus.Invalid, null, "The timing record is empty.");
            }

            if (record.SchemaVersion != RunTimingRecord.CurrentSchemaVersion)
            {
                return new HistoryLoadResult(
                    HistoryLoadStatus.Invalid,
                    null,
                    $"Unsupported timing schema version {record.SchemaVersion}.");
            }

            if (record.StartTime != startTime)
            {
                return new HistoryLoadResult(
                    HistoryLoadStatus.Invalid,
                    null,
                    $"Timing record StartTime {record.StartTime} does not match {startTime}.");
            }

            if (record.Floors == null)
            {
                record.Floors = new List<FloorRecord>();
            }

            return new HistoryLoadResult(HistoryLoadStatus.Loaded, record, null);
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return new HistoryLoadResult(HistoryLoadStatus.Invalid, null, ex.Message);
        }
    }
}
