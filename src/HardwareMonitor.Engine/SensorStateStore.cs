using HardwareMonitor.Core.Domain;

namespace HardwareMonitor.Engine;

public sealed record SensorSessionState
{
    public required SensorReading Latest { get; init; }
    public double? Minimum { get; init; }
    public double? Maximum { get; init; }
    public int ValidSampleCount { get; init; }
}

/// <summary>
/// Tracks the latest normalized reading and session min/max per sensor.
/// Only available, finite values contribute to session statistics.
/// </summary>
public sealed class SensorStateStore
{
    private readonly object _sync = new();
    private readonly Dictionary<string, SensorSessionState> _states = new(StringComparer.Ordinal);

    public void Update(IEnumerable<SensorReading> readings)
    {
        ArgumentNullException.ThrowIfNull(readings);

        lock (_sync)
        {
            foreach (var reading in readings)
            {
                if (!_states.TryGetValue(reading.SensorId, out var existing))
                {
                    _states[reading.SensorId] = CreateState(reading);
                    continue;
                }

                var min = existing.Minimum;
                var max = existing.Maximum;
                var count = existing.ValidSampleCount;

                if (reading.IsAvailable && reading.Value is { } value && double.IsFinite(value))
                {
                    min = min is null ? value : Math.Min(min.Value, value);
                    max = max is null ? value : Math.Max(max.Value, value);
                    count++;
                }

                _states[reading.SensorId] = existing with
                {
                    Latest = reading,
                    Minimum = min,
                    Maximum = max,
                    ValidSampleCount = count,
                };
            }
        }
    }

    public IReadOnlyList<SensorSessionState> Snapshot()
    {
        lock (_sync)
        {
            return _states.Values.ToList();
        }
    }

    public bool TryGet(string sensorId, out SensorSessionState? state)
    {
        lock (_sync)
        {
            return _states.TryGetValue(sensorId, out state);
        }
    }

    public void Clear()
    {
        lock (_sync)
        {
            _states.Clear();
        }
    }

    private static SensorSessionState CreateState(SensorReading reading)
    {
        if (reading.IsAvailable && reading.Value is { } value && double.IsFinite(value))
        {
            return new SensorSessionState
            {
                Latest = reading,
                Minimum = value,
                Maximum = value,
                ValidSampleCount = 1,
            };
        }

        return new SensorSessionState
        {
            Latest = reading,
            Minimum = null,
            Maximum = null,
            ValidSampleCount = 0,
        };
    }
}
