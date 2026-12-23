using System.Reflection;
using System.Runtime.InteropServices;
using HardwareMonitor.Core.Abstractions;
using HardwareMonitor.Core.Domain;
using LibreHardwareMonitor.Hardware;

namespace HardwareMonitor.Providers.LibreHardwareMonitor;

/// <summary>
/// Isolated adapter around LibreHardwareMonitor. LHM types stay inside this project;
/// the rest of the application only sees Core domain models.
/// </summary>
public sealed class LibreHardwareMonitorProvider : IHardwareProvider, IDisposable
{
    public const string Id = ProviderNames.CoreProviderId;

    private readonly object _sync = new();
    private Computer? _computer;
    private bool _disposed;
    private bool _pawnIoInstalled;
    private bool _pawnIoAccessible;
    private string? _pawnIoVersion;

    public string ProviderId => Id;

    public string ProviderVersion { get; } = ResolveVersion(typeof(Computer).Assembly);

    public static (bool IsInstalled, string? Version) GetPawnIoStatus()
    {
        try
        {
            var pawnType = typeof(Computer).Assembly.GetType("LibreHardwareMonitor.PawnIo.PawnIo");
            if (pawnType is null)
            {
                return (false, null);
            }

            var isInstalled = pawnType.GetProperty("IsInstalled", BindingFlags.Public | BindingFlags.Static)
                ?.GetValue(null) as bool? ?? false;
            var version = pawnType.GetProperty("Version", BindingFlags.Public | BindingFlags.Static)
                ?.GetValue(null)?.ToString();
            return (isInstalled, string.IsNullOrWhiteSpace(version) ? null : version);
        }
        catch
        {
            return (false, null);
        }
    }

    /// <summary>
    /// PawnIO exposes CPU MSR access only through a device whose ACL requires
    /// administrator access on current Windows installs. Installed does not mean
    /// usable by a standard-user process, so probe an actual read-only handle.
    /// </summary>
    public static bool CanAccessPawnIoDevice()
    {
        if (!OperatingSystem.IsWindows())
        {
            return false;
        }

        var handle = CreateFileW(
            @"\\.\PawnIO",
            0x80000000, // GENERIC_READ
            0x00000001 | 0x00000002, // FILE_SHARE_READ | FILE_SHARE_WRITE
            IntPtr.Zero,
            3, // OPEN_EXISTING
            0,
            IntPtr.Zero);
        if (handle == new IntPtr(-1))
        {
            return false;
        }

        CloseHandle(handle);
        return true;
    }

    public Task<ProviderStatus> InitializeAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return Task.Run(
            () =>
            {
                lock (_sync)
                {
                    ObjectDisposedException.ThrowIf(_disposed, this);

                    try
                    {
                        _computer?.Close();
                        _computer = null;

                        (_pawnIoInstalled, _pawnIoVersion) = GetPawnIoStatus();
                        _pawnIoAccessible = _pawnIoInstalled && CanAccessPawnIoDevice();

                        var computer = new Computer
                        {
                            IsCpuEnabled = true,
                            IsGpuEnabled = true,
                            IsMotherboardEnabled = true,
                            IsMemoryEnabled = true,
                            IsStorageEnabled = true,
                            IsBatteryEnabled = true,
                            IsControllerEnabled = true,
                        };

                        computer.Open();
                        _computer = computer;

                        var message = _pawnIoAccessible
                            ? "Deep Hardware Monitor sensor core initialized with full CPU sensor access."
                            : _pawnIoInstalled
                                ? "Deep Hardware Monitor sensor core initialized. Detailed CPU sensors require administrator access."
                                : "Deep Hardware Monitor sensor core initialized. Some CPU telemetry is not available in this environment.";

                        return new ProviderStatus
                        {
                            ProviderId = ProviderId,
                            ProviderVersion = ProviderVersion,
                            State = ProviderState.Ready,
                            Message = message,
                            Timestamp = DateTimeOffset.UtcNow,
                        };
                    }
                    catch (Exception ex)
                    {
                        _computer = null;
                        return new ProviderStatus
                        {
                            ProviderId = ProviderId,
                            ProviderVersion = ProviderVersion,
                            State = ProviderState.Failed,
                            Message = $"Deep Hardware Monitor sensor core failed to initialize: {ex.Message}",
                            Timestamp = DateTimeOffset.UtcNow,
                        };
                    }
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
                    var computer = GetOpenComputer();
                    var devices = new List<HardwareDevice>();
                    foreach (var hardware in computer.Hardware)
                    {
                        AddDevices(hardware, parentId: null, devices);
                    }

                    return devices;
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
                    var computer = GetOpenComputer();
                    var timestamp = DateTimeOffset.UtcNow;
                    var readings = new List<SensorReading>();
                    foreach (var hardware in computer.Hardware)
                    {
                        ReadHardware(hardware, timestamp, readings);
                    }

                    return readings;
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
            _computer?.Close();
            _computer = null;
        }
    }

    private Computer GetOpenComputer()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return _computer ?? throw new InvalidOperationException("Deep Hardware Monitor sensor core is not initialized.");
    }

