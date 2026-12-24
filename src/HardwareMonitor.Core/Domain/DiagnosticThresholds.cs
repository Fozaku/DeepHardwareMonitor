namespace HardwareMonitor.Core.Domain;

/// <summary>
/// User-configurable warning thresholds used by diagnostic rules. These are
/// advisory levels, not hardware failure limits.
/// </summary>
public sealed record DiagnosticThresholds
{
    public double CpuTemperatureWarningCelsius { get; init; } = 90;
    public double GpuTemperatureWarningCelsius { get; init; } = 85;
    public double MemoryLoadWarningPercent { get; init; } = 90;
    public double StorageTemperatureWarningCelsius { get; init; } = 70;
    public double StorageWearWarningPercent { get; init; } = 80;
    public double CoreLoadImbalancePercent { get; init; } = 50;

    public static DiagnosticThresholds FromSettings(MonitoringSettings settings) =>
        new()
        {
            CpuTemperatureWarningCelsius = settings.CpuTempWarningC,
            GpuTemperatureWarningCelsius = settings.GpuTempWarningC,
            MemoryLoadWarningPercent = settings.MemoryLoadWarningPercent,
            StorageTemperatureWarningCelsius = settings.StorageTempWarningC,
            StorageWearWarningPercent = settings.StorageWearWarningPercent,
            CoreLoadImbalancePercent = settings.CoreImbalanceWarningPercent,
        };
}
