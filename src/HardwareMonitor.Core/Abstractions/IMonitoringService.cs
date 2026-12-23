using HardwareMonitor.Core.Domain;

namespace HardwareMonitor.Core.Abstractions;

/// <summary>
/// Application-facing monitoring facade consumed by the UI.
/// </summary>
public interface IMonitoringService
{
    IReadOnlyList<ProviderStatus> ProviderStatuses { get; }

    IReadOnlyList<HardwareDevice> Devices { get; }

    IReadOnlyList<SensorReading> LatestReadings { get; }

    DateTimeOffset? LastUpdated { get; }

    event EventHandler? StateUpdated;

    Task InitializeAsync(CancellationToken cancellationToken = default);

    Task RefreshAsync(CancellationToken cancellationToken = default);
}
