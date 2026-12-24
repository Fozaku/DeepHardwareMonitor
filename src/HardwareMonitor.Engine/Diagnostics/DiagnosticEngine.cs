using HardwareMonitor.Core.Abstractions;
using HardwareMonitor.Core.Domain;

namespace HardwareMonitor.Engine.Diagnostics;

/// <summary>
/// Runs every diagnostic rule, isolating rule failures so one bug cannot break the
/// diagnostics page. Findings are ordered by severity.
/// </summary>
public sealed class DiagnosticEngine : IDiagnosticsService
{
    private readonly IReadOnlyList<IDiagnosticRule> _rules;

    public DiagnosticEngine(IEnumerable<IDiagnosticRule>? rules = null)
    {
        _rules = (rules ?? CreateDefaultRules()).ToList();
    }

    public static IReadOnlyList<IDiagnosticRule> CreateDefaultRules() =>
    [
        new ProviderStateRule(),
        new StaleReadingsRule(),
        new SuspectValueRule(),
        new MemoryPressureRule(),
        new CpuThermalAvailabilityRule(),
        new ThermalThresholdRule(),
        new CpuThrottlingRiskRule(),
        new CoreLoadImbalanceRule(),
        new FanAnomalyRule(),
        new StorageHealthRule(),
        new StorageInventoryWarningRule(),
        new MemoryConfigurationRule(),
        new LiveDataAvailabilityRule(),
    ];

    public IReadOnlyList<DiagnosticFinding> Evaluate(DiagnosticContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var findings = new List<DiagnosticFinding>();
        foreach (var rule in _rules)
        {
            try
            {
                findings.AddRange(rule.Evaluate(context));
            }
            catch (Exception ex)
            {
                findings.Add(new DiagnosticFinding
                {
                    RuleId = rule.RuleId,
                    Title = "Diagnostic rule failed",
                    Severity = DiagnosticSeverity.Info,
                    Confidence = DiagnosticConfidence.Possible,
                    Evidence = ex.Message,
                    DetectedAt = context.Now,
                });
            }
        }

        return findings
            .OrderByDescending(finding => finding.Severity)
            .ThenBy(finding => finding.Title, StringComparer.Ordinal)
            .ToList();
    }
}
