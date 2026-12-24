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

    [Fact]
    public async Task GetOverview_ReportsCountsRangeAndDatabaseSize()
    {
        var path = NewDatabasePath();
        try
        {
            var store = new SqliteHistoryStore(path);
            await store.InitializeAsync();
            await store.RecordAsync(Readings(Start), Start);
            await store.RecordAsync(Readings(Start.AddSeconds(30), value: 64.5), Start.AddSeconds(30));

            var overview = await store.GetOverviewAsync(Start);

            Assert.Equal(1, overview.SensorCount);
            Assert.Equal(2, overview.SampleCount);
            Assert.Equal(Start, overview.OldestSample);
            Assert.Equal(Start.AddSeconds(30), overview.NewestSample);
            Assert.True(overview.DatabaseSizeBytes > 0);
        }
        finally
        {
            Delete(path);
        }
    }

    [Fact]
    public async Task ExportCsv_WritesHeaderAndFilteredRows()
    {
        var path = NewDatabasePath();
        var exportPath = Path.Combine(Path.GetDirectoryName(path)!, "export.csv");
        try
        {
            var store = new SqliteHistoryStore(path);
            await store.InitializeAsync();
            await store.RecordAsync(Readings(Start), Start);
            await store.RecordAsync(Readings(Start.AddSeconds(30), value: 64.5), Start.AddSeconds(30));

            var rows = await store.ExportCsvAsync(exportPath, Start, "test:sensor");

            Assert.Equal(2, rows);
            var lines = await File.ReadAllLinesAsync(exportPath);
            Assert.Equal("sensor_id,name,hardware_id,sensor_type,unit,provider,timestamp_utc,value", lines[0]);
            Assert.Equal(3, lines.Length);
            Assert.Contains("test:sensor,Test Sensor,test:hardware,Load,%,test,", lines[1]);
            Assert.EndsWith(",60", lines[1]);
            Assert.EndsWith(",64.5", lines[2]);

            var laterRows = await store.ExportCsvAsync(exportPath, Start.AddSeconds(15), "test:sensor");
            Assert.Equal(1, laterRows);
            Assert.Equal(2, (await File.ReadAllLinesAsync(exportPath)).Length);
        }
        finally
        {
            Delete(path);
        }
    }

    [Fact]
    public async Task BackupAndRestore_RoundTripsHistoryDatabase()
    {
        var path = NewDatabasePath();
        var backupPath = Path.Combine(Path.GetDirectoryName(path)!, "backup.db");
        try
        {
            var store = new SqliteHistoryStore(path);
            await store.InitializeAsync();
            await store.RecordAsync(Readings(Start), Start);
            await store.RecordAsync(Readings(Start.AddSeconds(30), value: 64.5), Start.AddSeconds(30));
            await store.BackupAsync(backupPath);

            await store.RecordAsync(Readings(Start.AddSeconds(60), value: 70), Start.AddSeconds(60));
            Assert.Equal(3, (await store.GetSamplesAsync("test:sensor", Start.AddSeconds(-1))).Count);

            await store.RestoreAsync(backupPath);
            var restored = await store.GetSamplesAsync("test:sensor", Start.AddSeconds(-1));
            Assert.Equal(2, restored.Count);
            Assert.Equal(64.5, restored[1].Value);
        }
        finally
        {
            Delete(path);
        }
    }

    [Fact]
    public async Task Restore_InvalidFile_ThrowsWithoutChangingHistory()
    {
        var path = NewDatabasePath();
        var invalidPath = Path.Combine(Path.GetDirectoryName(path)!, "not-history.db");
        try
        {
            var store = new SqliteHistoryStore(path);
            await store.InitializeAsync();
            await store.RecordAsync(Readings(Start), Start);
            await File.WriteAllTextAsync(invalidPath, "not a sqlite database");

            await Assert.ThrowsAnyAsync<Exception>(() => store.RestoreAsync(invalidPath));
            Assert.Single(await store.GetSamplesAsync("test:sensor", Start.AddSeconds(-1)));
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
