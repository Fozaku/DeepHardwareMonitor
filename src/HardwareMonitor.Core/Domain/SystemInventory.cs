namespace HardwareMonitor.Core.Domain;

public sealed record InventoryItem
{
    public required string Label { get; init; }
    public required string Value { get; init; }
}

public sealed record InventorySection
{
    public required string Title { get; init; }
    public required IReadOnlyList<InventoryItem> Items { get; init; }
    public string? Note { get; init; }
}

/// <summary>
/// Identification/specification data read from the OS. This is separate from live
/// sensor readings and must be labelled with its source.
/// </summary>
public sealed record SystemInventory
{
    public required string Provider { get; init; }
    public string? ProviderVersion { get; init; }
    public required IReadOnlyList<InventorySection> Sections { get; init; }
    public DateTimeOffset CollectedAt { get; init; }
    public string? Message { get; init; }
}