    private void AddDevices(IHardware hardware, string? parentId, List<HardwareDevice> devices)
    {
        var hardwareId = $"{ProviderId}:{hardware.Identifier}";
        devices.Add(new HardwareDevice
        {
            HardwareId = hardwareId,
            Name = hardware.Name,
            Category = MapCategory(hardware.HardwareType),
            Provider = ProviderId,
            ProviderVersion = ProviderVersion,
            NativeId = hardware.Identifier.ToString(),
            ParentHardwareId = parentId,
        });

        foreach (var subHardware in hardware.SubHardware)
        {
            AddDevices(subHardware, hardwareId, devices);
        }
    }

    private void ReadHardware(IHardware hardware, DateTimeOffset timestamp, List<SensorReading> readings)
    {
        var hardwareId = $"{ProviderId}:{hardware.Identifier}";

        try
        {
            // LHM requires Update() on each hardware node to poll current values.
            hardware.Update();
        }
        catch
        {
            // Individual hardware update errors surface through missing/exception sensor reads.
        }

        var sensors = hardware.Sensors;
        var hardwareType = hardware.HardwareType;
        for (var index = 0; index < sensors.Length; index++)
        {
            readings.Add(CreateReading(hardwareId, sensors[index], index, timestamp, hardwareType));
        }

        foreach (var subHardware in hardware.SubHardware)
        {
            ReadHardware(subHardware, timestamp, readings);
        }
    }

    private SensorReading CreateReading(
        string hardwareId,
        ISensor sensor,
        int sensorIndex,
        DateTimeOffset timestamp,
        HardwareType hardwareType)
    {
        var (sensorType, unit) = MapSensorType(sensor.SensorType);
        var isCpu = hardwareType == HardwareType.Cpu;

        // LHM can expose duplicate sensor identifiers within one hardware node (e.g. two
        // GPU load sensors sharing /load/3), so the stable ID includes the enumeration index
        // while NativeSensorId preserves the raw provider identifier.
        var sensorId = $"{ProviderId}:{sensor.Identifier}#{sensorIndex}";

        try
        {
            var rawValue = sensor.Value;
            var value = rawValue is { } number && float.IsFinite(number) ? (double)number : (double?)null;
            var isAvailable = value.HasValue;
            var quality = ReadingQuality.Measured;
            var origin = ResolveValueOrigin(hardwareType, sensor);
            string? note = null;

            if (!isAvailable)
            {
                note = isCpu && sensor.SensorType is SensorType.Temperature or SensorType.Clock or SensorType.Power
                    ? !_pawnIoInstalled
                        ? sensor.SensorType == SensorType.Clock
                            ? "Detailed CPU clock sensor unavailable; live per-core clocks are provided by the CPU Clock provider"
                            : "Detailed CPU sensor unavailable on this system"
                        : !_pawnIoAccessible
                            ? "Requires administrator access"
                            : "Not reported by provider"
                    : "Not reported by provider";
            }
            else if (value == 0 && isCpu && sensor.SensorType == SensorType.Power)
            {
                quality = ReadingQuality.SuspectZero;
                note = _pawnIoAccessible
                    ? "Provider reported 0 W for a CPU power sensor; value is unverified."
                    : "Provider reported 0 W for a CPU power sensor; administrator access is required for a reliable value.";
            }

            return new SensorReading
            {
                SensorId = sensorId,
                HardwareId = hardwareId,
                Name = sensor.Name,
                SensorType = sensorType,
                Value = value,
                Unit = unit,
                Provider = ProviderId,
                ProviderVersion = ProviderVersion,
                NativeSensorId = sensor.Identifier.ToString(),
                Timestamp = timestamp,
                IsAvailable = isAvailable,
                IsStale = false,
                Quality = quality,
                AvailabilityNote = note,
                ValueOrigin = origin,
            };
        }
        catch (Exception ex)
        {
            return new SensorReading
            {
                SensorId = sensorId,
                HardwareId = hardwareId,
                Name = string.IsNullOrWhiteSpace(sensor.Name) ? sensorId : sensor.Name,
                SensorType = sensorType,
                Value = null,
                Unit = unit,
                Provider = ProviderId,
                ProviderVersion = ProviderVersion,
                NativeSensorId = sensor.Identifier.ToString(),
                Timestamp = timestamp,
                IsAvailable = false,
                IsStale = false,
                Quality = ReadingQuality.ProviderError,
                AvailabilityNote = $"Provider read failed: {ex.Message}",
                ValueOrigin = ValueOrigin.Measured,
            };
        }
    }

