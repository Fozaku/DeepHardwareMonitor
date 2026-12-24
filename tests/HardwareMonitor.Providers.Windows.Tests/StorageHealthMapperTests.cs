using HardwareMonitor.Core.Domain;
using HardwareMonitor.Providers.Windows;

namespace HardwareMonitor.Providers.Windows.Tests;

public sealed class StorageHealthMapperTests
{
    private static readonly DateTimeOffset Timestamp = new(2026, 12, 23, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Map_WithReliabilityCounters_EmitsAvailableSensors()
    {
        var disks = new[] { new StorageDiskDescriptor("0", "NVMe Disk") };
        var counters = new Dictionary<string, StorageReliabilitySnapshot>
        {
            ["0"] = new(
                "0",
                TemperatureCelsius: 42,
                WearPercent: 3,
                PowerOnHours: 1280,
                ReadErrorsTotal: 0,
                WriteErrorsTotal: 0,
                ReadErrorsUncorrected: 0,
                WriteErrorsUncorrected: 0,
                StartStopCycleCount: 42,
                LoadUnloadCycleCount: 100),
        };

        var readings = StorageHealthMapper.Map(disks, counters, Timestamp, "1.0.0");

        var temperature = Assert.Single(readings, r => r.SensorId == "windows-storage:0:temperature");
        Assert.True(temperature.IsAvailable);
        Assert.Equal(42, temperature.Value);
        Assert.Equal(Units.Celsius, temperature.Unit);
        Assert.Equal(ValueOrigin.FirmwareReported, temperature.ValueOrigin);

        var wear = Assert.Single(readings, r => r.SensorId == "windows-storage:0:wear");
        Assert.Equal(3, wear.Value);
        Assert.Equal(Units.Percent, wear.Unit);

        var hours = Assert.Single(readings, r => r.SensorId == "windows-storage:0:power-on-hours");
        Assert.Equal(1280, hours.Value);
        Assert.Equal(Units.Hour, hours.Unit);

        Assert.Contains(readings, r => r.SensorId == "windows-storage:0:read-errors" && r.Value == 0);
        Assert.Contains(readings, r => r.SensorId == "windows-storage:0:start-stop-cycles" && r.Value == 42);
        Assert.Equal(readings.Count, readings.Select(r => r.SensorId).Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void Map_WithoutCounters_KeepsCoreSensorsUnavailableWithExplanation()
    {
        var disks = new[] { new StorageDiskDescriptor("1", "SATA Disk") };

        var readings = StorageHealthMapper.Map(
            disks,
            new Dictionary<string, StorageReliabilitySnapshot>(),
            Timestamp,
            "1.0.0");

        Assert.Equal(3, readings.Count);
        Assert.All(readings, reading =>
        {
            Assert.False(reading.IsAvailable);
            Assert.Null(reading.Value);
            Assert.Contains("administrator", reading.AvailabilityNote ?? string.Empty, StringComparison.OrdinalIgnoreCase);
            Assert.Equal("windows-storage:1", reading.HardwareId);
        });
    }

    [Fact]
    public void Map_ZeroTemperature_IsNotTreatedAsValid()
    {
        var disks = new[] { new StorageDiskDescriptor("0", "NVMe Disk") };
        var counters = new Dictionary<string, StorageReliabilitySnapshot>
        {
            ["0"] = new("0", 0, 0, 100, null, null, null, null, null, null),
        };

        var readings = StorageHealthMapper.Map(disks, counters, Timestamp, "1.0.0");

        var temperature = Assert.Single(readings, r => r.SensorId == "windows-storage:0:temperature");
        Assert.False(temperature.IsAvailable);
        Assert.Null(temperature.Value);
        var wear = Assert.Single(readings, r => r.SensorId == "windows-storage:0:wear");
        Assert.True(wear.IsAvailable);
        Assert.Equal(0, wear.Value);
    }
}
