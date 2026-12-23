using System.Reflection;
using HardwareMonitor.Core.Abstractions;
using HardwareMonitor.Core.Domain;

namespace HardwareMonitor.Providers.Windows;

/// <summary>
/// Windows-native physical and commit memory provider. Uses only documented,
/// non-elevated OS APIs and never estimates values the OS does not report.
/// </summary>
public sealed class WindowsMemoryProvider : IHardwareProvider
{
    public const string Id = "windows-memory";

    public string ProviderId => Id;

    public string ProviderVersion { get; } = ResolveVersion(typeof(WindowsMemoryProvider).Assembly);

    public Task<ProviderStatus> InitializeAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return Task.Run(
            () =>
            {
                if (!OperatingSystem.IsWindows())
                {
                    return new ProviderStatus
                    {
                        ProviderId = ProviderId,
                        ProviderVersion = ProviderVersion,
                        State = ProviderState.Unavailable,
                        Message = "System memory provider requires Windows.",
                        Timestamp = DateTimeOffset.UtcNow,
                    };
                }

                try
                {
                    var snapshot = MemoryStatusReader.Read();
                    return new ProviderStatus
                    {
                        ProviderId = ProviderId,
                        ProviderVersion = ProviderVersion,
                        State = ProviderState.Ready,
                        Message = $"System memory status available ({snapshot.TotalPhysicalBytes / (1024d * 1024 * 1024):0.##} GB physical)",
                        Timestamp = DateTimeOffset.UtcNow,
                    };
                }
                catch (Exception ex)
                {
                    return new ProviderStatus
                    {
                        ProviderId = ProviderId,
                        ProviderVersion = ProviderVersion,
                        State = ProviderState.Failed,
                        Message = $"System memory status failed: {ex.Message}",
                        Timestamp = DateTimeOffset.UtcNow,
                    };
                }
            },
            cancellationToken);
    }

    public Task<IReadOnlyList<HardwareDevice>> DiscoverAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return Task.Run<IReadOnlyList<HardwareDevice>>(
            () =>
            [
                new HardwareDevice
                {
                    HardwareId = MemorySensorMapper.HardwareId,
                    Name = MemorySensorMapper.HardwareName,
                    Category = HardwareCategory.Memory,
                    Provider = ProviderId,
                    ProviderVersion = ProviderVersion,
                    NativeId = "GlobalMemoryStatusEx",
                },
            ],
            cancellationToken);
    }

    public Task<IReadOnlyList<SensorReading>> ReadSensorsAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return Task.Run<IReadOnlyList<SensorReading>>(
            () =>
            {
                var snapshot = MemoryStatusReader.Read();
                return MemorySensorMapper.Map(snapshot, DateTimeOffset.UtcNow, ProviderId, ProviderVersion);
            },
            cancellationToken);
    }

    private static string ResolveVersion(Assembly assembly)
    {
        var informational = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (!string.IsNullOrWhiteSpace(informational))
        {
            return informational.Split('+')[0];
        }

        return assembly.GetName().Version?.ToString() ?? "unknown";
    }
}
