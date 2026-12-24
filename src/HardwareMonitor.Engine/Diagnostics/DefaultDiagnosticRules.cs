using HardwareMonitor.Core.Abstractions;
using HardwareMonitor.Core.Domain;

namespace HardwareMonitor.Engine.Diagnostics;

public sealed class ProviderStateRule : IDiagnosticRule
{
    public string RuleId => "provider-state";

    public IEnumerable<DiagnosticFinding> Evaluate(DiagnosticContext context)
    {
        foreach (var provider in context.Providers)
        {
            if (provider.State is not (ProviderState.Failed or ProviderState.Unavailable))
            {
                continue;
            }

            yield return new DiagnosticFinding
            {
                RuleId = RuleId,
                Title = $"Provider {ProviderNames.Display(provider.ProviderId)} is {provider.State.ToString().ToLowerInvariant()}",
                Severity = provider.State == ProviderState.Failed
                    ? DiagnosticSeverity.Critical
                    : DiagnosticSeverity.Warning,
                Confidence = DiagnosticConfidence.Confirmed,
                Evidence = provider.Message ?? "The provider did not supply a message.",
                Recommendation = "Check the provider log and whether required access or drivers are available.",
                DetectedAt = context.Now,
            };
        }
    }
}

public sealed class StaleReadingsRule : IDiagnosticRule
{
    public string RuleId => "stale-readings";

    public IEnumerable<DiagnosticFinding> Evaluate(DiagnosticContext context)
    {
        var stale = context.Readings.Where(reading => reading.IsStale).ToList();
        if (stale.Count == 0)
        {
            yield break;
        }

        var examples = string.Join(", ", stale.Take(5).Select(reading => reading.Name));
        yield return new DiagnosticFinding
        {
            RuleId = RuleId,
            Title = "Some sensor readings are stale",
            Severity = DiagnosticSeverity.Warning,
            Confidence = DiagnosticConfidence.Confirmed,
            Evidence = $"{stale.Count} of {context.Readings.Count} readings are older than {context.StaleAfter.TotalSeconds:0} s. Examples: {examples}.",
            Recommendation = "Check provider health and the configured refresh interval.",
            DetectedAt = context.Now,
        };
    }
}

public sealed class SuspectValueRule : IDiagnosticRule
{
    public string RuleId => "suspect-values";

    public IEnumerable<DiagnosticFinding> Evaluate(DiagnosticContext context)
    {
        var suspect = context.Readings
            .Where(reading => reading.Quality == ReadingQuality.SuspectZero)
            .ToList();
        if (suspect.Count == 0)
        {
            yield break;
        }

        var names = string.Join(", ", suspect.Select(reading => reading.Name).Distinct(StringComparer.OrdinalIgnoreCase));
        yield return new DiagnosticFinding
        {
            RuleId = RuleId,
            Title = "Some values are unverified",
            Severity = DiagnosticSeverity.Info,
            Confidence = DiagnosticConfidence.Possible,
            Evidence = $"{suspect.Count} reading(s) reported implausible values: {names}. The values are preserved but not treated as reliable.",
            Recommendation = "CPU power counters can report 0 W without elevated access. Restart Deep Hardware Monitor as administrator, then re-check before relying on these values.",
            DetectedAt = context.Now,
        };
    }
}

public sealed class MemoryPressureRule : IDiagnosticRule
{
    public string RuleId => "memory-pressure";

