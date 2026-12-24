namespace HardwareMonitor.Core.Domain;

public enum DiagnosticSeverity
{
    Info = 0,
    Warning,
    Critical,
}

public enum DiagnosticConfidence
{
    Unknown = 0,
    Possible,
    StrongEvidence,
    Confirmed,
}

/// <summary>
/// A rule-based diagnostic result. Every finding must carry evidence and a
/// confidence classification so it cannot be mistaken for a hardware failure claim.
/// </summary>
public sealed record DiagnosticFinding
{
    public required string RuleId { get; init; }
    public required string Title { get; init; }
    public required DiagnosticSeverity Severity { get; init; }
    public required DiagnosticConfidence Confidence { get; init; }
    public string? HardwareId { get; init; }
    public required string Evidence { get; init; }
    public string? Recommendation { get; init; }
    public DateTimeOffset DetectedAt { get; init; }
}

/// <summary>
/// Immutable input for diagnostic evaluation.
/// </summary>
public sealed record DiagnosticContext
{
    public required IReadOnlyList<SensorReading> Readings { get; init; }
    public required IReadOnlyList<HardwareDevice> Devices { get; init; }
    public required IReadOnlyList<ProviderStatus> Providers { get; init; }
    public DateTimeOffset Now { get; init; }
    public TimeSpan StaleAfter { get; init; } = TimeSpan.FromSeconds(5);
    public DiagnosticThresholds Thresholds { get; init; } = new();
    public SystemInventory? Inventory { get; init; }
}
