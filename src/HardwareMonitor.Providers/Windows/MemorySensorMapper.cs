using HardwareMonitor.Core.Domain;

namespace HardwareMonitor.Providers.Windows;

/// <summary>
/// Converts an OS memory snapshot into provider-agnostic readings. Direct values are
/// marked <see cref="ValueOrigin.OsReported"/>; subtraction results are marked
/// <see cref="ValueOrigin.Derived"/> so the UI can distinguish them.
/// </summary>
public static class MemorySensorMapper
{
    public const string HardwareId = "windows-memory:physical";
    public const string HardwareName = "Physical Memory";

    private const double BytesPerGigabyte = 1024d * 1024d * 1024d;

    public static IReadOnlyList<SensorReading> Map(
        MemoryStatusSnapshot snapshot,
        DateTimeOffset timestamp,
        string providerId,
        string? providerVersion)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(providerId);

        if (snapshot.TotalPhysicalBytes == 0)
        {
            throw new ArgumentException("Total physical memory must be greater than zero.", nameof(snapshot));
        }

        var totalGb = ToGigabytes(snapshot.TotalPhysicalBytes);
        var availableGb = ToGigabytes(Math.Min(snapshot.AvailablePhysicalBytes, snapshot.TotalPhysicalBytes));
        var usedGb = ToGigabytes(snapshot.TotalPhysicalBytes - Math.Min(snapshot.AvailablePhysicalBytes, snapshot.TotalPhysicalBytes));
        var commitLimitGb = ToGigabytes(snapshot.TotalPageFileBytes);
        var commitAvailableGb = ToGigabytes(Math.Min(snapshot.AvailablePageFileBytes, snapshot.TotalPageFileBytes));
        var committedGb = ToGigabytes(snapshot.TotalPageFileBytes - Math.Min(snapshot.AvailablePageFileBytes, snapshot.TotalPageFileBytes));

        return
        [
            Create(
                providerId, providerVersion, timestamp,
                id: "memory/total",
                name: "Physical Memory Total",
                value: totalGb,
                sensorType: SensorTypes.Data,
                unit: Units.Gigabyte,
                nativeSensorId: "GlobalMemoryStatusEx.ullTotalPhys",
                origin: ValueOrigin.OsReported),

            Create(
                providerId, providerVersion, timestamp,
                id: "memory/available",
                name: "Physical Memory Available",
                value: availableGb,
                sensorType: SensorTypes.Data,
                unit: Units.Gigabyte,
                nativeSensorId: "GlobalMemoryStatusEx.ullAvailPhys",
                origin: ValueOrigin.OsReported),

            Create(
                providerId, providerVersion, timestamp,
                id: "memory/used",
                name: "Physical Memory Used",
                value: usedGb,
                sensorType: SensorTypes.Data,
                unit: Units.Gigabyte,
                nativeSensorId: "GlobalMemoryStatusEx.ullTotalPhys - ullAvailPhys",
                origin: ValueOrigin.Derived),

            Create(
                providerId, providerVersion, timestamp,
                id: "memory/load",
                name: "Physical Memory Load",
                value: snapshot.MemoryLoadPercent,
                sensorType: SensorTypes.Load,
                unit: Units.Percent,
                nativeSensorId: "GlobalMemoryStatusEx.dwMemoryLoad",
                origin: ValueOrigin.OsReported),

            Create(
                providerId, providerVersion, timestamp,
                id: "commit/limit",
                name: "Commit Limit",
                value: commitLimitGb,
                sensorType: SensorTypes.Data,
                unit: Units.Gigabyte,
                nativeSensorId: "GlobalMemoryStatusEx.ullTotalPageFile",
                origin: ValueOrigin.OsReported),

            Create(
                providerId, providerVersion, timestamp,
                id: "commit/available",
                name: "Commit Available",
                value: commitAvailableGb,
                sensorType: SensorTypes.Data,
                unit: Units.Gigabyte,
                nativeSensorId: "GlobalMemoryStatusEx.ullAvailPageFile",
                origin: ValueOrigin.OsReported),

            Create(
                providerId, providerVersion, timestamp,
                id: "commit/used",
                name: "Commit Used",
                value: committedGb,
                sensorType: SensorTypes.Data,
                unit: Units.Gigabyte,
                nativeSensorId: "GlobalMemoryStatusEx.ullTotalPageFile - ullAvailPageFile",
                origin: ValueOrigin.Derived),
        ];
    }

    private static SensorReading Create(
        string providerId,
        string? providerVersion,
        DateTimeOffset timestamp,
        string id,
        string name,
        double value,
        string sensorType,
        string unit,
        string nativeSensorId,
        ValueOrigin origin) =>
        new()
        {
            SensorId = $"{providerId}:{id}",
            HardwareId = HardwareId,
            Name = name,
            SensorType = sensorType,
            Value = value,
            Unit = unit,
            Provider = providerId,
            ProviderVersion = providerVersion,
            NativeSensorId = nativeSensorId,
            Timestamp = timestamp,
            IsAvailable = true,
            IsStale = false,
            Quality = origin == ValueOrigin.Derived ? ReadingQuality.Derived : ReadingQuality.OsReported,
            ValueOrigin = origin,
        };

    private static double ToGigabytes(ulong bytes) => bytes / BytesPerGigabyte;
}
