using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using HardwareMonitor.Core.Abstractions;
using HardwareMonitor.Core.Domain;

namespace HardwareMonitor.Providers.Windows;

/// <summary>
/// Reads live per-core CPU frequencies using Windows PDH Processor Information counters
/// without requiring kernel drivers or elevation.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsCpuProvider : IHardwareProvider, IDisposable
{
    public const string Id = "windows-cpu";
    public const string HardwareId = "windows-cpu:processor";

    private const uint PdhFmtDouble = 0x00000200;
    private const uint PdhMoreData = 0x800007D2;

    private readonly object _sync = new();
    private readonly ICpuIdentityProvider _identityProvider;
    private CpuIdentitySnapshot? _identity;
    private IntPtr _query = IntPtr.Zero;
    private IntPtr _perfCounter = IntPtr.Zero;
    private IntPtr _freqCounter = IntPtr.Zero;
    private bool _disposed;

    public WindowsCpuProvider(ICpuIdentityProvider? identityProvider = null)
    {
        _identityProvider = identityProvider ?? new CpuIdReader();
    }

    public string ProviderId => Id;

    public string ProviderVersion { get; } = typeof(WindowsCpuProvider).Assembly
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
                            Message = "CPU clock provider requires Windows.",
                            Timestamp = DateTimeOffset.UtcNow,
                        };
                    }

                    CloseQuery();
                    _identity = _identityProvider.ReadIdentity();

                    if (NativeMethods.PdhOpenQuery(null, IntPtr.Zero, out _query) != 0)
                    {
                        CloseQuery();
                        return new ProviderStatus
                        {
                            ProviderId = ProviderId,
                            ProviderVersion = ProviderVersion,
                            State = ProviderState.Failed,
                            Message = "Could not open system CPU performance counters.",
                            Timestamp = DateTimeOffset.UtcNow,
                        };
                    }

                    var rcPerf = NativeMethods.PdhAddEnglishCounterW(
                        _query,
                        "\\Processor Information(*)\\% Processor Performance",
                        IntPtr.Zero,
                        out _perfCounter);
                    var rcFreq = NativeMethods.PdhAddEnglishCounterW(
                        _query,
                        "\\Processor Information(*)\\Processor Frequency",
                        IntPtr.Zero,
                        out _freqCounter);

                    if (rcPerf != 0 || rcFreq != 0)
                    {
                        CloseQuery();
                        return new ProviderStatus
                        {
                            ProviderId = ProviderId,
                            ProviderVersion = ProviderVersion,
                            State = ProviderState.Failed,
                            Message = $"Could not subscribe to CPU performance counters (0x{rcPerf:X}, 0x{rcFreq:X}).",
                            Timestamp = DateTimeOffset.UtcNow,
                        };
                    }

                    // Collect an initial baseline sample so the first ReadSensorsAsync has a delta.
                    NativeMethods.PdhCollectQueryData(_query);

                    return new ProviderStatus
                    {
                        ProviderId = ProviderId,
                        ProviderVersion = ProviderVersion,
                        State = ProviderState.Ready,
                        Message = $"Live per-core CPU clocks active ({_identity.PhysicalCores} cores / {_identity.LogicalProcessors} threads)",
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
                    var identity = _identity ?? _identityProvider.ReadIdentity();

                    return
                    [
                        new HardwareDevice
                        {
                            HardwareId = HardwareId,
                            Name = $"{identity.BrandName} (Live Clock Telemetry)",
                            Category = HardwareCategory.Cpu,
                            Provider = ProviderId,
                            ProviderVersion = ProviderVersion,
                            NativeId = "pdh:processor-information",
                            Manufacturer = identity.Vendor,
                            Model = identity.BrandName,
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
                    if (_query == IntPtr.Zero)
                    {
                        throw new InvalidOperationException("WindowsCpuProvider is not initialized.");
                    }

                    var timestamp = DateTimeOffset.UtcNow;
                    var identity = _identity ?? _identityProvider.ReadIdentity();

                    NativeMethods.PdhCollectQueryData(_query);
                    var perf = ReadCounterArray(_perfCounter);
                    var freq = ReadCounterArray(_freqCounter);

                    var samples = new Dictionary<int, LogicalProcessorCounterSample>();
                    foreach (var (instance, nominalMhz) in freq)
                    {
                        if (!TryParseLogicalProcessorIndex(instance, out var logicalIndex))
                        {
                            continue;
                        }

                        var perfPercent = perf.TryGetValue(instance, out var p) ? p : 100.0;
                        samples[logicalIndex] = new LogicalProcessorCounterSample(
                            logicalIndex,
                            nominalMhz,
                            perfPercent);
                    }

                    return CpuClockMapper.MapReadings(
                        ProviderId,
                        ProviderVersion,
                        HardwareId,
                        identity,
                        samples,
                        timestamp);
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
            _perfCounter = IntPtr.Zero;
            _freqCounter = IntPtr.Zero;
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

    private static bool TryParseLogicalProcessorIndex(string instance, out int logicalIndex)
    {
        logicalIndex = -1;
        var comma = instance.IndexOf(',');
        if (comma <= 0 || comma >= instance.Length - 1)
        {
            return false;
        }

        if (!int.TryParse(instance.AsSpan(0, comma), NumberStyles.Integer, CultureInfo.InvariantCulture, out var group))
        {
            return false;
        }

        if (!int.TryParse(instance.AsSpan(comma + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out var index))
        {
            return false;
        }

        if (group < 0 || index < 0)
        {
            return false;
        }

        logicalIndex = group * 64 + index;
        return true;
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
