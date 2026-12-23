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
    private const double WarningThresholdPercent = 90;

    public string RuleId => "memory-pressure";

    public IEnumerable<DiagnosticFinding> Evaluate(DiagnosticContext context)
    {
        var load = context.Readings.FirstOrDefault(reading =>
            reading.SensorId.EndsWith(":memory/load", StringComparison.Ordinal)
            && reading.IsAvailable
            && reading.Value is not null);
        if (load?.Value is not { } loadPercent || loadPercent < WarningThresholdPercent)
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
            Evidence = $"The OS reports {loadPercent:0.#}% physical memory load ({availableText}).",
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
