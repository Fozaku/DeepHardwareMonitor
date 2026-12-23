using HardwareMonitor.Core.Domain;

namespace HardwareMonitor.Core.Abstractions;

/// <summary>
/// Contract for hardware sensor providers. Provider-specific types must never leak
/// beyond implementations of this interface.
/// </summary>
public interface IHardwareProvider
{
    string ProviderId { get; }

    string ProviderVersion { get; }

    Task<ProviderStatus> InitializeAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<HardwareDevice>> DiscoverAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<SensorReading>> ReadSensorsAsync(CancellationToken cancellationToken);
}
