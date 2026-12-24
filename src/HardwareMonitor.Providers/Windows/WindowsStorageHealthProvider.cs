using System.Globalization;
using System.Management;
using System.Reflection;
using System.Runtime.Versioning;
using HardwareMonitor.Core.Abstractions;
using HardwareMonitor.Core.Domain;

namespace HardwareMonitor.Providers.Windows;

/// <summary>
/// Read-only storage reliability telemetry from Windows Storage WMI
/// (MSFT_PhysicalDisk and MSFT_StorageReliabilityCounter). Reliability counters
/// expose NVMe/SMART-style temperature, wear, power-on hours and error counters
/// where the device and permissions provide them; unavailable values are never
/// invented.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsStorageHealthProvider : IHardwareProvider
{
    public const string Id = ProviderNames.WindowsStorageProviderId;
    private const string StorageNamespace = "root\\Microsoft\\Windows\\Storage";

    private readonly object _sync = new();

    public string ProviderId => Id;

    public string ProviderVersion { get; } = typeof(WindowsStorageHealthProvider).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion?
        .Split('+')[0] ?? "1.0.0";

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
                        Message = "Storage health provider requires Windows.",
                        Timestamp = DateTimeOffset.UtcNow,
                    };
                }

                try
                {
                    lock (_sync)
                    {
                        var (disks, counters, counterError) = QueryStorage();
                        if (disks.Count == 0)
                        {
                            return new ProviderStatus
                            {
                                ProviderId = ProviderId,
                                ProviderVersion = ProviderVersion,
                                State = ProviderState.Unavailable,
                                Message = "No physical disks reported by Windows Storage.",
                                Timestamp = DateTimeOffset.UtcNow,
                            };
                        }

                        var message = counters.Count > 0
                            ? $"Storage health telemetry active for {disks.Count} disk(s)."
                            : $"Storage health active for {disks.Count} disk(s). Reliability counters unavailable"
                                + (string.IsNullOrWhiteSpace(counterError) ? "." : $": {counterError}");

                        return new ProviderStatus
                        {
                            ProviderId = ProviderId,
                            ProviderVersion = ProviderVersion,
                            State = ProviderState.Ready,
                            Message = message,
                            Timestamp = DateTimeOffset.UtcNow,
                        };
                    }
                }
                catch (Exception ex)
                {
                    return new ProviderStatus
                    {
                        ProviderId = ProviderId,
                        ProviderVersion = ProviderVersion,
                        State = ProviderState.Failed,
                        Message = $"Storage health query failed: {ex.Message}",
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
            {
                lock (_sync)
                {
                    var (disks, _, _) = QueryStorage();
                    return disks
                        .Select(disk => new HardwareDevice
                        {
                            HardwareId = StorageHealthMapper.HardwareId(disk.DeviceId),
                            Name = disk.Name,
                            Category = HardwareCategory.Storage,
                            Provider = ProviderId,
                            ProviderVersion = ProviderVersion,
                            Model = disk.Name,
                            NativeId = disk.DeviceId,
                        })
                        .ToList();
                }
            },
            cancellationToken);
    }

    public Task<IReadOnlyList<SensorReading>> ReadSensorsAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return Task.Run<IReadOnlyList<SensorReading>>(
            () =>
            {
                lock (_sync)
                {
                    var (disks, counters, _) = QueryStorage();
                    return StorageHealthMapper.Map(disks, counters, DateTimeOffset.UtcNow, ProviderVersion);
                }
            },
            cancellationToken);
    }

    private static (List<StorageDiskDescriptor> Disks, Dictionary<string, StorageReliabilitySnapshot> Counters, string? CounterError)
        QueryStorage()
    {
        var disks = new List<StorageDiskDescriptor>();
        foreach (var disk in Query("SELECT DeviceId, FriendlyName FROM MSFT_PhysicalDisk"))
        {
            var deviceId = Text(disk, "DeviceId");
            if (string.IsNullOrWhiteSpace(deviceId))
            {
                continue;
            }

            var name = Text(disk, "FriendlyName");
            disks.Add(new StorageDiskDescriptor(
                deviceId.Trim(),
                string.IsNullOrWhiteSpace(name) ? $"Storage device {deviceId.Trim()}" : name.Trim()));
        }

        var counters = new Dictionary<string, StorageReliabilitySnapshot>(StringComparer.OrdinalIgnoreCase);
        string? counterError = null;
        if (disks.Count > 0)
        {
            try
            {
                foreach (var item in Query(
                    "SELECT DeviceId, Temperature, Wear, PowerOnHours, ReadErrorsTotal, WriteErrorsTotal, "
                    + "ReadErrorsUncorrected, WriteErrorsUncorrected, StartStopCycleCount, LoadUnloadCycleCount "
                    + "FROM MSFT_StorageReliabilityCounter"))
                {
                    var deviceId = Text(item, "DeviceId");
                    if (string.IsNullOrWhiteSpace(deviceId))
                    {
                        continue;
                    }

                    counters[deviceId.Trim()] = new StorageReliabilitySnapshot(
                        deviceId.Trim(),
                        Number(item, "Temperature"),
                        Number(item, "Wear"),
                        Number(item, "PowerOnHours"),
                        Number(item, "ReadErrorsTotal"),
                        Number(item, "WriteErrorsTotal"),
                        Number(item, "ReadErrorsUncorrected"),
                        Number(item, "WriteErrorsUncorrected"),
                        Number(item, "StartStopCycleCount"),
                        Number(item, "LoadUnloadCycleCount"));
                }
            }
            catch (Exception ex)
            {
                counterError = ex.Message;
            }
        }

        return (disks, counters, counterError);
    }

    private static List<ManagementObject> Query(string query)
    {
        using var searcher = new ManagementObjectSearcher(StorageNamespace, query);
        using var results = searcher.Get();
        var list = new List<ManagementObject>();
        foreach (ManagementObject item in results)
        {
            list.Add(item);
        }

        return list;
    }

    private static string? Text(ManagementBaseObject obj, string property)
    {
        try
        {
            return obj[property]?.ToString();
        }
        catch
        {
            return null;
        }
    }

    private static double? Number(ManagementBaseObject obj, string property)
    {
        try
        {
            var value = obj[property];
            if (value is null)
            {
                return null;
            }

            var number = Convert.ToDouble(value, CultureInfo.InvariantCulture);
            return double.IsFinite(number) ? number : null;
        }
        catch
        {
            return null;
        }
    }
}
