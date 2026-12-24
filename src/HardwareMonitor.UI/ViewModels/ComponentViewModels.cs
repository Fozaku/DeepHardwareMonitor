using Avalonia.Media;

namespace HardwareMonitor.UI.ViewModels;

public sealed class NavSectionItem
{
    // Original outline pictograms (24x24 viewBox) for the navigation rail.
    private static readonly string[] IconPaths =
    [
        "M4 11.5 L12 4 L20 11.5 V20 H14.5 V14.5 H9.5 V20 H4 Z",
        "M7 7 H17 V17 H7 Z M9.5 9.5 H14.5 V14.5 H9.5 Z M9 3 V7 M12 3 V7 M15 3 V7 M9 17 V21 M12 17 V21 M15 17 V21 M3 9 H7 M3 12 H7 M3 15 H7 M17 9 H21 M17 12 H21 M17 15 H21",
        "M4 5 H20 V19 H4 Z M7 8 H12 V11 H7 Z M3 9 H4 M3 13 H4 M20 10 H21 M20 14 H21 M14 14 H17 V17 H14 Z M7 15 H10",
        "M3 8 H21 V16 H3 Z M6 11 V13 M9.5 11 V13 M13 11 V13 M16.5 11 V13 M6 16 V19 M18 16 V19 M7 11 H17",
        "M3 7 H21 V17 H3 Z M6 10 H11 V14 H6 Z M16 10 L19 12 L16 14 Z M7 17 V20 M17 17 V20 M3 11 H1 M3 13 H1",
        "M4 6 H20 V18 H4 Z M7 15 H7.1 M10 15 H10.1 M4 10 H20 M15 13 H17",
        "M3 12 H7 L9.5 5 L14 19 L16.5 12 H21",
        "M12 3 L19 6 V12 C19 16.5 16 19.5 12 21 C8 19.5 5 16.5 5 12 V6 Z M9 12 L11.2 14.2 L15.5 9.8",
        "M4 19 V5 M4 19 H21 M7 15 L11 10 L14 13 L19 7",
        "M6 3 H14 L19 8 V21 H6 Z M14 3 V8 H19 M9 12 H16 M9 15.5 H16 M9 19 H13",
        "M4 7 H20 M4 12 H20 M4 17 H20 M8 7 V5 M8 7 V9 M15 12 V10 M15 12 V14 M10 17 V15 M10 17 V19",
    ];

    public NavSectionItem(int index, string title, string subtitle, string badge = "")
    {
        Index = index;
        Title = title;
        Subtitle = subtitle;
        Badge = badge;
        IconGeometry = Geometry.Parse(IconPaths[Math.Clamp(index, 0, IconPaths.Length - 1)]);
    }

    public int Index { get; }
    public string Title { get; }
    public string Subtitle { get; }
    public string Badge { get; }
    public Geometry IconGeometry { get; }
}

public sealed record KeyValueRowViewModel(string Label, string Value);

public sealed class CpuCacheCardViewModel
{
    public CpuCacheCardViewModel(string title, string sizeText, string detailText)
    {
        Title = title;
        SizeText = sizeText;
        DetailText = detailText;
    }

    public string Title { get; }
    public string SizeText { get; }
    public string DetailText { get; }
}

public sealed class CpuCoreRowViewModel
{
    public CpuCoreRowViewModel(
        string coreLabel,
        string coreClass,
        string threadsText,
        string temperatureText,
        double temperatureBarPercent,
        IBrush temperatureBrush,
        bool hasTemperature,
        string tjMaxDistanceText,
        string minTempText,
        string maxTempText,
        string clockText,
        string clockSourceText,
        string loadText,
        double loadPercent,
        string tooltipText)
    {
        CoreLabel = coreLabel;
        CoreClass = coreClass;
        CoreClassBrush = coreClass == "P-CORE" ? ReadingDisplay.LiveBrush : ReadingDisplay.IndigoBrush;
        CoreClassBg = coreClass == "P-CORE" ? ReadingDisplay.PCoreBadgeBg : ReadingDisplay.ECoreBadgeBg;
        ThreadsText = threadsText;
        TemperatureText = temperatureText;
        TemperatureBarPercent = temperatureBarPercent;
        TemperatureBrush = temperatureBrush;
        HasTemperature = hasTemperature;
        TjMaxDistanceText = tjMaxDistanceText;
        MinTempText = minTempText;
        MaxTempText = maxTempText;
        ClockText = clockText;
        ClockSourceText = clockSourceText;
        LoadText = loadText;
        LoadPercent = loadPercent;
        TooltipText = tooltipText;
    }

    public string CoreLabel { get; }
    public string CoreClass { get; }
    public IBrush CoreClassBrush { get; }
    public IBrush CoreClassBg { get; }
    public string ThreadsText { get; }
    public string TemperatureText { get; }
    public double TemperatureBarPercent { get; }
    public IBrush TemperatureBrush { get; }
    public bool HasTemperature { get; }
    public string TjMaxDistanceText { get; }
    public string MinTempText { get; }
    public string MaxTempText { get; }
    public string ClockText { get; }
    public string ClockSourceText { get; }
    public string LoadText { get; }
    public double LoadPercent { get; }
    public string TooltipText { get; }
}

