using HardwareMonitor.Core.Domain;

namespace HardwareMonitor.Core.Abstractions;

public sealed record HistorySample(DateTimeOffset Timestamp, double Value);

public sealed record HistorySensor(
    string SensorId,
    string Name,
    string HardwareId,
    string Unit,
    string SensorType,
    string Provider,
    DateTimeOffset LastRecorded);

public sealed record HistoryOverview(
    int SensorCount,
    int SampleCount,
    DateTimeOffset? OldestSample,
    DateTimeOffset? NewestSample,
    long DatabaseSizeBytes);

public interface IHistoryStore
{
    string DatabasePath { get; }

    Task InitializeAsync(CancellationToken cancellationToken = default);

    Task RecordAsync(IReadOnlyList<SensorReading> readings, DateTimeOffset timestamp, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<HistorySensor>> GetSensorsAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<HistorySample>> GetSamplesAsync(string sensorId, DateTimeOffset from, CancellationToken cancellationToken = default);

    Task<HistoryOverview> GetOverviewAsync(DateTimeOffset from, CancellationToken cancellationToken = default);

    Task<int> ExportCsvAsync(string destinationPath, DateTimeOffset from, string? sensorId = null, CancellationToken cancellationToken = default);

    Task BackupAsync(string destinationPath, CancellationToken cancellationToken = default);

    Task RestoreAsync(string sourcePath, CancellationToken cancellationToken = default);

    Task<int> PruneAsync(DateTimeOffset olderThan, CancellationToken cancellationToken = default);
}
