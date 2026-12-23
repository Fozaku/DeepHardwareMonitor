using HardwareMonitor.Core.Domain;

namespace HardwareMonitor.Engine.Tests;

internal static class TestReadings
{
    public static readonly DateTimeOffset Now = new(2026, 12, 17, 10, 0, 0, TimeSpan.Zero);

    public static SensorReading Reading(
        double? value = 50,
        bool isAvailable = true,
        DateTimeOffset? timestamp = null,
        string sensorId = "provider:hardware/sensor/0",
        string sensorType = "Temperature",
        string unit = "°C") =>
        new()
        {
            SensorId = sensorId,
            HardwareId = "provider:hardware",
            Name = "CPU Package",
            SensorType = sensorType,
            Value = value,
            Unit = unit,
            Provider = "provider",
            ProviderVersion = "1.2.3",
            NativeSensorId = "/hw/0/temp/0",
            Timestamp = timestamp ?? Now,
            IsAvailable = isAvailable,
            IsStale = false,
            Quality = "measured",
            ValueOrigin = ValueOrigin.Measured,
        };
}