public sealed record EngineLoadItemViewModel(string Name, string ValueText, double Percent)
{
    /// <summary>Zero-load engines skip the progress indicator (the theme draws a stray cap at 0%).</summary>
    public bool HasLoad => Percent > 0;
}

public sealed class GpuCardViewModel
{
    public GpuCardViewModel(
        string name,
        string categoryTag,
        string driverInfo,
        string coreTempText,
        string hotspotTempText,
        string memoryJunctionText,
        string coreClockText,
        string memoryClockText,
        string voltageText,
        string powerText,
        string coreLoadText,
        double coreLoadPercent,
        string vramSummaryText,
        double vramPercent,
        bool hasVram,
        string pcieRxText,
        string pcieTxText,
        IReadOnlyList<EngineLoadItemViewModel> engineLoads)
    {
        Name = name;
        CategoryTag = categoryTag;
        DriverInfo = driverInfo;
        CoreTempText = coreTempText;
        HotspotTempText = hotspotTempText;
        MemoryJunctionText = memoryJunctionText;
        CoreClockText = coreClockText;
        MemoryClockText = memoryClockText;
        VoltageText = voltageText;
        PowerText = powerText;
        CoreLoadText = coreLoadText;
        CoreLoadPercent = coreLoadPercent;
        VramSummaryText = vramSummaryText;
        VramPercent = vramPercent;
        HasVram = hasVram;
        PcieRxText = pcieRxText;
        PcieTxText = pcieTxText;
        EngineLoads = engineLoads;
    }

    public string Name { get; }
    public string CategoryTag { get; }
    public string DriverInfo { get; }
    public string CoreTempText { get; }
    public string HotspotTempText { get; }
    public string MemoryJunctionText { get; }
    public string CoreClockText { get; }
    public string MemoryClockText { get; }
    public string VoltageText { get; }
    public string PowerText { get; }
    public string CoreLoadText { get; }
    public double CoreLoadPercent { get; }
    public string VramSummaryText { get; }
    public double VramPercent { get; }
    public bool HasVram { get; }
    public string PcieRxText { get; }
    public string PcieTxText { get; }
    public IReadOnlyList<EngineLoadItemViewModel> EngineLoads { get; }
}

public sealed class MemoryModuleCardViewModel
{
    public MemoryModuleCardViewModel(
        string slot,
        string capacity,
        string generation,
        string ratedSpeed,
        string configuredSpeed,
        string physicalClockNote,
        string voltage,
        string manufacturer,
        string partNumber)
    {
        Slot = slot;
        Capacity = capacity;
        Generation = generation;
        RatedSpeed = ratedSpeed;
        ConfiguredSpeed = configuredSpeed;
        PhysicalClockNote = physicalClockNote;
        Voltage = voltage;
        Manufacturer = manufacturer;
        PartNumber = partNumber;
    }

    public string Slot { get; }
    public string Capacity { get; }
    public string Generation { get; }
    public string RatedSpeed { get; }
    public string ConfiguredSpeed { get; }
    public string PhysicalClockNote { get; }
    public string Voltage { get; }
    public string Manufacturer { get; }
    public string PartNumber { get; }
}

public sealed class StorageDiskCardViewModel
{
    public StorageDiskCardViewModel(
        string model,
        string health,
        IBrush healthBrush,
        string media,
        string bus,
        string firmware,
        string capacity,
        string operationalStatus,
        string extraTelemetry)
    {
        Model = model;
        Health = health;
        HealthBrush = healthBrush;
        Media = media;
        Bus = bus;
        Firmware = firmware;
        Capacity = capacity;
        OperationalStatus = operationalStatus;
        ExtraTelemetry = extraTelemetry;
    }

    public string Model { get; }
    public string Health { get; }
    public IBrush HealthBrush { get; }
    public string Media { get; }
    public string Bus { get; }
    public string Firmware { get; }
    public string Capacity { get; }
    public string OperationalStatus { get; }
    public string ExtraTelemetry { get; }
}

public sealed class BatteryCardViewModel
{
    public BatteryCardViewModel(
        string name,
        string status,
        double chargePercent,
        string chargeText,
        string remainingText,
        string fullChargedText,
        string designedText,
        string wearText,
        string voltageText,
        string rateText,
        string currentText)
    {
        Name = name;
        Status = status;
        ChargePercent = chargePercent;
        ChargeText = chargeText;
        RemainingText = remainingText;
        FullChargedText = fullChargedText;
        DesignedText = designedText;
        WearText = wearText;
        VoltageText = voltageText;
        RateText = rateText;
        CurrentText = currentText;
    }

    public string Name { get; }
    public string Status { get; }
    public double ChargePercent { get; }
    public string ChargeText { get; }
    public string RemainingText { get; }
    public string FullChargedText { get; }
    public string DesignedText { get; }
    public string WearText { get; }
    public string VoltageText { get; }
    public string RateText { get; }
    public string CurrentText { get; }
}
