using HardwareMonitor.Core.Domain;
using HardwareMonitor.Engine.Settings;

namespace HardwareMonitor.Engine.Tests;

public sealed class SettingsStoreTests
{
    [Fact]
    public void Load_MissingFile_ReturnsDefaults()
    {
        var path = Path.Combine(CreateTempDirectory(), "settings.json");
        try
        {
            var settings = new SettingsStore(path).Load();
            Assert.Equal(MonitoringSettings.DefaultRefreshSeconds, settings.RefreshIntervalSeconds);
        }
        finally
        {
            DeleteParent(path);
        }
    }

    [Fact]
    public void SaveAndLoad_RoundTripsNormalizedValue()
    {
        var path = Path.Combine(CreateTempDirectory(), "settings.json");
        try
        {
            var store = new SettingsStore(path);
            store.Save(new MonitoringSettings
            {
                RefreshIntervalSeconds = 5,
                HistorySampleIntervalSeconds = 60,
                HistoryRetentionDays = 30,
                TemperatureUnit = MonitoringSettings.FahrenheitUnit,
            });

            var loaded = store.Load();
            Assert.Equal(5, loaded.RefreshIntervalSeconds);
            Assert.Equal(60, loaded.HistorySampleIntervalSeconds);
            Assert.Equal(30, loaded.HistoryRetentionDays);
            Assert.Equal(MonitoringSettings.FahrenheitUnit, loaded.TemperatureUnit);
        }
        finally
        {
            DeleteParent(path);
        }
    }

    [Fact]
    public void Load_OutOfRangeValue_UsesDefault()
    {
        var path = Path.Combine(CreateTempDirectory(), "settings.json");
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(
                path,
                """{"refreshIntervalSeconds": 500, "historySampleIntervalSeconds": 1, "historyRetentionDays": 500}""");

            var settings = new SettingsStore(path).Load();

            Assert.Equal(MonitoringSettings.DefaultRefreshSeconds, settings.RefreshIntervalSeconds);
            Assert.Equal(MonitoringSettings.DefaultHistorySampleSeconds, settings.HistorySampleIntervalSeconds);
            Assert.Equal(MonitoringSettings.DefaultHistoryRetentionDays, settings.HistoryRetentionDays);
        }
        finally
        {
            DeleteParent(path);
        }
    }

    [Fact]
    public void Load_CorruptJson_ReturnsDefaults()
    {
        var path = Path.Combine(CreateTempDirectory(), "settings.json");
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, "{ not json");

            var settings = new SettingsStore(path).Load();

            Assert.Equal(MonitoringSettings.DefaultRefreshSeconds, settings.RefreshIntervalSeconds);
        }
        finally
        {
            DeleteParent(path);
        }
    }

    private static string CreateTempDirectory()
    {
        var directory = Path.Combine(Path.GetTempPath(), "HardwareMonitor.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        return directory;
    }

    private static void DeleteParent(string path)
    {
        var directory = Path.GetDirectoryName(path);
        if (directory is not null && Directory.Exists(directory))
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
