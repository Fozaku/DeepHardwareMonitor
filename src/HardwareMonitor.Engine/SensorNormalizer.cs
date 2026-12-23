using HardwareMonitor.Core.Domain;

namespace HardwareMonitor.Engine;

/// <summary>
/// Validates provider readings and normalizes units/sensor types without inventing values.
/// Missing, non-finite or provider-unavailable readings become explicitly unavailable.
/// </summary>
public sealed class SensorNormalizer
{
    private static readonly Dictionary<string, string> UnitAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["°C"] = Units.Celsius,
        ["C"] = Units.Celsius,
        ["Celsius"] = Units.Celsius,
        ["%"] = Units.Percent,
        ["Percent"] = Units.Percent,
        ["MHz"] = Units.Megahertz,
        ["Hz"] = Units.Hertz,
        ["W"] = Units.Watt,
        ["Watt"] = Units.Watt,
        ["mWh"] = Units.MilliwattHour,
        ["V"] = Units.Volt,
        ["Volt"] = Units.Volt,
        ["A"] = Units.Ampere,
        ["Amp"] = Units.Ampere,
        ["RPM"] = Units.Rpm,
        ["GB"] = Units.Gigabyte,
        ["MB"] = Units.Megabyte,
        ["B/s"] = Units.BytesPerSecond,
        ["s"] = Units.Second,
        ["dBA"] = Units.DecibelA,
        ["L/h"] = Units.LitersPerHour,
    };

    private static readonly Dictionary<string, string> SensorTypeAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        [SensorTypes.Temperature] = SensorTypes.Temperature,
        [SensorTypes.Load] = SensorTypes.Load,
        [SensorTypes.Clock] = SensorTypes.Clock,
        [SensorTypes.Power] = SensorTypes.Power,
        [SensorTypes.Voltage] = SensorTypes.Voltage,
        [SensorTypes.Current] = SensorTypes.Current,
        [SensorTypes.Fan] = SensorTypes.Fan,
        [SensorTypes.Frequency] = SensorTypes.Frequency,
        [SensorTypes.Flow] = SensorTypes.Flow,
        [SensorTypes.Control] = SensorTypes.Control,
        [SensorTypes.Level] = SensorTypes.Level,
        [SensorTypes.Factor] = SensorTypes.Factor,
        [SensorTypes.Data] = SensorTypes.Data,
        [SensorTypes.SmallData] = SensorTypes.SmallData,
        [SensorTypes.Throughput] = SensorTypes.Throughput,
        [SensorTypes.TimeSpan] = SensorTypes.TimeSpan,
        [SensorTypes.Energy] = SensorTypes.Energy,
        [SensorTypes.Noise] = SensorTypes.Noise,
        [SensorTypes.Other] = SensorTypes.Other,
    };

    public SensorReading Normalize(SensorReading reading, DateTimeOffset now, TimeSpan staleAfter)
    {
        ArgumentNullException.ThrowIfNull(reading);
        if (string.IsNullOrWhiteSpace(reading.SensorId))
        {
            throw new ArgumentException("SensorId must not be blank.", nameof(reading));
        }

        if (string.IsNullOrWhiteSpace(reading.HardwareId))
        {
            throw new ArgumentException("HardwareId must not be blank.", nameof(reading));
        }

        if (string.IsNullOrWhiteSpace(reading.Name))
        {
            throw new ArgumentException("Name must not be blank.", nameof(reading));
        }

        if (string.IsNullOrWhiteSpace(reading.Provider))
        {
            throw new ArgumentException("Provider must not be blank.", nameof(reading));
        }

        var value = reading.Value;
        var isAvailable = reading.IsAvailable;
        var note = reading.AvailabilityNote;

        if (value is { } numeric && !double.IsFinite(numeric))
        {
            value = null;
            isAvailable = false;
            note = AppendNote(note, "Non-finite value reported by provider");
        }

        if (!isAvailable)
        {
            if (value is not null)
            {
                value = null;
                note = AppendNote(note, "Marked unavailable by provider");
            }
            else
            {
                note = AppendNote(note, "Value not reported");
            }
        }
        else if (value is null)
        {
            isAvailable = false;
            note = AppendNote(note, "Value not reported");
        }

        var isStale = reading.IsStale
            || reading.Timestamp == default
            || now - reading.Timestamp > staleAfter;

        if (isStale)
        {
            note = AppendNote(note, "Stale reading");
        }

        return reading with
        {
            SensorId = reading.SensorId.Trim(),
            HardwareId = reading.HardwareId.Trim(),
            Name = reading.Name.Trim(),
            Provider = reading.Provider.Trim(),
            SensorType = CanonicalSensorType(reading.SensorType),
            Unit = CanonicalUnit(reading.Unit),
            Value = value,
            IsAvailable = isAvailable,
            IsStale = isStale,
            AvailabilityNote = note,
        };
    }

    public IReadOnlyList<SensorReading> NormalizeMany(
        IEnumerable<SensorReading> readings,
        DateTimeOffset now,
        TimeSpan staleAfter)
    {
        ArgumentNullException.ThrowIfNull(readings);
        return readings.Select(reading => Normalize(reading, now, staleAfter)).ToList();
    }

    public static string CanonicalSensorType(string? sensorType)
    {
        var trimmed = sensorType?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return SensorTypes.Other;
        }

        return SensorTypeAliases.TryGetValue(trimmed, out var canonical) ? canonical : trimmed;
    }

    public static string CanonicalUnit(string? unit)
    {
        var trimmed = unit?.Trim();
        if (string.IsNullOrEmpty(trimmed) || trimmed == Units.None)
        {
            return Units.None;
        }

        return UnitAliases.TryGetValue(trimmed, out var canonical) ? canonical : trimmed;
    }

    private static string AppendNote(string? existing, string note)
    {
        if (string.IsNullOrWhiteSpace(existing))
        {
            return note;
        }

        return existing.Contains(note, StringComparison.OrdinalIgnoreCase)
            ? existing
            : $"{existing}; {note}";
    }
}