    private static ValueOrigin ResolveValueOrigin(HardwareType hardwareType, ISensor sensor)
    {
        if (hardwareType == HardwareType.Battery
            && sensor.SensorType == SensorType.Energy
            && sensor.Name is "Designed Capacity" or "Fully-Charged Capacity")
        {
            return ValueOrigin.FirmwareReported;
        }

        return ValueOrigin.Measured;
    }

    private static HardwareCategory MapCategory(HardwareType hardwareType) =>
        hardwareType switch
        {
            HardwareType.Cpu => HardwareCategory.Cpu,
            HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel => HardwareCategory.Gpu,
            HardwareType.Memory => HardwareCategory.Memory,
            HardwareType.Motherboard or HardwareType.SuperIO => HardwareCategory.Motherboard,
            HardwareType.Storage => HardwareCategory.Storage,
            HardwareType.Battery => HardwareCategory.Battery,
            HardwareType.Cooler => HardwareCategory.Cooling,
            _ => HardwareCategory.Other,
        };

    private static (string SensorType, string Unit) MapSensorType(SensorType sensorType) =>
        sensorType switch
        {
            SensorType.Temperature => (SensorTypes.Temperature, Units.Celsius),
            SensorType.Load => (SensorTypes.Load, Units.Percent),
            SensorType.Clock => (SensorTypes.Clock, Units.Megahertz),
            SensorType.Power => (SensorTypes.Power, Units.Watt),
            SensorType.Voltage => (SensorTypes.Voltage, Units.Volt),
            SensorType.Current => (SensorTypes.Current, Units.Ampere),
            SensorType.Fan => (SensorTypes.Fan, Units.Rpm),
            SensorType.Frequency => (SensorTypes.Frequency, Units.Hertz),
            SensorType.Flow => (SensorTypes.Flow, Units.LitersPerHour),
            SensorType.Control => (SensorTypes.Control, Units.Percent),
            SensorType.Level => (SensorTypes.Level, Units.Percent),
            SensorType.Factor => (SensorTypes.Factor, Units.None),
            SensorType.Data => (SensorTypes.Data, Units.Gigabyte),
            SensorType.SmallData => (SensorTypes.SmallData, Units.Megabyte),
            SensorType.Throughput => (SensorTypes.Throughput, Units.BytesPerSecond),
            SensorType.TimeSpan => (SensorTypes.TimeSpan, Units.Second),
            SensorType.Energy => (SensorTypes.Energy, Units.MilliwattHour),
            SensorType.Noise => (SensorTypes.Noise, Units.DecibelA),
            _ => (SensorTypes.Other, Units.None),
        };

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateFileW(
        string lpFileName,
        uint dwDesiredAccess,
        uint dwShareMode,
        IntPtr lpSecurityAttributes,
        uint dwCreationDisposition,
        uint dwFlagsAndAttributes,
        IntPtr hTemplateFile);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr hObject);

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
