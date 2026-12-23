using System.Text.Json;
using HardwareMonitor.Core.Abstractions;
using HardwareMonitor.Core.Domain;

namespace HardwareMonitor.Engine.Settings;

/// <summary>
/// Local JSON settings store. Invalid or unreadable settings fall back to defaults
/// so a corrupt file never prevents monitoring from starting.
/// </summary>
public sealed class SettingsStore : ISettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
    };

    public SettingsStore(string? settingsPath = null)
    {
        SettingsPath = settingsPath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "DeepHardwareMonitor",
            "settings.json");
    }

    public string SettingsPath { get; }

    public MonitoringSettings Load()
    {
        try
        {
            if (!File.Exists(SettingsPath))
            {
                return new MonitoringSettings();
            }

            var json = File.ReadAllText(SettingsPath);
            var settings = JsonSerializer.Deserialize<MonitoringSettings>(json, JsonOptions);
            return MonitoringSettings.Normalize(settings);
        }
        catch (Exception)
        {
            return new MonitoringSettings();
        }
    }

    public void Save(MonitoringSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var normalized = MonitoringSettings.Normalize(settings);
        var directory = Path.GetDirectoryName(SettingsPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(SettingsPath, JsonSerializer.Serialize(normalized, JsonOptions));
    }
}
