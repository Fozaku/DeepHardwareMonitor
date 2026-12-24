namespace HardwareMonitor.Core.Domain;

public sealed record MonitoringSettings
{
    public const int MinimumRefreshSeconds = 1;
    public const int MaximumRefreshSeconds = 10;
    public const int DefaultRefreshSeconds = 2;

    public const int MinimumHistorySampleSeconds = 10;
    public const int MaximumHistorySampleSeconds = 300;
    public const int DefaultHistorySampleSeconds = 30;

    public const int MinimumHistoryRetentionDays = 1;
    public const int MaximumHistoryRetentionDays = 90;
    public const int DefaultHistoryRetentionDays = 7;

    public const string CelsiusUnit = "C";
    public const string FahrenheitUnit = "F";

    public const string DarkTheme = "Dark";
    public const string LightTheme = "Light";

    public int RefreshIntervalSeconds { get; init; } = DefaultRefreshSeconds;

    public int HistorySampleIntervalSeconds { get; init; } = DefaultHistorySampleSeconds;

    public int HistoryRetentionDays { get; init; } = DefaultHistoryRetentionDays;

    public string TemperatureUnit { get; init; } = CelsiusUnit;

    public string AppTheme { get; init; } = DarkTheme;

    public bool CloseToTray { get; init; } = true;

    public bool StartMinimizedToTray { get; init; }

    public int CpuTempWarningC { get; init; } = 90;

    public int GpuTempWarningC { get; init; } = 85;

    public int MemoryLoadWarningPercent { get; init; } = 90;

    public int StorageTempWarningC { get; init; } = 70;

    public int StorageWearWarningPercent { get; init; } = 80;

    public int CoreImbalanceWarningPercent { get; init; } = 50;

    public static MonitoringSettings Normalize(MonitoringSettings? settings)
    {
        var seconds = settings?.RefreshIntervalSeconds ?? DefaultRefreshSeconds;
        if (seconds < MinimumRefreshSeconds || seconds > MaximumRefreshSeconds)
        {
            seconds = DefaultRefreshSeconds;
        }

        var sampleSeconds = settings?.HistorySampleIntervalSeconds ?? DefaultHistorySampleSeconds;
        if (sampleSeconds < MinimumHistorySampleSeconds || sampleSeconds > MaximumHistorySampleSeconds)
        {
            sampleSeconds = DefaultHistorySampleSeconds;
        }

        var retentionDays = settings?.HistoryRetentionDays ?? DefaultHistoryRetentionDays;
        if (retentionDays < MinimumHistoryRetentionDays || retentionDays > MaximumHistoryRetentionDays)
        {
            retentionDays = DefaultHistoryRetentionDays;
        }

        var tempUnit = string.Equals(settings?.TemperatureUnit, FahrenheitUnit, StringComparison.OrdinalIgnoreCase)
            ? FahrenheitUnit
            : CelsiusUnit;

        var appTheme = string.Equals(settings?.AppTheme, LightTheme, StringComparison.OrdinalIgnoreCase)
            ? LightTheme
            : DarkTheme;

        return new MonitoringSettings
        {
            RefreshIntervalSeconds = seconds,
            HistorySampleIntervalSeconds = sampleSeconds,
            HistoryRetentionDays = retentionDays,
            TemperatureUnit = tempUnit,
            AppTheme = appTheme,
            CloseToTray = settings?.CloseToTray ?? true,
            StartMinimizedToTray = settings?.StartMinimizedToTray ?? false,
            CpuTempWarningC = Clamp(settings?.CpuTempWarningC ?? 90, 60, 110, 90),
            GpuTempWarningC = Clamp(settings?.GpuTempWarningC ?? 85, 60, 110, 85),
            MemoryLoadWarningPercent = Clamp(settings?.MemoryLoadWarningPercent ?? 90, 50, 99, 90),
            StorageTempWarningC = Clamp(settings?.StorageTempWarningC ?? 70, 40, 90, 70),
            StorageWearWarningPercent = Clamp(settings?.StorageWearWarningPercent ?? 80, 10, 99, 80),
            CoreImbalanceWarningPercent = Clamp(settings?.CoreImbalanceWarningPercent ?? 50, 10, 100, 50),
        };
    }

    private static int Clamp(int value, int minimum, int maximum, int fallback) =>
        value < minimum || value > maximum ? fallback : value;
}
