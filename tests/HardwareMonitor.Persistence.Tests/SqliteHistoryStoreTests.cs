using HardwareMonitor.Core.Domain;
using HardwareMonitor.Persistence;

namespace HardwareMonitor.Persistence.Tests;

public sealed class SqliteHistoryStoreTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task RecordAndQuery_RoundTripsAvailableReadings()
    {
        var path = NewDatabasePath();
        try
        {
            var store = new SqliteHistoryStore(path);
            await store.InitializeAsync();
            await store.RecordAsync(Readings(timestamp: Start), Start);
            await store.RecordAsync(Readings(timestamp: Start.AddSeconds(30), value: 64.5), Start.AddSeconds(30));

            var sensors = await store.GetSensorsAsync();
            var sensor = Assert.Single(sensors);
            Assert.Equal("test:sensor", sensor.SensorId);
            Assert.Equal("Test Sensor", sensor.Name);
            Assert.Equal("%", sensor.Unit);

            var samples = await store.GetSamplesAsync("test:sensor", Start.AddSeconds(-1));
            Assert.Equal(2, samples.Count);
            Assert.Equal(60, samples[0].Value);
            Assert.Equal(64.5, samples[1].Value);
        }
        finally
        {
            Delete(path);
        }
    }

    [Fact]
    public async Task Record_SkipsUnavailableAndNonFiniteValues()
    {
        var path = NewDatabasePath();
        try
        {
            var store = new SqliteHistoryStore(path);
            await store.InitializeAsync();

            var unavailable = Reading("Unavailable", isAvailable: false, value: null);
            var nonFinite = Reading("NaN", isAvailable: true, value: double.NaN);
            await store.RecordAsync([unavailable, nonFinite], Start);

            Assert.Empty(await store.GetSensorsAsync());
            Assert.Empty(await store.GetSamplesAsync("test:sensor", Start.AddDays(-1)));
        }
        finally
        {
            Delete(path);
        }
    }

    [Fact]
    public async Task Record_DuplicateTimestamp_IsIgnored()
    {
        var path = NewDatabasePath();
        try
        {
            var store = new SqliteHistoryStore(path);
            await store.InitializeAsync();
            await store.RecordAsync(Readings(Start), Start);
            await store.RecordAsync(Readings(Start, value: 99), Start);

            var samples = await store.GetSamplesAsync("test:sensor", Start.AddDays(-1));
            Assert.Single(samples);
            Assert.Equal(60, samples[0].Value);
        }
        finally
        {
            Delete(path);
        }
    }

    [Fact]
    public async Task Prune_RemovesOldSamplesOnly()
    {
        var path = NewDatabasePath();
        try
        {
            var store = new SqliteHistoryStore(path, retention: TimeSpan.FromDays(3650));
            await store.InitializeAsync();
            await store.RecordAsync(Readings(Start), Start);
            await store.RecordAsync(Readings(Start.AddDays(10), value: 70), Start.AddDays(10));

            var removed = await store.PruneAsync(Start.AddDays(5));

            Assert.Equal(1, removed);
            Assert.Single(await store.GetSamplesAsync("test:sensor", Start.AddDays(-1)));
        }
        finally
        {
            Delete(path);
        }
    }

    [Fact]
    public async Task Initialize_IsIdempotent()
    {
        var path = NewDatabasePath();
        try
        {
            var store = new SqliteHistoryStore(path);
            await store.InitializeAsync();
            await store.InitializeAsync();
            await store.RecordAsync(Readings(Start), Start);

            Assert.Single(await store.GetSamplesAsync("test:sensor", Start.AddDays(-1)));
        }
        finally
        {
            Delete(path);
        }
    }

    private static IReadOnlyList<SensorReading> Readings(DateTimeOffset timestamp, double value = 60) =>
        [Reading("test", isAvailable: true, value: value, timestamp: timestamp)];

    private static SensorReading Reading(
        string name,
        bool isAvailable,
        double? value,
        DateTimeOffset? timestamp = null) =>
        new()
        {
            SensorId = "test:sensor",
            HardwareId = "test:hardware",
            Name = "Test Sensor",
            SensorType = SensorTypes.Load,
            Value = value,
            Unit = Units.Percent,
            Provider = "test",
            Timestamp = timestamp ?? Start,
            IsAvailable = isAvailable,
            Quality = ReadingQuality.Measured,
            ValueOrigin = ValueOrigin.OsReported,
        };

    private static string NewDatabasePath() =>
        Path.Combine(Path.GetTempPath(), "HardwareMonitor.Tests", Guid.NewGuid().ToString("N"), "history.db");

    private static void Delete(string path)
    {
        var directory = Path.GetDirectoryName(path);
        if (directory is not null && Directory.Exists(directory))
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
