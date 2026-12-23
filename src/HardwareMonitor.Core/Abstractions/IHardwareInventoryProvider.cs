using HardwareMonitor.Core.Domain;

namespace HardwareMonitor.Core.Abstractions;

/// <summary>
/// For providers that only contribute identification/inventory data and no live sensors.
/// </summary>
public interface IHardwareInventoryProvider
{
    string ProviderId { get; }

    Task<IReadOnlyList<HardwareDevice>> DiscoverAsync(CancellationToken cancellationToken);
}
