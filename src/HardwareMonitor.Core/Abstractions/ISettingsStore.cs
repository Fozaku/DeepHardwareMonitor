using HardwareMonitor.Core.Domain;

namespace HardwareMonitor.Core.Abstractions;

public interface ISettingsStore
{
    string SettingsPath { get; }

    MonitoringSettings Load();

    void Save(MonitoringSettings settings);
}
