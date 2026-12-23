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

    public int RefreshIntervalSeconds { get; init; } = DefaultRefreshSeconds;

    public int HistorySampleIntervalSeconds { get; init; } = DefaultHistorySampleSeconds;

    public int HistoryRetentionDays { get; init; } = DefaultHistoryRetentionDays;

    public string TemperatureUnit { get; init; } = CelsiusUnit;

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

        return new MonitoringSettings
        {
            RefreshIntervalSeconds = seconds,
            HistorySampleIntervalSeconds = sampleSeconds,
            HistoryRetentionDays = retentionDays,
            TemperatureUnit = tempUnit,
        };
    }
}
