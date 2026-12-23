using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using HardwareMonitor.Core.Abstractions;
using HardwareMonitor.Core.Domain;

namespace HardwareMonitor.Providers.Windows;

/// <summary>
/// Reads firmware/ACPI thermal-zone temperatures through Windows PDH without
/// elevation or a kernel driver. Values are system-level zones, not per-core
/// CPU die temperatures; the provider reports that distinction in its metadata.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsThermalProvider : IHardwareProvider, IDisposable
{
    public const string Id = "windows-thermal";

    private const uint PdhFmtDouble = 0x00000200;
    private const uint PdhMoreData = 0x800007D2;
    private const string TemperatureCounterPath = "\\Thermal Zone Information(*)\\Temperature";

    private readonly object _sync = new();
    private IntPtr _query = IntPtr.Zero;
    private IntPtr _counter = IntPtr.Zero;
    private IReadOnlyList<string> _zones = [];
    private bool _disposed;

    public string ProviderId => Id;

    public string ProviderVersion { get; } = typeof(WindowsThermalProvider).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion?
        .Split('+')[0] ?? "1.0.0";

    public Task<ProviderStatus> InitializeAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return Task.Run(
            () =>
            {
                lock (_sync)
                {
                    ObjectDisposedException.ThrowIf(_disposed, this);

                    if (!OperatingSystem.IsWindows())
                    {
                        return new ProviderStatus
                        {
                            ProviderId = ProviderId,
                            ProviderVersion = ProviderVersion,
                            State = ProviderState.Unavailable,
                            Message = "System thermal-zone provider requires Windows.",
                            Timestamp = DateTimeOffset.UtcNow,
                        };
                    }

                    CloseQuery();

                    if (NativeMethods.PdhOpenQuery(null, IntPtr.Zero, out _query) != 0)
                    {
                        CloseQuery();
                        return new ProviderStatus
                        {
                            ProviderId = ProviderId,
                            ProviderVersion = ProviderVersion,
                            State = ProviderState.Failed,
                            Message = "Could not open system performance counters.",
                            Timestamp = DateTimeOffset.UtcNow,
                        };
                    }

                    var rc = NativeMethods.PdhAddEnglishCounterW(
                        _query,
                        TemperatureCounterPath,
                        IntPtr.Zero,
                        out _counter);
                    if (rc != 0)
                    {
                        CloseQuery();
                        return new ProviderStatus
                        {
                            ProviderId = ProviderId,
                            ProviderVersion = ProviderVersion,
                            State = ProviderState.Unavailable,
                            Message = $"System thermal-zone counter is not available on this system (0x{rc:X}).",
                            Timestamp = DateTimeOffset.UtcNow,
                        };
                    }

                    // Collect two quick baseline samples so instantaneous counters have data.
                    NativeMethods.PdhCollectQueryData(_query);
                    Thread.Sleep(60);
                    NativeMethods.PdhCollectQueryData(_query);
                    _zones = ReadCounterArray(_counter).Keys
                        .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
                        .ToArray();

                    if (_zones.Count == 0)
                    {
                        CloseQuery();
                        return new ProviderStatus
                        {
                            ProviderId = ProviderId,
                            ProviderVersion = ProviderVersion,
                            State = ProviderState.Unavailable,
                            Message = "No system thermal zones were exposed on this system.",
                            Timestamp = DateTimeOffset.UtcNow,
                        };
                    }

                    return new ProviderStatus
                    {
                        ProviderId = ProviderId,
                        ProviderVersion = ProviderVersion,
                        State = ProviderState.Ready,
                        Message = $"System thermal zones active ({_zones.Count} zone{(_zones.Count == 1 ? string.Empty : "s")}; system-level, not per-core)",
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
                    ObjectDisposedException.ThrowIf(_disposed, this);
                    if (_zones.Count == 0)
                    {
                        return [];
                    }

                    return
                    [
                        new HardwareDevice
                        {
                            HardwareId = ThermalZoneMapper.HardwareId,
                            Name = ThermalZoneMapper.HardwareName,
                            Category = HardwareCategory.Cpu,
                            Provider = ProviderId,
                            ProviderVersion = ProviderVersion,
                            NativeId = "pdh:thermal-zone-information",
                            Manufacturer = "System Firmware",
                            Model = "Thermal Zone",
                        },
                    ];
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
                    ObjectDisposedException.ThrowIf(_disposed, this);
                    if (_query == IntPtr.Zero || _zones.Count == 0)
                    {
                        throw new InvalidOperationException("WindowsThermalProvider is not initialized.");
                    }

                    NativeMethods.PdhCollectQueryData(_query);
                    var samples = ReadCounterArray(_counter);
                    return ThermalZoneMapper.MapReadings(
                        ProviderId,
                        ProviderVersion,
                        _zones,
                        samples,
                        DateTimeOffset.UtcNow);
                }
            },
            cancellationToken);
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            CloseQuery();
        }
    }

    private void CloseQuery()
    {
        if (_query != IntPtr.Zero)
        {
            NativeMethods.PdhCloseQuery(_query);
            _query = IntPtr.Zero;
            _counter = IntPtr.Zero;
        }
    }

    private static Dictionary<string, double> ReadCounterArray(IntPtr counter)
    {
        var result = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        if (counter == IntPtr.Zero)
        {
            return result;
        }

        var bufferSize = 0;
        var itemCount = 0;
        var rc = NativeMethods.PdhGetFormattedCounterArrayW(counter, PdhFmtDouble, ref bufferSize, ref itemCount, IntPtr.Zero);
        if (rc != PdhMoreData && rc != 0)
        {
            return result;
        }

        if (bufferSize <= 0)
        {
            return result;
        }

        var buffer = Marshal.AllocHGlobal(bufferSize);
        try
        {
            rc = NativeMethods.PdhGetFormattedCounterArrayW(counter, PdhFmtDouble, ref bufferSize, ref itemCount, buffer);
            if (rc != 0)
            {
                return result;
            }

            var itemSize = Marshal.SizeOf<PdhFmtCounterValueItem>();
            for (var i = 0; i < itemCount; i++)
            {
                var item = Marshal.PtrToStructure<PdhFmtCounterValueItem>(buffer + i * itemSize);
                if (item.CStatus != 0)
                {
                    continue;
                }

                var name = Marshal.PtrToStringUni(item.SzName);
                if (!string.IsNullOrWhiteSpace(name) && double.IsFinite(item.DoubleValue))
                {
                    result[name] = item.DoubleValue;
                }
            }
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }

        return result;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PdhFmtCounterValueItem
    {
        public IntPtr SzName;
        public uint CStatus;
        public uint Padding;
        public double DoubleValue;
    }

    private static class NativeMethods
    {
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
        public static extern uint PdhOpenQuery(string? szDataSource, IntPtr dwUserData, out IntPtr phQuery);

        [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
        public static extern uint PdhAddEnglishCounterW(IntPtr hQuery, string szFullCounterPath, IntPtr dwUserData, out IntPtr phCounter);

        [DllImport("pdh.dll")]
        public static extern uint PdhCollectQueryData(IntPtr hQuery);

        [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
        public static extern uint PdhGetFormattedCounterArrayW(
            IntPtr hCounter,
            uint dwFormat,
            ref int lpdwBufferSize,
            ref int lpdwItemCount,
            IntPtr itemBuffer);

        [DllImport("pdh.dll")]
        public static extern uint PdhCloseQuery(IntPtr hQuery);
    }
}
