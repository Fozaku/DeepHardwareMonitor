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

public interface IHistoryStore
{
    string DatabasePath { get; }

    Task InitializeAsync(CancellationToken cancellationToken = default);

    Task RecordAsync(IReadOnlyList<SensorReading> readings, DateTimeOffset timestamp, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<HistorySensor>> GetSensorsAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<HistorySample>> GetSamplesAsync(string sensorId, DateTimeOffset from, CancellationToken cancellationToken = default);

    Task<int> PruneAsync(DateTimeOffset olderThan, CancellationToken cancellationToken = default);
}
