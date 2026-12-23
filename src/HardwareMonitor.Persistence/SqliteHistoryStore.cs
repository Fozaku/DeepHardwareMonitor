using System.Globalization;
using HardwareMonitor.Core.Abstractions;
using HardwareMonitor.Core.Domain;
using Microsoft.Data.Sqlite;

namespace HardwareMonitor.Persistence;

/// <summary>
/// Local SQLite history of available sensor readings. Only finite, available values
/// are stored; unavailable readings are deliberately not recorded as zero or gap-fill.
/// </summary>
public sealed class SqliteHistoryStore : IHistoryStore
{
    private static readonly TimeSpan PruneInterval = TimeSpan.FromHours(24);
    private readonly object _pruneSync = new();
    private readonly TimeSpan _retention;
    private DateTimeOffset? _lastPrune;

    public SqliteHistoryStore(string? databasePath = null, TimeSpan? retention = null)
    {
        DatabasePath = databasePath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "DeepHardwareMonitor",
            "history.db");
        _retention = retention ?? TimeSpan.FromDays(90);
    }

    public string DatabasePath { get; }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await Task.Run(
            () =>
            {
                var directory = Path.GetDirectoryName(DatabasePath);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                using var connection = Open();
                using var command = connection.CreateCommand();
                command.CommandText =
                    """
                    PRAGMA journal_mode = WAL;
                    CREATE TABLE IF NOT EXISTS sensors (
                        sensor_id TEXT PRIMARY KEY,
                        name TEXT NOT NULL,
                        hardware_id TEXT NOT NULL,
                        unit TEXT NOT NULL,
                        sensor_type TEXT NOT NULL,
                        provider TEXT NOT NULL,
                        last_recorded_ms INTEGER NOT NULL
                    );
                    CREATE TABLE IF NOT EXISTS samples (
                        sensor_id TEXT NOT NULL,
                        timestamp_ms INTEGER NOT NULL,
                        value REAL NOT NULL,
                        PRIMARY KEY (sensor_id, timestamp_ms)
                    );
                    CREATE INDEX IF NOT EXISTS ix_samples_time ON samples (timestamp_ms);
                    """;
                command.ExecuteNonQuery();
            },
            cancellationToken);
    }

    public async Task RecordAsync(
        IReadOnlyList<SensorReading> readings,
        DateTimeOffset timestamp,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(readings);

        var available = readings
            .Where(reading => reading.IsAvailable && reading.Value is { } value && double.IsFinite(value))
            .ToList();
        if (available.Count == 0)
        {
            return;
        }

        var timestampMs = timestamp.ToUnixTimeMilliseconds();
        await Task.Run(
            () =>
            {
                using var connection = Open();
                using var transaction = connection.BeginTransaction();

                foreach (var reading in available)
                {
                    using var upsertSensor = connection.CreateCommand();
                    upsertSensor.Transaction = transaction;
                    upsertSensor.CommandText =
                        """
                        INSERT INTO sensors (sensor_id, name, hardware_id, unit, sensor_type, provider, last_recorded_ms)
                        VALUES ($id, $name, $hardware, $unit, $type, $provider, $last)
                        ON CONFLICT(sensor_id) DO UPDATE SET
                            name = excluded.name,
                            hardware_id = excluded.hardware_id,
                            unit = excluded.unit,
                            sensor_type = excluded.sensor_type,
                            provider = excluded.provider,
                            last_recorded_ms = excluded.last_recorded_ms;
                        """;
                    upsertSensor.Parameters.AddWithValue("$id", reading.SensorId);
                    upsertSensor.Parameters.AddWithValue("$name", reading.Name);
                    upsertSensor.Parameters.AddWithValue("$hardware", reading.HardwareId);
                    upsertSensor.Parameters.AddWithValue("$unit", reading.Unit);
                    upsertSensor.Parameters.AddWithValue("$type", reading.SensorType);
                    upsertSensor.Parameters.AddWithValue("$provider", reading.Provider);
                    upsertSensor.Parameters.AddWithValue("$last", timestampMs);
                    upsertSensor.ExecuteNonQuery();

                    using var insertSample = connection.CreateCommand();
                    insertSample.Transaction = transaction;
                    insertSample.CommandText =
                        "INSERT OR IGNORE INTO samples (sensor_id, timestamp_ms, value) VALUES ($id, $timestamp, $value);";
                    insertSample.Parameters.AddWithValue("$id", reading.SensorId);
                    insertSample.Parameters.AddWithValue("$timestamp", timestampMs);
                    insertSample.Parameters.AddWithValue("$value", reading.Value!.Value);
                    insertSample.ExecuteNonQuery();
                }

                transaction.Commit();
            },
            cancellationToken);

        await PruneIfDueAsync(timestamp, cancellationToken);
    }

    public async Task<IReadOnlyList<HistorySensor>> GetSensorsAsync(CancellationToken cancellationToken = default)
    {
        return await Task.Run<IReadOnlyList<HistorySensor>>(
            () =>
            {
                using var connection = Open();
                using var command = connection.CreateCommand();
                command.CommandText =
                    """
                    SELECT sensor_id, name, hardware_id, unit, sensor_type, provider, last_recorded_ms
                    FROM sensors
                    WHERE last_recorded_ms > 0
                    ORDER BY name COLLATE NOCASE, hardware_id;
                    """;

                using var reader = command.ExecuteReader();
                var sensors = new List<HistorySensor>();
                while (reader.Read())
                {
                    sensors.Add(new HistorySensor(
                        reader.GetString(0),
                        reader.GetString(1),
                        reader.GetString(2),
                        reader.GetString(3),
                        reader.GetString(4),
                        reader.GetString(5),
                        DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(6))));
                }

                return sensors;
            },
            cancellationToken);
    }

    public async Task<IReadOnlyList<HistorySample>> GetSamplesAsync(
        string sensorId,
        DateTimeOffset from,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sensorId);

        return await Task.Run<IReadOnlyList<HistorySample>>(
            () =>
            {
                using var connection = Open();
                using var command = connection.CreateCommand();
                command.CommandText =
                    """
                    SELECT timestamp_ms, value
                    FROM samples
                    WHERE sensor_id = $id AND timestamp_ms >= $from
                    ORDER BY timestamp_ms;
                    """;
                command.Parameters.AddWithValue("$id", sensorId);
                command.Parameters.AddWithValue("$from", from.ToUnixTimeMilliseconds());

                using var reader = command.ExecuteReader();
                var samples = new List<HistorySample>();
                while (reader.Read())
                {
                    samples.Add(new HistorySample(
                        DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(0)),
                        reader.GetDouble(1)));
                }

                return samples;
            },
            cancellationToken);
    }

    public async Task<int> PruneAsync(DateTimeOffset olderThan, CancellationToken cancellationToken = default)
    {
        return await Task.Run(
            () =>
            {
                using var connection = Open();
                using var command = connection.CreateCommand();
                command.CommandText = "DELETE FROM samples WHERE timestamp_ms < $cutoff;";
                command.Parameters.AddWithValue("$cutoff", olderThan.ToUnixTimeMilliseconds());
                return command.ExecuteNonQuery();
            },
            cancellationToken);
    }

    private SqliteConnection Open()
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = DatabasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Shared,
            Pooling = false,
        }.ToString());
        connection.Open();
        return connection;
    }

    private async Task PruneIfDueAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        lock (_pruneSync)
        {
            if (_lastPrune is { } last && now - last < PruneInterval)
            {
                return;
            }

            _lastPrune = now;
        }

        await PruneAsync(now - _retention, cancellationToken);
    }
}
