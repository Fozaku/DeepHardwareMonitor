namespace HardwareMonitor.Core.Domain;

public enum ProviderState
{
    NotInitialized = 0,
    Initializing,
    Ready,
    Failed,
    Unavailable,
}

public sealed record ProviderStatus
{
    public required string ProviderId { get; init; }
    public string? ProviderVersion { get; init; }
    public required ProviderState State { get; init; }
    public string? Message { get; init; }
    public DateTimeOffset Timestamp { get; init; }

    public bool IsOperational => State == ProviderState.Ready;
}
