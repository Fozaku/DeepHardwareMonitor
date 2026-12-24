using System.Globalization;
using System.Management;
using System.Reflection;
using System.Runtime.Versioning;
using HardwareMonitor.Core.Abstractions;
using HardwareMonitor.Core.Domain;

namespace HardwareMonitor.Providers.Windows;

/// <summary>
/// Read-only identification inventory from Windows WMI (root\CIMV2). No elevation is
/// required. Serial numbers and computer names are deliberately not collected.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsInventoryProvider : ISystemInventoryProvider
{
    public const string Id = "windows-inventory";

    public string ProviderId => Id;

    public string ProviderVersion { get; } = typeof(WindowsInventoryProvider).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion?
        .Split('+')[0] ?? "1.0.0";

    public Task<SystemInventory> ReadAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return Task.Run(
            () =>
            {
                if (!OperatingSystem.IsWindows())
                {
                    throw new PlatformNotSupportedException("The Windows inventory provider requires Windows.");
                }

                var sections = new List<InventorySection>
                {
                    SafeSection("System & OS", ReadSystem),
                    SafeSection("Motherboard & BIOS", ReadMotherboardAndBios),
                    SafeSection("Processor", ReadProcessors),
                    SafeSection("Memory modules", ReadMemoryModules),
                    SafeSection("Memory SPD profiles", ReadMemorySpdProfiles),
                    SafeSection("Graphics", ReadGraphics),
                    SafeSection("Storage", ReadStorage),
                    SafeSection("Storage health", ReadStorageHealth),
                    SafeSection("Battery", ReadBattery),
                };

                return new SystemInventory
                {
                    Provider = ProviderId,
                    ProviderVersion = ProviderVersion,
                    Sections = sections,
                    CollectedAt = DateTimeOffset.UtcNow,
                    Message = "Read-only system inventory. Serial numbers and computer names are not collected.",
                };
            },
            cancellationToken);
    }

    private static InventorySection SafeSection(string title, Func<InventorySection> factory)
    {
        try
        {
            return factory();
        }
        catch (Exception ex)
        {
            return new InventorySection
            {
                Title = title,
                Items = [new InventoryItem { Label = "Status", Value = $"Unavailable: {ex.Message}" }],
                Note = "This section failed to read; other inventory sections are unaffected.",
            };
        }
    }

    private static InventorySection ReadSystem()
    {
        var items = new List<InventoryItem>();
        foreach (var os in Query("SELECT Caption, Version, BuildNumber, OSArchitecture, LastBootUpTime FROM Win32_OperatingSystem"))
        {
            items.Add(Item("Operating system", Text(os, "Caption")));
            items.Add(Item("Version", Text(os, "Version")));
            items.Add(Item("Build", Text(os, "BuildNumber")));
            items.Add(Item("Architecture", Text(os, "OSArchitecture")));
            items.Add(Item("Last boot", Date(os, "LastBootUpTime")?.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)));
        }

        foreach (var system in Query("SELECT Manufacturer, Model, TotalPhysicalMemory FROM Win32_ComputerSystem"))
        {
            items.Add(Item("System manufacturer", Text(system, "Manufacturer")));
            items.Add(Item("System model", Text(system, "Model")));
            items.Add(Item("Physical memory", FormatBytes(Number(system, "TotalPhysicalMemory"))));
        }

        return Section("System & OS", items, "Source: operating system and computer cpuid.");
    }

    private static InventorySection ReadMotherboardAndBios()
    {
        var items = new List<InventoryItem>();
        foreach (var board in Query("SELECT Manufacturer, Product, Version FROM Win32_BaseBoard"))
        {
            items.Add(Item("Board manufacturer", Text(board, "Manufacturer")));
            items.Add(Item("Board product", Text(board, "Product")));
            items.Add(Item("Board version", Text(board, "Version")));
        }

        foreach (var bios in Query("SELECT Manufacturer, Name, SMBIOSBIOSVersion, Version, ReleaseDate, SMBIOSMajorVersion, SMBIOSMinorVersion FROM Win32_BIOS"))
        {
            items.Add(Item("BIOS vendor", Text(bios, "Manufacturer")));
            items.Add(Item("BIOS name", Text(bios, "Name")));
            items.Add(Item("BIOS version", Text(bios, "SMBIOSBIOSVersion") ?? Text(bios, "Version")));
            items.Add(Item("BIOS release date", Date(bios, "ReleaseDate")?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));
            var major = Number(bios, "SMBIOSMajorVersion");
            var minor = Number(bios, "SMBIOSMinorVersion");
            items.Add(Item("Firmware table version", major is { } majorNumber && minor is { } minorNumber
                ? $"{majorNumber}.{minorNumber}"
                : null));
        }

        return Section("Motherboard & BIOS", items, "Source: system firmware.");
    }

    private static InventorySection ReadProcessors()
    {
        var items = new List<InventoryItem>();
        var processors = Query("SELECT Name, NumberOfCores, NumberOfLogicalProcessors, MaxClockSpeed, L2CacheSize, L3CacheSize FROM Win32_Processor");
        for (var index = 0; index < processors.Count; index++)
        {
            var processor = processors[index];
            var prefix = processors.Count > 1 ? $"CPU {index + 1} " : string.Empty;
            items.Add(Item($"{prefix}Name", Text(processor, "Name")));
            items.Add(Item($"{prefix}Cores", Number(processor, "NumberOfCores")?.ToString(CultureInfo.InvariantCulture)));
            items.Add(Item($"{prefix}Logical processors", Number(processor, "NumberOfLogicalProcessors")?.ToString(CultureInfo.InvariantCulture)));
            items.Add(Item($"{prefix}Rated clock", FormatMegahertz(Number(processor, "MaxClockSpeed"))));
            items.Add(Item($"{prefix}L2 cache", FormatKilobytes(Number(processor, "L2CacheSize"))));
            items.Add(Item($"{prefix}L3 cache", FormatKilobytes(Number(processor, "L3CacheSize"))));
        }

        try
        {
            var cpuid = new CpuIdReader().ReadIdentity();
            items.Add(Item("Vendor", cpuid.Vendor));
            items.Add(Item("Architecture", cpuid.Architecture));
            items.Add(Item("Family / Model / Stepping", $"0x{cpuid.Family:X} / 0x{cpuid.Model:X} / {cpuid.Stepping} (ID {cpuid.ProcessorSignatureHex})"));
            if (cpuid.BaseClockMhz is { } baseClock)
            {
                items.Add(Item("Base clock", $"{baseClock} MHz"));
            }

            if (cpuid.MaxTurboClockMhz is { } maxClock)
            {
                items.Add(Item("Max boost", $"{maxClock} MHz"));
            }

            if (cpuid.BusClockMhz is { } busClock)
            {
                items.Add(Item("Bus clock", $"{busClock} MHz"));
            }

            items.Add(Item("Virtualization", cpuid.VirtualizationSupported ? "Supported" : "Not reported"));
            if (cpuid.InstructionSets.Count > 0)
            {
                items.Add(Item("Instruction sets", string.Join(", ", cpuid.InstructionSets)));
            }
        }
        catch
        {
            // CPUID details are additive; WMI processor details remain valid.
        }

        return Section("Processor", items, "Source: processor identity and specification. Rated clock is specification data, not a live reading.");
    }

    private static InventorySection ReadMemoryModules()
    {
        var items = new List<InventoryItem>();
        var modules = Query("SELECT Capacity, Speed, ConfiguredClockSpeed, ConfiguredVoltage, Manufacturer, PartNumber, DeviceLocator, BankLabel, SMBIOSMemoryType FROM Win32_PhysicalMemory");
        for (var index = 0; index < modules.Count; index++)
        {
            var module = modules[index];
            var slot = Text(module, "DeviceLocator") ?? $"Module {index + 1}";
            var generation = MemoryType(Number(module, "SMBIOSMemoryType"));
            var voltageMv = Number(module, "ConfiguredVoltage");
            items.Add(Item(slot, string.Join(
                " | ",
                new[]
                {
                    FormatBytes(Number(module, "Capacity")),
                    generation,
                    FormatDataRate(Number(module, "Speed")),
                    Number(module, "ConfiguredClockSpeed") is { } configured
                        ? $"configured {configured} MT/s"
                        : "configured rate unavailable",
                    voltageMv is { } mv && mv > 0 ? $"{mv / 1000d:0.00} V" : null,
                    Text(module, "Manufacturer"),
                    Text(module, "PartNumber"),
                }.Where(value => !string.IsNullOrWhiteSpace(value)))));
        }

        return Section(
            "Memory modules",
            items.Count > 0 ? items : [new InventoryItem { Label = "Modules", Value = "Unavailable (firmware did not return module data)" }],
            "Source: system memory slots. Module speed is rated capability, not a live memory-clock reading.");
    }

    private static InventorySection ReadMemorySpdProfiles()
    {
        var items = new List<InventoryItem>
        {
            new()
            {
                Label = "SPD / XMP / EXPO profile data",
                Value = "Unavailable: reading SPD profiles requires privileged SMBus access. Deep Hardware Monitor does not load kernel drivers.",
            },
            new()
            {
                Label = "Available alternative",
                Value = "Memory module data (generation, part number, rated/configured rate) is shown in Memory modules; XMP/EXPO presence is not claimed.",
            },
        };

        return Section(
            "Memory SPD profiles",
            items,
            "No profile is reported as active. Current memory rate must be compared against documented capability, not inferred from SPD.");
    }
    private static InventorySection ReadGraphics()
    {
        var items = new List<InventoryItem>();
        foreach (var gpu in Query("SELECT Name, DriverVersion, DriverDate, AdapterRAM FROM Win32_VideoController"))
        {
            var name = Text(gpu, "Name") ?? "Graphics adapter";
            items.Add(Item(name, string.Join(
                " | ",
                new[]
                {
                    Text(gpu, "DriverVersion") is { } driver ? $"driver {driver}" : null,
                    Date(gpu, "DriverDate")?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    Number(gpu, "AdapterRAM") is { } memory && memory > 0 ? FormatBytes(memory) : null,
                }.Where(value => !string.IsNullOrWhiteSpace(value)))));
        }

        return Section(
            "Graphics",
            items.Count > 0 ? items : [new InventoryItem { Label = "Adapters", Value = "Unavailable" }],
            "Source: graphics adapter inventory. Reported adapter memory may be capped and might not reflect real VRAM.");
    }

    private static InventorySection ReadStorage()
    {
        var items = new List<InventoryItem>();
        foreach (var disk in Query("SELECT Model, InterfaceType, MediaType, Size FROM Win32_DiskDrive"))
        {
            var name = Text(disk, "Model") ?? "Storage device";
            items.Add(Item(name, string.Join(
                " | ",
                new[]
                {
                    FormatBytes(Number(disk, "Size")),
                    Text(disk, "MediaType"),
                    Text(disk, "InterfaceType"),
                }.Where(value => !string.IsNullOrWhiteSpace(value)))));
        }

        return Section(
            "Storage",
            items.Count > 0 ? items : [new InventoryItem { Label = "Devices", Value = "Unavailable" }],
            "Source: storage device inventory. Health/SMART data is not implemented yet.");
    }

    private static InventorySection ReadStorageHealth()
    {
        var items = new List<InventoryItem>();
        var disks = Query(
            "SELECT DeviceId, FriendlyName, HealthStatus, OperationalStatus, MediaType, BusType, FirmwareVersion, Size FROM MSFT_PhysicalDisk",
            "root\\Microsoft\\Windows\\Storage");

        var reliabilityByDevice = new Dictionary<string, ManagementObject>(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (var counter in Query(
                "SELECT DeviceId, Temperature, Wear, PowerOnHours, ReadErrorsTotal, WriteErrorsTotal, "
                + "ReadErrorsUncorrected, WriteErrorsUncorrected, StartStopCycleCount, LoadUnloadCycleCount "
                + "FROM MSFT_StorageReliabilityCounter",
                "root\\Microsoft\\Windows\\Storage"))
            {
                var devId = Text(counter, "DeviceId");
                if (!string.IsNullOrWhiteSpace(devId))
                {
                    reliabilityByDevice[devId] = counter;
                }
            }
        }
        catch
        {
            // Reliability counters are optional and may require administrator access.
        }

        foreach (var disk in disks)
        {
            var deviceId = Text(disk, "DeviceId");
            items.Add(Item("Disk", Text(disk, "FriendlyName")));
            items.Add(Item("Health", HealthStatus(Number(disk, "HealthStatus"))));
            items.Add(Item("Operational status", OperationalStatus(disk)));
            items.Add(Item("Media", MediaType(Number(disk, "MediaType"))));
            items.Add(Item("Bus", BusType(Number(disk, "BusType"))));
            items.Add(Item("Firmware", Text(disk, "FirmwareVersion")));
            items.Add(Item("Capacity", FormatBytes(Number(disk, "Size"))));

            if (deviceId is not null && reliabilityByDevice.TryGetValue(deviceId, out var rel))
            {
                if (Number(rel, "Temperature") is { } temp && temp > 0)
                    items.Add(Item("Drive temperature", $"{temp} °C"));
                if (Number(rel, "Wear") is { } wear)
                    items.Add(Item("Drive wear", $"{wear} %"));
                if (Number(rel, "PowerOnHours") is { } hours)
                    items.Add(Item("Power-on hours", $"{hours} h"));
                if (Number(rel, "ReadErrorsTotal") is { } readErrors && readErrors > 0)
                    items.Add(Item("Read errors", readErrors.ToString(CultureInfo.InvariantCulture)));
                if (Number(rel, "WriteErrorsTotal") is { } writeErrors && writeErrors > 0)
                    items.Add(Item("Write errors", writeErrors.ToString(CultureInfo.InvariantCulture)));
                if (Number(rel, "ReadErrorsUncorrected") is { } readUncorrected && readUncorrected > 0)
                    items.Add(Item("Uncorrected read errors", readUncorrected.ToString(CultureInfo.InvariantCulture)));
                if (Number(rel, "WriteErrorsUncorrected") is { } writeUncorrected && writeUncorrected > 0)
                    items.Add(Item("Uncorrected write errors", writeUncorrected.ToString(CultureInfo.InvariantCulture)));
                if (Number(rel, "StartStopCycleCount") is { } startStop)
                    items.Add(Item("Start/stop cycles", startStop.ToString(CultureInfo.InvariantCulture)));
                if (Number(rel, "LoadUnloadCycleCount") is { } loadUnload)
                    items.Add(Item("Load/unload cycles", loadUnload.ToString(CultureInfo.InvariantCulture)));
            }
        }

        return Section(
            "Storage health",
            items.Count > 0 ? items : [new InventoryItem { Label = "Disks", Value = "No physical disks reported" }],
            "Read-only health state from Windows Storage. Reliability counters (temperature, wear, hours, errors) appear when supported by the drive and permissions.");
    }
    private static InventorySection ReadBattery()
    {
        var items = new List<InventoryItem>();
        foreach (var battery in Query("SELECT Name, EstimatedChargeRemaining, BatteryStatus FROM Win32_Battery"))
        {
            items.Add(Item("Battery", Text(battery, "Name")));
            items.Add(Item("Charge", Number(battery, "EstimatedChargeRemaining") is { } charge ? $"{charge} %" : null));
            items.Add(Item("Status", BatteryStatus(Number(battery, "BatteryStatus"))));
        }

        return Section(
            "Battery",
            items.Count > 0 ? items : [new InventoryItem { Label = "Battery", Value = "No battery reported (desktop or unavailable)" }],
            "Source: system battery interface. Design capacity is not exposed by this interface.");
    }

    private static InventorySection Section(string title, IReadOnlyList<InventoryItem> items, string note) =>
        new()
        {
            Title = title,
            Items = items,
            Note = note,
        };

    private static InventoryItem Item(string label, string? value) =>
        new() { Label = label, Value = string.IsNullOrWhiteSpace(value) ? "Unavailable" : value.Trim() };

    private static List<ManagementObject> Query(string query, string scope = "root\\CIMV2")
    {
        using var searcher = new ManagementObjectSearcher(scope, query);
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
        catch (Exception)
        {
            return null;
        }
    }

    private static ulong? Number(ManagementBaseObject obj, string property)
    {
        try
        {
            var value = obj[property];
            return value is null ? null : Convert.ToUInt64(value, CultureInfo.InvariantCulture);
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static DateTimeOffset? Date(ManagementBaseObject obj, string property)
    {
        try
        {
            if (obj[property] is not string value || string.IsNullOrWhiteSpace(value))
            {
                return null;
            }

            var date = ManagementDateTimeConverter.ToDateTime(value);
            return new DateTimeOffset(DateTime.SpecifyKind(date, DateTimeKind.Local));
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static string OperationalStatus(ManagementBaseObject obj)
    {
        try
        {
            if (obj["OperationalStatus"] is not Array values)
            {
                return "Unavailable";
            }

            var parts = new List<string>();
            foreach (var value in values)
            {
                var number = Convert.ToUInt64(value, CultureInfo.InvariantCulture);
                parts.Add(number switch
                {
                    2 => "OK",
                    3 => "Degraded",
                    4 => "Stressed",
                    5 => "Predictive failure",
                    6 => "Error",
                    7 => "Non-recoverable error",
                    8 => "Starting",
                    9 => "Stopping",
                    10 => "Stopped",
                    11 => "In service",
                    12 => "No contact",
                    13 => "Lost communication",
                    14 => "Aborted",
                    _ => $"Status {number}",
                });
            }

            return parts.Count > 0 ? string.Join(", ", parts) : "Unavailable";
        }
        catch (Exception)
        {
            return "Unavailable";
        }
    }

    private static string HealthStatus(ulong? value) =>
        value switch
        {
            0 => "Healthy",
            1 => "Warning",
            2 => "Unhealthy",
            5 => "Unknown",
            null => "Unavailable",
            _ => $"Unknown ({value})",
        };

    private static string MediaType(ulong? value) =>
        value switch
        {
            3 => "HDD",
            4 => "SSD",
            5 => "SCM",
            0 => "Unspecified",
            null => "Unavailable",
            _ => $"Media type {value}",
        };

    private static string BusType(ulong? value) =>
        value switch
        {
            1 => "SCSI",
            2 => "ATAPI",
            3 => "ATA",
            4 => "IEEE 1394",
            7 => "USB",
            8 => "RAID",
            9 => "iSCSI",
            10 => "SAS",
            11 => "SATA",
            12 => "SD",
            13 => "MMC",
            14 => "Virtual",
            16 => "Storage Spaces",
            17 => "NVMe",
            18 => "SCM",
            19 => "UFS",
            null => "Unavailable",
            _ => $"Bus {value}",
        };
    private static string FormatBytes(ulong? bytes) =>
        bytes is { } value ? $"{value / (1024d * 1024 * 1024):0.##} GB" : "Unavailable";

    private static string FormatMegahertz(ulong? megahertz) =>
        megahertz is { } value ? $"{value} MHz" : "Unavailable";

    private static string FormatKilobytes(ulong? kilobytes) =>
        kilobytes is { } value && value > 0 ? $"{value / 1024d:0.##} MB" : "Unavailable";

    private static string FormatDataRate(ulong? megaTransfers) =>
        megaTransfers is { } value ? $"{value} MT/s" : "Unavailable";

    private static string MemoryType(ulong? smbiosType) =>
        smbiosType switch
        {
            20 => "DDR",
            21 => "DDR2",
            22 => "DDR2 FB-DIMM",
            24 => "DDR3",
            26 => "DDR4",
            27 => "LPDDR",
            28 => "LPDDR2",
            29 => "LPDDR3",
            30 => "LPDDR4",
            34 => "DDR5",
            35 => "LPDDR5",
            null => "Generation unavailable",
            _ => $"Memory type {smbiosType}",
        };

    private static string BatteryStatus(ulong? status) =>
        status switch
        {
            1 => "Discharging",
            2 => "On AC power",
            3 => "Fully charged",
            4 => "Low",
            5 => "Critical",
            6 => "Charging",
            7 => "Charging and high",
            8 => "Charging and low",
            9 => "Charging and critical",
            10 => "Undefined",
            11 => "Partially charged",
            null => "Unavailable",
            _ => $"Status {status}",
        };
}
