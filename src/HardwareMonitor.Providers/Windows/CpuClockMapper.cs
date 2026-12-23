using HardwareMonitor.Core.Domain;

namespace HardwareMonitor.Providers.Windows;

public sealed record LogicalProcessorCounterSample(
    int LogicalIndex,
    double NominalFrequencyMhz,
    double PerformancePercent);

public static class CpuClockMapper
{
    public static IReadOnlyList<SensorReading> MapReadings(
        string providerId,
        string providerVersion,
        string hardwareId,
        CpuIdentitySnapshot identity,
        IReadOnlyDictionary<int, LogicalProcessorCounterSample> samples,
        DateTimeOffset timestamp)
    {
        var readings = new List<SensorReading>();
        var coreClocks = new List<double>();

        if (identity.Cores.Count > 0)
        {
            foreach (var core in identity.Cores)
            {
                var threadClocks = new List<double>();
                foreach (var logicalIndex in core.LogicalProcessorIndices)
                {
                    if (!samples.TryGetValue(logicalIndex, out var sample))
                    {
                        continue;
                    }

                    var clockMhz = ComputeEffectiveMhz(sample);
                    if (clockMhz is { } mhz)
                    {
                        threadClocks.Add(mhz);
                    }
                }

                double? coreClock = threadClocks.Count > 0 ? threadClocks.Max() : null;
                if (coreClock is { } validCoreClock)
                {
                    coreClocks.Add(validCoreClock);
                }

                readings.Add(new SensorReading
                {
                    SensorId = $"{providerId}:clock/core-{core.CoreIndex}",
                    HardwareId = hardwareId,
                    Name = core.Label,
                    SensorType = SensorTypes.Clock,
                    Value = coreClock,
                    Unit = Units.Megahertz,
                    Provider = providerId,
                    ProviderVersion = providerVersion,
                    NativeSensorId = $"pdh:core-{core.CoreIndex}",
                    Timestamp = timestamp,
                    IsAvailable = coreClock.HasValue,
                    IsStale = false,
                    Quality = coreClock.HasValue ? ReadingQuality.OsReported : ReadingQuality.Measured,
                    AvailabilityNote = coreClock.HasValue
                        ? "Derived from live system processor performance counters"
                        : "Processor performance counter did not return a sample for this core",
                    ValueOrigin = ValueOrigin.Derived,
                });
            }
        }
        else
        {
            foreach (var pair in samples.OrderBy(item => item.Key))
            {
                var clockMhz = ComputeEffectiveMhz(pair.Value);
                if (clockMhz is { } validClock)
                {
                    coreClocks.Add(validClock);
                }

                readings.Add(new SensorReading
                {
                    SensorId = $"{providerId}:clock/cpu-{pair.Key}",
                    HardwareId = hardwareId,
                    Name = $"CPU #{pair.Key + 1}",
                    SensorType = SensorTypes.Clock,
                    Value = clockMhz,
                    Unit = Units.Megahertz,
                    Provider = providerId,
                    ProviderVersion = providerVersion,
                    NativeSensorId = $"pdh:cpu-{pair.Key}",
                    Timestamp = timestamp,
                    IsAvailable = clockMhz.HasValue,
                    IsStale = false,
                    Quality = clockMhz.HasValue ? ReadingQuality.OsReported : ReadingQuality.Measured,
                    AvailabilityNote = clockMhz.HasValue
                        ? "Derived from live system processor performance counters"
                        : "Processor performance counter unavailable",
                    ValueOrigin = ValueOrigin.Derived,
                });
            }
        }

        double? averageClock = coreClocks.Count > 0 ? coreClocks.Average() : null;
        readings.Add(new SensorReading
        {
            SensorId = $"{providerId}:clock/average",
            HardwareId = hardwareId,
            Name = "CPU Average Clock",
            SensorType = SensorTypes.Clock,
            Value = averageClock,
            Unit = Units.Megahertz,
            Provider = providerId,
            ProviderVersion = providerVersion,
            NativeSensorId = "pdh:clock-average",
            Timestamp = timestamp,
            IsAvailable = averageClock.HasValue,
            IsStale = false,
            Quality = averageClock.HasValue ? ReadingQuality.OsReported : ReadingQuality.Measured,
            AvailabilityNote = averageClock.HasValue
                ? "Average across physical cores from live system counters"
                : "Processor performance counter unavailable",
            ValueOrigin = ValueOrigin.Derived,
        });

        var perfValues = samples.Values
            .Select(sample => sample.PerformancePercent)
            .Where(percent => double.IsFinite(percent) && percent >= 0)
            .ToList();
        double? avgPerf = perfValues.Count > 0 ? perfValues.Average() : null;

        readings.Add(new SensorReading
        {
            SensorId = $"{providerId}:factor/performance",
            HardwareId = hardwareId,
            Name = "CPU Performance Multiplier",
            SensorType = SensorTypes.Level,
            Value = avgPerf,
            Unit = Units.Percent,
            Provider = providerId,
            ProviderVersion = providerVersion,
            NativeSensorId = "pdh:perf-percent",
            Timestamp = timestamp,
            IsAvailable = avgPerf.HasValue,
            IsStale = false,
            Quality = avgPerf.HasValue ? ReadingQuality.OsReported : ReadingQuality.Measured,
            AvailabilityNote = avgPerf.HasValue
                ? "Live processor performance relative to nominal clock"
                : "Processor performance counter unavailable",
            ValueOrigin = ValueOrigin.OsReported,
        });

        return readings;
    }

    public static double? ComputeEffectiveMhz(LogicalProcessorCounterSample sample)
    {
        if (!double.IsFinite(sample.NominalFrequencyMhz) || sample.NominalFrequencyMhz <= 0)
        {
            return null;
        }

        if (!double.IsFinite(sample.PerformancePercent) || sample.PerformancePercent < 0)
        {
            return null;
        }

        return Math.Round(sample.NominalFrequencyMhz * (sample.PerformancePercent / 100.0), 1);
    }
}
