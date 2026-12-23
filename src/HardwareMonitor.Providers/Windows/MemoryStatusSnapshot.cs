namespace HardwareMonitor.Providers.Windows;

/// <summary>
/// Raw memory status as reported by the Windows GlobalMemoryStatusEx API.
/// Values are bytes except <see cref="MemoryLoadPercent"/>.
/// </summary>
public readonly record struct MemoryStatusSnapshot(
    ulong TotalPhysicalBytes,
    ulong AvailablePhysicalBytes,
    ulong TotalPageFileBytes,
    ulong AvailablePageFileBytes,
    uint MemoryLoadPercent);
