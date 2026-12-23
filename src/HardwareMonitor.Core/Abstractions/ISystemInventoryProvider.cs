using HardwareMonitor.Core.Domain;

namespace HardwareMonitor.Core.Abstractions;

public interface ISystemInventoryProvider
{
    string ProviderId { get; }

    string ProviderVersion { get; }

    Task<SystemInventory> ReadAsync(CancellationToken cancellationToken);
}
