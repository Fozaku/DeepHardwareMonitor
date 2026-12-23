using Avalonia.Media;
using HardwareMonitor.Core.Domain;

namespace HardwareMonitor.UI.ViewModels;

public sealed class SensorRowViewModel
{
    public SensorRowViewModel(
        SensorReading reading,
        string hardwareName,
        double? minimum = null,
        double? maximum = null,
        int sampleCount = 0,
        bool useFahrenheit = false)
    {
        SensorId = reading.SensorId;
        HardwareId = reading.HardwareId;
        NativeSensorId = reading.NativeSensorId ?? "—";
        SensorName = reading.Name;
        HardwareName = hardwareName;
        SensorType = reading.SensorType;
        Unit = ReadingDisplay.DisplayUnit(reading.Unit, useFahrenheit);
        ValueText = ReadingDisplay.Value(reading, useFahrenheit);
        StatusText = ReadingDisplay.Status(reading);
        BadgeText = ReadingDisplay.Badge(reading);
        StatusBrush = ReadingDisplay.StatusBrush(reading);
        StatusBadgeBg = ReadingDisplay.StatusBadgeBackground(reading);
        MinText = reading.IsAvailable ? ReadingDisplay.OptionalValue(minimum, reading.Unit, useFahrenheit) : "—";
        MaxText = reading.IsAvailable ? ReadingDisplay.OptionalValue(maximum, reading.Unit, useFahrenheit) : "—";
        IsAvailable = reading.IsAvailable;
        IsStale = reading.IsStale;
        Quality = reading.Quality ?? "—";
        OriginText = reading.ValueOrigin.ToString();
        SampleCount = sampleCount;
        AvailabilityNote = reading.AvailabilityNote ?? (reading.IsAvailable ? "Live provider reading" : "Not reported");

        Provider = ProviderNames.Display(reading.Provider);
        ProviderVersion = reading.ProviderVersion ?? "—";
        TimestampText = ReadingDisplay.Timestamp(reading);

        var notes = new List<string>
        {
            $"Hardware: {hardwareName}",
            $"ID: {reading.SensorId}",
            $"Source: {Provider}",
            $"Origin: {reading.ValueOrigin}",
            $"Samples: {sampleCount}",
        };
        if (!string.IsNullOrWhiteSpace(reading.Quality))
        {
            notes.Add($"Quality: {reading.Quality}");
        }

        if (!string.IsNullOrWhiteSpace(reading.AvailabilityNote))
        {
            notes.Add(reading.AvailabilityNote);
        }

        TooltipText = string.Join(Environment.NewLine, notes);
    }

    public string SensorId { get; }
    public string HardwareId { get; }
    public string NativeSensorId { get; }
    public string SensorName { get; }
    public string HardwareName { get; }
    public string SensorType { get; }
    public string ValueText { get; }
    public string Unit { get; }
    public string MinText { get; }
    public string MaxText { get; }
    public bool IsAvailable { get; }
    public bool IsStale { get; }
    public string Quality { get; }
    public string OriginText { get; }
    public int SampleCount { get; }
    public string AvailabilityNote { get; }
    public string Provider { get; }
    public string ProviderVersion { get; }
    public string StatusText { get; }
    public string BadgeText { get; }
    public IBrush StatusBrush { get; }
    public IBrush StatusBadgeBg { get; }
    public string TimestampText { get; }
    public string TooltipText { get; }
}
