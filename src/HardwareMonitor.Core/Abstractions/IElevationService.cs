namespace HardwareMonitor.Core.Abstractions;

/// <summary>
/// Opt-in elevation helper. The app always starts as a standard user; elevation
/// happens only when the user explicitly requests a restart.
/// </summary>
public interface IElevationService
{
    bool IsElevated { get; }

    Task<bool> TryRestartElevatedAsync(CancellationToken cancellationToken = default);
}
