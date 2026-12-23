namespace HardwareMonitor.Core.Abstractions;

/// <summary>
/// Reports optional signed kernel-driver status (e.g. elevated CPU sensor access).
/// Read-only: this app never installs or loads drivers automatically.
/// </summary>
public interface IDriverAccessService
{
    bool IsPawnIoInstalled { get; }

    /// <summary>
    /// True only when the current process can open the elevated CPU sensor device.
    /// Installed does not imply accessible: Windows restricts the device to
    /// administratively privileged processes.
    /// </summary>
    bool IsPawnIoAccessible { get; }

    string? PawnIoVersion { get; }

    void Refresh();
}
