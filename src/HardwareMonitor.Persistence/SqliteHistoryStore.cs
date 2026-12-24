using System.Globalization;
using System.Text;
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
    private readonly SemaphoreSlim _gate = new(1, 1);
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
        await _gate.WaitAsync(cancellationToken);
        try
        {
            await Task.Run(() => InitializeCore(), cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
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
        await _gate.WaitAsync(cancellationToken);
        try
        {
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
        }
        finally
        {
            _gate.Release();
        }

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

    public async Task<HistoryOverview> GetOverviewAsync(DateTimeOffset from, CancellationToken cancellationToken = default)
    {
        return await Task.Run(
            () =>
            {
                var fromMs = from.ToUnixTimeMilliseconds();
                using var connection = Open();
                using var command = connection.CreateCommand();
                command.CommandText =
                    """
                    SELECT COUNT(DISTINCT sensor_id), COUNT(*), MIN(timestamp_ms), MAX(timestamp_ms)
                    FROM samples
                    WHERE timestamp_ms >= $from;
                    """;
                command.Parameters.AddWithValue("$from", fromMs);

                using var reader = command.ExecuteReader();
                reader.Read();

                var sensorCount = reader.GetInt32(0);
                var sampleCount = reader.GetInt32(1);
                DateTimeOffset? oldest = reader.IsDBNull(2)
                    ? null
                    : DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(2));
                DateTimeOffset? newest = reader.IsDBNull(3)
                    ? null
                    : DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(3));

                var databaseSize = FileLength(DatabasePath)
                    + FileLength(DatabasePath + "-wal")
                    + FileLength(DatabasePath + "-shm");

                return new HistoryOverview(sensorCount, sampleCount, oldest, newest, databaseSize);
            },
            cancellationToken);
    }

    public async Task<int> ExportCsvAsync(
        string destinationPath,
        DateTimeOffset from,
        string? sensorId = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationPath);

        return await Task.Run(
            () =>
            {
                var directory = Path.GetDirectoryName(destinationPath);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                using var connection = Open();
                using var command = connection.CreateCommand();
                command.CommandText =
                    """
                    SELECT p.sensor_id, s.name, s.hardware_id, s.sensor_type, s.unit, s.provider,
                           p.timestamp_ms, p.value
                    FROM samples p
                    JOIN sensors s ON s.sensor_id = p.sensor_id
                    WHERE p.timestamp_ms >= $from
                      AND ($sensorId IS NULL OR p.sensor_id = $sensorId)
                    ORDER BY p.timestamp_ms, p.sensor_id;
                    """;
                command.Parameters.AddWithValue("$from", from.ToUnixTimeMilliseconds());
                command.Parameters.AddWithValue("$sensorId", (object?)sensorId ?? DBNull.Value);

                using var reader = command.ExecuteReader();
                using var writer = new StreamWriter(
                    destinationPath,
                    append: false,
                    new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
                writer.WriteLine("sensor_id,name,hardware_id,sensor_type,unit,provider,timestamp_utc,value");

                var rows = 0;
                while (reader.Read())
                {
                    var timestamp = DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(6))
                        .UtcDateTime
                        .ToString("O", CultureInfo.InvariantCulture);
                    writer.WriteLine(string.Join(
                        ",",
                        Csv(reader.GetString(0)),
                        Csv(reader.GetString(1)),
                        Csv(reader.GetString(2)),
                        Csv(reader.GetString(3)),
                        Csv(reader.GetString(4)),
                        Csv(reader.GetString(5)),
                        Csv(timestamp),
                        Csv(reader.GetDouble(7).ToString("R", CultureInfo.InvariantCulture))));
                    rows++;
                }

                return rows;
            },
            cancellationToken);
    }

    public async Task BackupAsync(string destinationPath, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationPath);

        await _gate.WaitAsync(cancellationToken);
        try
        {
            await Task.Run(
                () =>
                {
                    var directory = Path.GetDirectoryName(destinationPath);
                    if (!string.IsNullOrEmpty(directory))
                    {
                        Directory.CreateDirectory(directory);
                    }

                    if (File.Exists(destinationPath))
                    {
                        File.Delete(destinationPath);
                    }

                    using var source = Open();
                    using var destination = OpenConnection(destinationPath, SqliteOpenMode.ReadWriteCreate);
                    source.BackupDatabase(destination);
                },
                cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task RestoreAsync(string sourcePath, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourcePath);

        await _gate.WaitAsync(cancellationToken);
        try
        {
            await Task.Run(
                () =>
                {
                    if (!File.Exists(sourcePath))
                    {
                        throw new FileNotFoundException("The selected history backup does not exist.", sourcePath);
                    }

                    using (var validation = OpenConnection(sourcePath, SqliteOpenMode.ReadOnly))
                    {
                        ValidateSchema(validation);
                    }

                    using var source = OpenConnection(sourcePath, SqliteOpenMode.ReadOnly);
                    using var destination = Open();
                    source.BackupDatabase(destination);
                    using var checkpoint = destination.CreateCommand();
                    checkpoint.CommandText = "PRAGMA wal_checkpoint(TRUNCATE);";
                    checkpoint.ExecuteNonQuery();
                },
                cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<int> PruneAsync(DateTimeOffset olderThan, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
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
        finally
        {
            _gate.Release();
        }
    }

    private void InitializeCore()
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
    }

    private SqliteConnection Open() => OpenConnection(DatabasePath, SqliteOpenMode.ReadWriteCreate);

    private static SqliteConnection OpenConnection(string path, SqliteOpenMode mode)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = mode,
            Cache = SqliteCacheMode.Shared,
            Pooling = false,
        }.ToString());
        connection.Open();
        return connection;
    }

    private static void ValidateSchema(SqliteConnection connection)
    {
        var tables = ReadTableColumns(connection, "sensors");
        var sampleColumns = ReadTableColumns(connection, "samples");

        var requiredSensorColumns = new[]
        {
            "sensor_id", "name", "hardware_id", "unit", "sensor_type", "provider", "last_recorded_ms",
        };
        var requiredSampleColumns = new[] { "sensor_id", "timestamp_ms", "value" };

        if (!requiredSensorColumns.All(tables.Contains) || !requiredSampleColumns.All(sampleColumns.Contains))
        {
            throw new InvalidDataException("The selected file is not a Deep Hardware Monitor history database.");
        }
    }

    private static HashSet<string> ReadTableColumns(SqliteConnection connection, string table)
    {
        using var command = connection.CreateCommand();
        command.CommandText = $"PRAGMA table_info({table});";
        using var reader = command.ExecuteReader();
        var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        while (reader.Read())
        {
            columns.Add(reader.GetString(1));
        }

        return columns;
    }

    private static string Csv(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        if (value.IndexOfAny([',', '"', '\r', '\n']) < 0)
        {
            return value;
        }

        return "\"" + value.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
    }

    private static long FileLength(string path)
    {
        try
        {
            return File.Exists(path) ? new FileInfo(path).Length : 0;
        }
        catch
        {
            return 0;
        }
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
