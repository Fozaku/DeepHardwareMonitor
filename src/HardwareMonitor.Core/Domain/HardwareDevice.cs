namespace HardwareMonitor.Core.Domain;

/// <summary>
/// A discovered hardware device. IDs are stable provider-derived identifiers,
/// never display names.
/// </summary>
public sealed record HardwareDevice
{
    public required string HardwareId { get; init; }
    public required string Name { get; init; }
    public required HardwareCategory Category { get; init; }
    public required string Provider { get; init; }
    public string? ProviderVersion { get; init; }
    public string? Manufacturer { get; init; }
    public string? Model { get; init; }
    public string? NativeId { get; init; }
    public string? ParentHardwareId { get; init; }
}
