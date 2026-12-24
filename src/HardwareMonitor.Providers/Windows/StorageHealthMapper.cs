using HardwareMonitor.Core.Domain;

namespace HardwareMonitor.Providers.Windows;

public sealed record StorageDiskDescriptor(string DeviceId, string Name);

public sealed record StorageReliabilitySnapshot(
    string DeviceId,
    double? TemperatureCelsius,
    double? WearPercent,
    double? PowerOnHours,
    double? ReadErrorsTotal,
    double? WriteErrorsTotal,
    double? ReadErrorsUncorrected,
    double? WriteErrorsUncorrected,
    double? StartStopCycleCount,
    double? LoadUnloadCycleCount);

public static class StorageHealthMapper
{
    public const string ProviderId = ProviderNames.WindowsStorageProviderId;

    private const string CounterUnavailableNote =
        "Storage reliability counters are unavailable. Run Deep Hardware Monitor as administrator or check device support.";
    private const string NotReportedNote = "Not reported by device.";

    public static string HardwareId(string deviceId) => $"{ProviderId}:{deviceId}";

    public static IReadOnlyList<SensorReading> Map(
        IReadOnlyList<StorageDiskDescriptor> disks,
        IReadOnlyDictionary<string, StorageReliabilitySnapshot> reliability,
        DateTimeOffset timestamp,
        string providerVersion)
    {
        var readings = new List<SensorReading>();
        foreach (var disk in disks)
        {
            reliability.TryGetValue(disk.DeviceId, out var counters);
            var hardwareId = HardwareId(disk.DeviceId);

            readings.Add(CreateReading(
                disk,
                hardwareId,
                "temperature",
                "Drive Temperature",
                SensorTypes.Temperature,
                counters?.TemperatureCelsius is > 0 ? counters.TemperatureCelsius : null,
                Units.Celsius,
                timestamp,
                providerVersion,
                counters is null ? CounterUnavailableNote : "Temperature not reported by device"));

            readings.Add(CreateReading(
                disk,
                hardwareId,
                "wear",
                "Drive Wear",
                SensorTypes.Level,
                counters?.WearPercent is >= 0 ? counters.WearPercent : null,
                Units.Percent,
                timestamp,
                providerVersion,
                counters is null ? CounterUnavailableNote : NotReportedNote));

            readings.Add(CreateReading(
                disk,
                hardwareId,
                "power-on-hours",
                "Power-On Hours",
                SensorTypes.TimeSpan,
                counters?.PowerOnHours is >= 0 ? counters.PowerOnHours : null,
                Units.Hour,
                timestamp,
                providerVersion,
                counters is null ? CounterUnavailableNote : NotReportedNote));

            if (counters is null)
            {
                continue;
            }

            AddOptional(readings, disk, hardwareId, "read-errors", "Read Errors", counters.ReadErrorsTotal, timestamp, providerVersion);
            AddOptional(readings, disk, hardwareId, "write-errors", "Write Errors", counters.WriteErrorsTotal, timestamp, providerVersion);
            AddOptional(readings, disk, hardwareId, "read-errors-uncorrected", "Uncorrected Read Errors", counters.ReadErrorsUncorrected, timestamp, providerVersion);
            AddOptional(readings, disk, hardwareId, "write-errors-uncorrected", "Uncorrected Write Errors", counters.WriteErrorsUncorrected, timestamp, providerVersion);
            AddOptional(readings, disk, hardwareId, "start-stop-cycles", "Start/Stop Cycles", counters.StartStopCycleCount, timestamp, providerVersion);
            AddOptional(readings, disk, hardwareId, "load-unload-cycles", "Load/Unload Cycles", counters.LoadUnloadCycleCount, timestamp, providerVersion);
        }

        return readings;
    }

    private static void AddOptional(
        List<SensorReading> readings,
        StorageDiskDescriptor disk,
        string hardwareId,
        string key,
        string name,
        double? value,
        DateTimeOffset timestamp,
        string providerVersion)
    {
        if (value is not { } number || !double.IsFinite(number))
        {
            return;
        }

        readings.Add(CreateReading(
            disk,
            hardwareId,
            key,
            name,
            SensorTypes.Other,
            number,
            Units.None,
            timestamp,
            providerVersion,
            NotReportedNote));
    }

    private static SensorReading CreateReading(
        StorageDiskDescriptor disk,
        string hardwareId,
        string key,
        string name,
        string sensorType,
        double? value,
        string unit,
        DateTimeOffset timestamp,
        string providerVersion,
        string unavailableNote)
    {
        var available = value is { } number && double.IsFinite(number);
        return new SensorReading
        {
            SensorId = $"{ProviderId}:{disk.DeviceId}:{key}",
            HardwareId = hardwareId,
            Name = name,
            SensorType = sensorType,
            Value = available ? value : null,
            Unit = unit,
            Provider = ProviderId,
            ProviderVersion = providerVersion,
            NativeSensorId = $"{disk.DeviceId}/{key}",
            Timestamp = timestamp,
            IsAvailable = available,
            IsStale = false,
            Quality = ReadingQuality.OsReported,
            AvailabilityNote = available ? null : unavailableNote,
            ValueOrigin = ValueOrigin.FirmwareReported,
        };
    }
}
