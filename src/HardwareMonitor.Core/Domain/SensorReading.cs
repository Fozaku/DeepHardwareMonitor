namespace HardwareMonitor.Core.Domain;

/// <summary>
/// A single provider-agnostic sensor reading with full provenance metadata.
/// </summary>
public sealed record SensorReading
{
    public required string SensorId { get; init; }
    public required string HardwareId { get; init; }
    public required string Name { get; init; }
    public required string SensorType { get; init; }

    public double? Value { get; init; }
    public required string Unit { get; init; }

    public required string Provider { get; init; }
    public string? ProviderVersion { get; init; }
    public string? NativeSensorId { get; init; }

    public DateTimeOffset Timestamp { get; init; }

    public bool IsAvailable { get; init; }
    public bool IsStale { get; init; }
    public string? Quality { get; init; }
    public string? AvailabilityNote { get; init; }
    public ValueOrigin ValueOrigin { get; init; } = ValueOrigin.Unknown;
}
