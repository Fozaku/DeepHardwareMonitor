using System.Runtime.Versioning;
using HardwareMonitor.Core.Domain;
using HardwareMonitor.Providers.Windows;

namespace HardwareMonitor.Providers.Windows.Tests;

[SupportedOSPlatform("windows")]
public sealed class ThermalZoneMapperTests
{
    private static readonly DateTimeOffset Timestamp = new(2026, 12, 19, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void MapReadings_ConvertsKelvinToCelsiusWithFirmwareProvenance()
    {
        var readings = ThermalZoneMapper.MapReadings(
            WindowsThermalProvider.Id,
            "1.0.0",
            ["\\_tz.tz0"],
            new Dictionary<string, double> { ["\\_tz.tz0"] = 300.15 },
            Timestamp);

        var reading = Assert.Single(readings);
        Assert.Equal("System Thermal Zone", reading.Name);
        Assert.Equal(SensorTypes.Temperature, reading.SensorType);
        Assert.Equal(Units.Celsius, reading.Unit);
        Assert.Equal(27.0, reading.Value!.Value, precision: 6);
        Assert.True(reading.IsAvailable);
        Assert.Equal(ValueOrigin.FirmwareReported, reading.ValueOrigin);
        Assert.Equal(ReadingQuality.OsReported, reading.Quality);
        Assert.Contains("not a per-core", reading.AvailabilityNote, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void MapReadings_MultipleZones_GetStableIndexedIdsAndNames()
    {
        var zones = new[] { "\\_tz.tz0", "\\_tz.tz1" };
        var readings = ThermalZoneMapper.MapReadings(
            WindowsThermalProvider.Id,
            "1.0.0",
            zones,
            new Dictionary<string, double>
            {
                ["\\_tz.tz0"] = 320.15,
                ["\\_tz.tz1"] = 330.15,
            },
            Timestamp);

        Assert.Equal(2, readings.Count);
        Assert.Equal($"{WindowsThermalProvider.Id}:zone/0", readings[0].SensorId);
        Assert.Equal($"{WindowsThermalProvider.Id}:zone/1", readings[1].SensorId);
        Assert.Equal("System Thermal Zone 1", readings[0].Name);
        Assert.Equal("System Thermal Zone 2", readings[1].Name);
        Assert.Equal(47.0, readings[0].Value!.Value, precision: 6);
        Assert.Equal(57.0, readings[1].Value!.Value, precision: 6);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0.0)]
    [InlineData(150.0)]
    [InlineData(500.0)]
    [InlineData(double.NaN)]
    public void MapReadings_ImplausibleOrMissingKelvin_StaysUnavailable(double? kelvin)
    {
        var samples = kelvin is { } value
            ? new Dictionary<string, double> { ["\\_tz.tz0"] = value }
            : new Dictionary<string, double>();

        var readings = ThermalZoneMapper.MapReadings(
            WindowsThermalProvider.Id,
            "1.0.0",
            ["\\_tz.tz0"],
            samples,
            Timestamp);

        var reading = Assert.Single(readings);
        Assert.False(reading.IsAvailable);
        Assert.Null(reading.Value);
        Assert.Contains("no plausible temperature", reading.AvailabilityNote, StringComparison.OrdinalIgnoreCase);
    }
}