    public IEnumerable<DiagnosticFinding> Evaluate(DiagnosticContext context)
    {
        var warningThreshold = context.Thresholds.MemoryLoadWarningPercent;
        var load = context.Readings.FirstOrDefault(reading =>
            reading.SensorId.EndsWith(":memory/load", StringComparison.Ordinal)
            && reading.IsAvailable
            && reading.Value is not null);
        if (load?.Value is not { } loadPercent || loadPercent < warningThreshold)
        {
            yield break;
        }

        var available = context.Readings.FirstOrDefault(reading =>
            reading.SensorId.EndsWith(":memory/available", StringComparison.Ordinal)
            && reading.IsAvailable
            && reading.Value is not null);

        var availableText = available?.Value is { } availableGb
            ? $"{availableGb:0.##} GB available"
            : "available memory was not reported";

        yield return new DiagnosticFinding
        {
            RuleId = RuleId,
            Title = "High physical memory load",
            Severity = DiagnosticSeverity.Warning,
            Confidence = DiagnosticConfidence.StrongEvidence,
            Evidence = $"The OS reports {loadPercent:0.#}% physical memory load ({availableText}); configured warning threshold is {warningThreshold:0}%.",
            Recommendation = "Close memory-heavy applications or add RAM. This application does not change memory or paging settings.",
            DetectedAt = context.Now,
        };
    }
}

public sealed class CpuThermalAvailabilityRule : IDiagnosticRule
{
    public string RuleId => "cpu-thermal-availability";

    public IEnumerable<DiagnosticFinding> Evaluate(DiagnosticContext context)
    {
        foreach (var cpu in context.Devices.Where(device => device.Category == HardwareCategory.Cpu))
        {
            var cpuTemperatures = context.Readings.Where(reading =>
                reading.HardwareId == cpu.HardwareId
                && reading.SensorType == SensorTypes.Temperature).ToList();
            if (cpuTemperatures.Count == 0 || cpuTemperatures.Any(reading => reading.IsAvailable))
            {
                continue;
            }

            yield return new DiagnosticFinding
            {
                RuleId = RuleId,
                Title = "CPU temperature is unavailable",
                Severity = DiagnosticSeverity.Info,
                Confidence = DiagnosticConfidence.Possible,
                HardwareId = cpu.HardwareId,
                Evidence = $"All {cpuTemperatures.Count} CPU temperature sensors are unavailable. Per-core CPU die temperatures require elevated monitoring access.",
                Recommendation = "Restart Deep Hardware Monitor as administrator, then re-initialize monitoring. No threshold is being assumed.",
                DetectedAt = context.Now,
            };
        }
    }
}

public sealed class ThermalThresholdRule : IDiagnosticRule
{
    public string RuleId => "thermal-thresholds";

    public IEnumerable<DiagnosticFinding> Evaluate(DiagnosticContext context)
    {
        var thresholds = context.Thresholds;
        var categories = context.Devices
            .GroupBy(device => device.HardwareId, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First().Category, StringComparer.Ordinal);

        var cpuTemp = Hottest(context, categories, HardwareCategory.Cpu);
        if (cpuTemp is not null && cpuTemp.Value.Value is { } cpuValue)
        {
            if (cpuValue >= thresholds.CpuTemperatureWarningCelsius)
            {
                var critical = cpuValue >= thresholds.CpuTemperatureWarningCelsius + 10;
                yield return new DiagnosticFinding
                {
                    RuleId = RuleId,
                    Title = critical ? "CPU temperature is critically high" : "CPU temperature is high",
                    Severity = critical ? DiagnosticSeverity.Critical : DiagnosticSeverity.Warning,
                    Confidence = DiagnosticConfidence.StrongEvidence,
                    HardwareId = cpuTemp.Value.HardwareId,
                    Evidence = $"Highest CPU temperature is {cpuValue:0.#} °C ({cpuTemp.Value.Name}), at or above the configured {thresholds.CpuTemperatureWarningCelsius:0} °C warning threshold.",
                    Recommendation = "Check cooling, airflow and dust. If the temperature stays high under load, reduce sustained load or inspect the thermal solution.",
                    DetectedAt = context.Now,
                };
            }
        }

        var gpuTemp = Hottest(context, categories, HardwareCategory.Gpu);
        if (gpuTemp is not null && gpuTemp.Value.Value is { } gpuValue)
        {
            if (gpuValue >= thresholds.GpuTemperatureWarningCelsius)
            {
                var critical = gpuValue >= thresholds.GpuTemperatureWarningCelsius + 10;
                yield return new DiagnosticFinding
                {
                    RuleId = RuleId,
                    Title = critical ? "GPU temperature is critically high" : "GPU temperature is high",
                    Severity = critical ? DiagnosticSeverity.Critical : DiagnosticSeverity.Warning,
                    Confidence = DiagnosticConfidence.StrongEvidence,
                    HardwareId = gpuTemp.Value.HardwareId,
                    Evidence = $"Highest GPU temperature is {gpuValue:0.#} °C ({gpuTemp.Value.Name}), at or above the configured {thresholds.GpuTemperatureWarningCelsius:0} °C warning threshold.",
                    Recommendation = "Check GPU fans, airflow and ambient temperature. Reduce sustained graphics load if the warning persists.",
                    DetectedAt = context.Now,
                };
            }
        }

        var storageTemp = context.Readings
            .Where(reading => reading.Provider == ProviderNames.WindowsStorageProviderId
                && reading.SensorType == SensorTypes.Temperature
                && reading.IsAvailable
                && reading.Value is not null)
            .OrderByDescending(reading => reading.Value)
            .FirstOrDefault();
        if (storageTemp?.Value is { } storageValue && storageValue >= thresholds.StorageTemperatureWarningCelsius)
        {
            var critical = storageValue >= thresholds.StorageTemperatureWarningCelsius + 10;
            yield return new DiagnosticFinding
            {
                RuleId = RuleId,
                Title = critical ? "Storage temperature is critically high" : "Storage temperature is high",
                Severity = critical ? DiagnosticSeverity.Critical : DiagnosticSeverity.Warning,
                Confidence = DiagnosticConfidence.StrongEvidence,
                HardwareId = storageTemp.HardwareId,
                Evidence = $"Drive temperature is {storageValue:0.#} °C ({storageTemp.Name}), at or above the configured {thresholds.StorageTemperatureWarningCelsius:0} °C warning threshold.",
                Recommendation = "Improve drive airflow and check for heavy sustained write activity. Some NVMe drives report higher temperatures under normal load; use the configured threshold to match your device.",
                DetectedAt = context.Now,
            };
        }
    }

