using HardwareMonitor.Core.Domain;
using HardwareMonitor.Providers.Windows;

namespace HardwareMonitor.Providers.Windows.Tests;

public sealed class MemorySensorMapperTests
{
    private const ulong Gib = 1024UL * 1024 * 1024;
    private static readonly DateTimeOffset Timestamp = new(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Map_ReportsDirectAndDerivedValuesWithProvenance()
    {
        var snapshot = new MemoryStatusSnapshot(
            TotalPhysicalBytes: 16 * Gib,
            AvailablePhysicalBytes: 4 * Gib,
            TotalPageFileBytes: 20 * Gib,
            AvailablePageFileBytes: 10 * Gib,
            MemoryLoadPercent: 75);

        var readings = MemorySensorMapper.Map(snapshot, Timestamp, WindowsMemoryProvider.Id, "1.0.0");

        Assert.Equal(7, readings.Count);
        Assert.Equal(7, readings.Select(reading => reading.SensorId).Distinct(StringComparer.Ordinal).Count());
        Assert.All(readings, reading =>
        {
            Assert.Equal(MemorySensorMapper.HardwareId, reading.HardwareId);
            Assert.Equal(WindowsMemoryProvider.Id, reading.Provider);
            Assert.Equal("1.0.0", reading.ProviderVersion);
            Assert.Equal(Timestamp, reading.Timestamp);
            Assert.True(reading.IsAvailable);
            Assert.False(reading.IsStale);
            Assert.False(string.IsNullOrWhiteSpace(reading.NativeSensorId));
        });

        Assert.Equal(16d, Value(readings, "memory/total"));
        Assert.Equal(4d, Value(readings, "memory/available"));
        Assert.Equal(12d, Value(readings, "memory/used"));
        Assert.Equal(75d, Value(readings, "memory/load"));
        Assert.Equal(20d, Value(readings, "commit/limit"));
        Assert.Equal(10d, Value(readings, "commit/available"));
        Assert.Equal(10d, Value(readings, "commit/used"));

        Assert.Equal(Units.Gigabyte, Reading(readings, "memory/total").Unit);
        Assert.Equal(SensorTypes.Data, Reading(readings, "memory/total").SensorType);
        Assert.Equal(ValueOrigin.OsReported, Reading(readings, "memory/total").ValueOrigin);

        Assert.Equal(Units.Percent, Reading(readings, "memory/load").Unit);
        Assert.Equal(SensorTypes.Load, Reading(readings, "memory/load").SensorType);

        Assert.Equal(ValueOrigin.Derived, Reading(readings, "memory/used").ValueOrigin);
        Assert.Equal(ReadingQuality.Derived, Reading(readings, "memory/used").Quality);
        Assert.Equal(ValueOrigin.Derived, Reading(readings, "commit/used").ValueOrigin);
    }

    [Fact]
    public void Map_ClampsAvailableAboveTotal()
    {
        var snapshot = new MemoryStatusSnapshot(8 * Gib, 9 * Gib, 4 * Gib, 5 * Gib, 0);

        var readings = MemorySensorMapper.Map(snapshot, Timestamp, WindowsMemoryProvider.Id, null);

        Assert.Equal(8d, Value(readings, "memory/available"));
        Assert.Equal(0d, Value(readings, "memory/used"));
        Assert.Equal(4d, Value(readings, "commit/available"));
        Assert.Equal(0d, Value(readings, "commit/used"));
    }

    [Fact]
    public void Map_RejectsZeroTotalMemory()
    {
        var snapshot = new MemoryStatusSnapshot(0, 0, 0, 0, 0);

        Assert.Throws<ArgumentException>(() =>
            MemorySensorMapper.Map(snapshot, Timestamp, WindowsMemoryProvider.Id, null));
    }

    [Fact]
    public async Task Discover_ReturnsSingleMemoryDevice()
    {
        var provider = new WindowsMemoryProvider();

        var devices = await provider.DiscoverAsync(CancellationToken.None);

        var device = Assert.Single(devices);
        Assert.Equal(MemorySensorMapper.HardwareId, device.HardwareId);
        Assert.Equal(MemorySensorMapper.HardwareName, device.Name);
        Assert.Equal(HardwareCategory.Memory, device.Category);
        Assert.Equal(WindowsMemoryProvider.Id, device.Provider);
    }

    private static SensorReading Reading(IReadOnlyList<SensorReading> readings, string suffix) =>
        Assert.Single(readings, reading => reading.SensorId == $"{WindowsMemoryProvider.Id}:{suffix}");

    private static double Value(IReadOnlyList<SensorReading> readings, string suffix)
    {
        var reading = Reading(readings, suffix);
        Assert.True(reading.Value.HasValue);
        return reading.Value.Value;
    }
}
