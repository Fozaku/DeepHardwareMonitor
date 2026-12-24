using HardwareMonitor.Core.Abstractions;
using HardwareMonitor.Core.Domain;

namespace HardwareMonitor.UI.ViewModels;

public sealed class HistorySensorOptionViewModel
{
    public HistorySensorOptionViewModel(HistorySensor sensor)
    {
        SensorId = sensor.SensorId;
        Name = sensor.Name;
        Detail = $"{sensor.SensorType} · {sensor.Unit} · {ProviderNames.Display(sensor.Provider)}";
        Unit = sensor.Unit;
    }

    public string SensorId { get; }
    public string Name { get; }
    public string Detail { get; }
    public string Unit { get; }

    public override string ToString() => Name;
}

public sealed class HistoryCompareOptionViewModel
{
    public HistoryCompareOptionViewModel(HistorySensorOptionViewModel? sensor)
    {
        Sensor = sensor;
    }

    public HistorySensorOptionViewModel? Sensor { get; }
    public string SensorId => Sensor?.SensorId ?? string.Empty;
    public string Name => Sensor?.Name ?? "None (single sensor)";
    public string Detail => Sensor?.Detail ?? "Select a second sensor to overlay";

    public override string ToString() => Name;
}

public sealed record HistoryRangeOption(string Label, TimeSpan Duration)
{
    public override string ToString() => Label;
}

public sealed class HistoryPointViewModel
{
    public HistoryPointViewModel(HistorySample sample, string unit, bool useFahrenheit = false)
    {
        TimeText = sample.Timestamp.ToLocalTime().ToString("HH:mm:ss");
        ValueText = ReadingDisplay.FormatNumber(sample.Value, unit, useFahrenheit);
    }

    public string TimeText { get; }
    public string ValueText { get; }
}