    private static (string HardwareId, string Name, double? Value)? Hottest(
        DiagnosticContext context,
        IReadOnlyDictionary<string, HardwareCategory> categories,
        HardwareCategory category)
    {
        var candidate = context.Readings
            .Where(reading => reading.SensorType == SensorTypes.Temperature
                && reading.IsAvailable
                && reading.Value is not null
                && categories.TryGetValue(reading.HardwareId, out var actual)
                && actual == category)
            .OrderByDescending(reading => reading.Value)
            .FirstOrDefault();
        return candidate is null ? null : (candidate.HardwareId, candidate.Name, candidate.Value);
    }
}

public sealed class CpuThrottlingRiskRule : IDiagnosticRule
{
    private const double LoadThresholdPercent = 70;

    public string RuleId => "cpu-throttling-risk";

    public IEnumerable<DiagnosticFinding> Evaluate(DiagnosticContext context)
    {
        var cpuIds = context.Devices
            .Where(device => device.Category == HardwareCategory.Cpu)
            .Select(device => device.HardwareId)
            .ToHashSet(StringComparer.Ordinal);
        var load = context.Readings.FirstOrDefault(reading =>
            reading.SensorType == SensorTypes.Load
            && reading.Name == "CPU Total"
            && reading.IsAvailable
            && reading.Value is not null);
        if (load?.Value is not { } loadPercent || loadPercent < LoadThresholdPercent)
        {
            yield break;
        }

        var hottest = context.Readings
            .Where(reading => reading.SensorType == SensorTypes.Temperature
                && reading.IsAvailable
                && reading.Value is not null
                && cpuIds.Contains(reading.HardwareId))
            .OrderByDescending(reading => reading.Value)
            .FirstOrDefault();
        if (hottest?.Value is not { } temp
            || temp < context.Thresholds.CpuTemperatureWarningCelsius)
        {
            yield break;
        }

        yield return new DiagnosticFinding
        {
            RuleId = RuleId,
            Title = "Possible CPU thermal throttling risk",
            Severity = DiagnosticSeverity.Info,
            Confidence = DiagnosticConfidence.Possible,
            HardwareId = hottest.HardwareId,
            Evidence = $"CPU total load is {loadPercent:0.#}% at {temp:0.#} °C ({hottest.Name}), at or above the configured {context.Thresholds.CpuTemperatureWarningCelsius:0} °C threshold. Clock throttling cannot be confirmed from temperature and load alone.",
            Recommendation = "Watch per-core clocks under sustained load and verify cooling. This is advisory, not proof of throttling.",
            DetectedAt = context.Now,
        };
    }
}

