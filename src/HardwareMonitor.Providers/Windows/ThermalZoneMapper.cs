using System.Globalization;
using HardwareMonitor.Core.Domain;

namespace HardwareMonitor.Providers.Windows;

/// <summary>
/// Maps ACPI thermal-zone temperatures exposed through the Windows PDH
/// "Thermal Zone Information" counter set into app-domain readings.
/// These are firmware/OS-reported system zones, not per-core CPU MSR values.
/// </summary>
public static class ThermalZoneMapper
{
    public const string HardwareName = "System Thermal Zone";
    public const string HardwareId = "windows-thermal:zones";

    private const double KelvinOffset = 273.15;
    private const double MinimumPlausibleKelvin = 200.0;
    private const double MaximumPlausibleKelvin = 450.0;

    public static IReadOnlyList<SensorReading> MapReadings(
        string providerId,
        string providerVersion,
        IReadOnlyList<string> zones,
        IReadOnlyDictionary<string, double> kelvinByZone,
        DateTimeOffset timestamp)
    {
        var readings = new List<SensorReading>(zones.Count);
        for (var index = 0; index < zones.Count; index++)
        {
            var instance = zones[index];
            var name = zones.Count == 1
                ? "System Thermal Zone"
                : $"System Thermal Zone {index + 1}";
            var celsius = TryConvertToCelsius(kelvinByZone.TryGetValue(instance, out var kelvin) ? kelvin : null);

            readings.Add(new SensorReading
            {
                SensorId = $"{providerId}:zone/{index}",
                HardwareId = HardwareId,
                Name = name,
                SensorType = SensorTypes.Temperature,
                Value = celsius,
                Unit = Units.Celsius,
                Provider = providerId,
                ProviderVersion = providerVersion,
                NativeSensorId = $"pdh:{instance}",
                Timestamp = timestamp,
                IsAvailable = celsius.HasValue,
                IsStale = false,
                Quality = celsius.HasValue ? ReadingQuality.OsReported : ReadingQuality.Measured,
                AvailabilityNote = celsius.HasValue
                    ? string.Create(
                        CultureInfo.InvariantCulture,
                        $"System thermal zone '{instance}' reported by system firmware counters; system-level reading, not a per-core CPU die temperature")
                    : $"System thermal zone '{instance}' returned no plausible temperature",
                ValueOrigin = ValueOrigin.FirmwareReported,
            });
        }

        return readings;
    }

    public static double? TryConvertToCelsius(double? kelvin)
    {
        if (kelvin is not { } value
            || !double.IsFinite(value)
            || value < MinimumPlausibleKelvin
            || value > MaximumPlausibleKelvin)
        {
            return null;
        }

        return value - KelvinOffset;
    }
}
