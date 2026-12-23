using HardwareMonitor.Core.Domain;

namespace HardwareMonitor.Core.Abstractions;

/// <summary>
/// A read-only diagnostic rule. Rules never modify hardware or settings.
/// </summary>
public interface IDiagnosticRule
{
    string RuleId { get; }

    IEnumerable<DiagnosticFinding> Evaluate(DiagnosticContext context);
}

public interface IDiagnosticsService
{
    IReadOnlyList<DiagnosticFinding> Evaluate(DiagnosticContext context);
}