public sealed class CoreLoadImbalanceRule : IDiagnosticRule
{
    private const double MinimumBusyPercent = 30;

    public string RuleId => "core-load-imbalance";

    public IEnumerable<DiagnosticFinding> Evaluate(DiagnosticContext context)
    {
        var cpuIds = context.Devices
            .Where(device => device.Category == HardwareCategory.Cpu)
            .Select(device => device.HardwareId)
            .ToHashSet(StringComparer.Ordinal);
        var coreLoads = context.Readings
            .Where(reading => reading.SensorType == SensorTypes.Load
                && reading.IsAvailable
                && reading.Value is not null
                && cpuIds.Contains(reading.HardwareId)
                && reading.Name.StartsWith("CPU Core #", StringComparison.OrdinalIgnoreCase)
                && !reading.Name.Contains("Thread", StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (coreLoads.Count < 2)
        {
            yield break;
        }

        var busiest = coreLoads.OrderByDescending(reading => reading.Value).First();
        var idlest = coreLoads.OrderBy(reading => reading.Value).First();
        var spread = (busiest.Value ?? 0) - (idlest.Value ?? 0);
        if ((busiest.Value ?? 0) < MinimumBusyPercent
            || spread < context.Thresholds.CoreLoadImbalancePercent)
        {
            yield break;
        }

        yield return new DiagnosticFinding
        {
            RuleId = RuleId,
            Title = "CPU core load is uneven",
            Severity = DiagnosticSeverity.Info,
            Confidence = DiagnosticConfidence.Possible,
            HardwareId = busiest.HardwareId,
            Evidence = $"Core load ranges from {idlest.Value:0.#}% ({idlest.Name}) to {busiest.Value:0.#}% ({busiest.Name}); spread {spread:0.#} points meets the configured {context.Thresholds.CoreLoadImbalancePercent:0}-point threshold.",
            Recommendation = "This is normal during single-threaded work. If it persists while the system is idle, check background processes and Windows power/scheduling settings.",
            DetectedAt = context.Now,
        };
    }
}

public sealed class FanAnomalyRule : IDiagnosticRule
{
    private const double LoadThresholdPercent = 60;
    private const double StalledRpmThreshold = 200;

    public string RuleId => "fan-anomaly";

    public IEnumerable<DiagnosticFinding> Evaluate(DiagnosticContext context)
    {
        var fans = context.Readings
            .Where(reading => reading.SensorType == SensorTypes.Fan
                && reading.IsAvailable
                && reading.Value is not null)
            .ToList();
        if (fans.Count == 0)
        {
            yield break;
        }

        var maxLoad = context.Readings
            .Where(reading => reading.SensorType == SensorTypes.Load
                && reading.IsAvailable
                && reading.Value is not null
                && (reading.Name == "CPU Total" || reading.Name == "GPU Core"))
            .Select(reading => reading.Value ?? 0)
            .DefaultIfEmpty(0)
            .Max();
        if (maxLoad < LoadThresholdPercent)
        {
            yield break;
        }

        var lowFans = fans.Where(fan => (fan.Value ?? 0) < StalledRpmThreshold).ToList();
        if (lowFans.Count == 0)
        {
            yield break;
        }

        var fanText = string.Join(", ", lowFans.Select(fan => $"{fan.Name} {fan.Value ?? 0:0} RPM"));
        yield return new DiagnosticFinding
        {
            RuleId = RuleId,
            Title = "Fan RPM is very low under load",
            Severity = DiagnosticSeverity.Warning,
            Confidence = DiagnosticConfidence.Possible,
            Evidence = $"System load reaches {maxLoad:0.#}% while fans report: {fanText}. Some devices do not report fans or stop them at low temperatures.",
            Recommendation = "Verify the fan actually spins and check BIOS/fan-curve settings. If the device does not expose fan sensors reliably, treat this as advisory.",
            DetectedAt = context.Now,
        };
    }
}

public sealed class StorageHealthRule : IDiagnosticRule
{
    public string RuleId => "storage-health";

    public IEnumerable<DiagnosticFinding> Evaluate(DiagnosticContext context)
    {
        var storage = context.Readings
            .Where(reading => reading.Provider == ProviderNames.WindowsStorageProviderId && reading.IsAvailable)
            .ToList();
        if (storage.Count == 0)
        {
            yield break;
        }

        var wear = storage.FirstOrDefault(reading =>
            reading.SensorId.EndsWith(":wear", StringComparison.Ordinal) && reading.Value is not null);
        if (wear?.Value is { } wearPercent && wearPercent >= context.Thresholds.StorageWearWarningPercent)
        {
            yield return new DiagnosticFinding
            {
                RuleId = RuleId,
                Title = "Storage wear is high",
                Severity = DiagnosticSeverity.Warning,
                Confidence = DiagnosticConfidence.StrongEvidence,
                HardwareId = wear.HardwareId,
                Evidence = $"{wear.Name} is {wearPercent:0.#}%, at or above the configured {context.Thresholds.StorageWearWarningPercent:0}% warning threshold.",
                Recommendation = "Back up important data and plan drive replacement if wear continues to increase.",
                DetectedAt = context.Now,
            };
        }

        var uncorrected = storage
            .Where(reading => reading.SensorId.Contains("uncorrected", StringComparison.OrdinalIgnoreCase)
                && reading.Value is > 0)
            .ToList();
        if (uncorrected.Count > 0)
        {
            var details = string.Join(", ", uncorrected.Select(reading => $"{reading.Name} {reading.Value:0}"));
            yield return new DiagnosticFinding
            {
                RuleId = RuleId,
                Title = "Storage reports uncorrected errors",
                Severity = DiagnosticSeverity.Warning,
                Confidence = DiagnosticConfidence.StrongEvidence,
                HardwareId = uncorrected[0].HardwareId,
                Evidence = $"Drive reliability counters report uncorrected errors: {details}.",
                Recommendation = "Back up important data immediately and check the drive using the manufacturer's diagnostic tool.",
                DetectedAt = context.Now,
            };
        }
    }
}

public sealed class StorageInventoryWarningRule : IDiagnosticRule
{
    public string RuleId => "storage-health-status";

    public IEnumerable<DiagnosticFinding> Evaluate(DiagnosticContext context)
    {
        var section = context.Inventory?.Sections.FirstOrDefault(item =>
            string.Equals(item.Title, "Storage health", StringComparison.OrdinalIgnoreCase));
        if (section is null)
        {
            yield break;
        }

        string disk = "Storage device";
        string? health = null;
        string? operational = null;

        foreach (var item in section.Items)
        {
            if (item.Label == "Disk")
            {
                foreach (var finding in EvaluateDisk(disk, health, operational, context.Now))
                {
                    yield return finding;
                }

                disk = item.Value;
                health = null;
                operational = null;
            }
            else if (item.Label == "Health")
            {
                health = item.Value;
            }
            else if (item.Label == "Operational status")
            {
                operational = item.Value;
            }
        }

        foreach (var finding in EvaluateDisk(disk, health, operational, context.Now))
        {
            yield return finding;
        }
    }

    private IEnumerable<DiagnosticFinding> EvaluateDisk(
        string disk,
        string? health,
        string? operational,
        DateTimeOffset now)
    {
        var unhealthy = string.Equals(health, "Unhealthy", StringComparison.OrdinalIgnoreCase);
        var warning = string.Equals(health, "Warning", StringComparison.OrdinalIgnoreCase);
        var operationalBad = operational is not null
            && (operational.Contains("Predictive failure", StringComparison.OrdinalIgnoreCase)
                || operational.Contains("Degraded", StringComparison.OrdinalIgnoreCase)
                || operational.Contains("Error", StringComparison.OrdinalIgnoreCase));

        if (!unhealthy && !warning && !operationalBad)
        {
            yield break;
        }

        yield return new DiagnosticFinding
        {
            RuleId = RuleId,
            Title = unhealthy ? "Storage reports an unhealthy state" : "Storage reports a warning state",
            Severity = unhealthy ? DiagnosticSeverity.Critical : DiagnosticSeverity.Warning,
            Confidence = DiagnosticConfidence.Confirmed,
            Evidence = $"{disk}: Windows Storage reports health '{health ?? "Unknown"}' and operational status '{operational ?? "Unknown"}'.",
            Recommendation = "Back up important data and inspect the drive with the manufacturer's diagnostic tool.",
            DetectedAt = now,
        };
    }
}

public sealed class MemoryConfigurationRule : IDiagnosticRule
{
    public string RuleId => "memory-configuration";

    public IEnumerable<DiagnosticFinding> Evaluate(DiagnosticContext context)
    {
        var section = context.Inventory?.Sections.FirstOrDefault(item =>
            string.Equals(item.Title, "Memory modules", StringComparison.OrdinalIgnoreCase));
        if (section is null)
        {
            yield break;
        }

        foreach (var item in section.Items)
        {
            var parts = item.Value.Split('|', StringSplitOptions.TrimEntries);
            if (parts.Length < 4)
            {
                continue;
            }

            var rated = ParseFirstNumber(parts[2]);
            var configured = ParseFirstNumber(parts[3]);
            if (rated is not { } ratedRate || configured is not { } configuredRate
                || configuredRate <= 0 || ratedRate <= configuredRate)
            {
                continue;
            }

            yield return new DiagnosticFinding
            {
                RuleId = RuleId,
                Title = "Memory is configured below module capability",
                Severity = DiagnosticSeverity.Info,
                Confidence = DiagnosticConfidence.Possible,
                Evidence = $"{item.Label}: module rate is {parts[2]}, configured rate is {parts[3]}. The configured data rate is below the module's reported capability.",
                Recommendation = "When available and supported by the motherboard and CPU, check BIOS/UEFI memory profile settings (XMP/EXPO). Deep Hardware Monitor is read-only and never changes memory settings.",
                DetectedAt = context.Now,
            };
        }
    }

    private static int? ParseFirstNumber(string value)
    {
        var candidate = value;
        var dash = candidate.LastIndexOf('-');
        if (dash >= 0 && dash < candidate.Length - 1)
        {
            candidate = candidate[(dash + 1)..];
        }

        var digits = new string(candidate.SkipWhile(ch => !char.IsDigit(ch)).TakeWhile(char.IsDigit).ToArray());
        return int.TryParse(digits, out var number) ? number : null;
    }
}

public sealed class LiveDataAvailabilityRule : IDiagnosticRule
{
    public string RuleId => "live-data-availability";

    public IEnumerable<DiagnosticFinding> Evaluate(DiagnosticContext context)
    {
        if (context.Readings.Count == 0)
        {
            yield return new DiagnosticFinding
            {
                RuleId = RuleId,
                Title = "No sensors were discovered",
                Severity = DiagnosticSeverity.Critical,
                Confidence = DiagnosticConfidence.Confirmed,
                Evidence = "No provider returned any sensor readings.",
                Recommendation = "Check provider initialization and hardware access.",
                DetectedAt = context.Now,
            };
            yield break;
        }

        if (context.Readings.Any(reading => reading.IsAvailable))
        {
            yield break;
        }

        yield return new DiagnosticFinding
        {
            RuleId = RuleId,
            Title = "No live sensor values",
            Severity = DiagnosticSeverity.Critical,
            Confidence = DiagnosticConfidence.Confirmed,
            Evidence = $"{context.Readings.Count} sensors were discovered but every value is unavailable.",
            Recommendation = "Check provider access requirements and messages.",
            DetectedAt = context.Now,
        };
    }
}
