using Avalonia.Media;

namespace HardwareMonitor.UI.ViewModels;

public sealed class NavSectionItem
{
    public NavSectionItem(int index, string title, string subtitle, string badge = "")
    {
        Index = index;
        Title = title;
        Subtitle = subtitle;
        Badge = badge;
    }

    public int Index { get; }
    public string Title { get; }
    public string Subtitle { get; }
    public string Badge { get; }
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
