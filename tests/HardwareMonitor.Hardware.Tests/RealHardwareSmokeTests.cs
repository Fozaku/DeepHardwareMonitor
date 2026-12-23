using System.Runtime.Versioning;
using System.Text;
using HardwareMonitor.Core.Domain;
using HardwareMonitor.Engine;
using HardwareMonitor.Providers.LibreHardwareMonitor;
using HardwareMonitor.Providers.Windows;
using Xunit.Abstractions;

namespace HardwareMonitor.Hardware.Tests;

/// <summary>
/// Opt-in tests that touch real hardware. They are skipped (no-op) unless
/// HARDWARE_MONITOR_RUN_HARDWARE_TESTS=1 is set, so ordinary CI never depends on hardware.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class RealHardwareSmokeTests(ITestOutputHelper output)
{
    [Fact]
    public async Task DiscoverAndReadRealHardware()
    {
        if (Environment.GetEnvironmentVariable("HARDWARE_MONITOR_RUN_HARDWARE_TESTS") != "1")
        {
            output.WriteLine("Skipped: set HARDWARE_MONITOR_RUN_HARDWARE_TESTS=1 to run real-hardware tests.");
            return;
        }

        using var provider = new LibreHardwareMonitorProvider();
        using var cpuProvider = new WindowsCpuProvider();
        using var thermalProvider = new WindowsThermalProvider();
        var service = new MonitoringService([provider, new WindowsMemoryProvider(), cpuProvider, thermalProvider]);

        await service.InitializeAsync();
        await service.RefreshAsync();

        // Some providers need a sampling interval before counters are meaningful.
        await Task.Delay(TimeSpan.FromSeconds(1.5));
        await service.RefreshAsync();

        var status = Assert.Single(service.ProviderStatuses, item => item.ProviderId == LibreHardwareMonitorProvider.Id);
        var memoryStatus = Assert.Single(service.ProviderStatuses, item => item.ProviderId == WindowsMemoryProvider.Id);
        var cpuStatus = Assert.Single(service.ProviderStatuses, item => item.ProviderId == WindowsCpuProvider.Id);
        var thermalStatus = Assert.Single(service.ProviderStatuses, item => item.ProviderId == WindowsThermalProvider.Id);
        var report = new StringBuilder();
        foreach (var item in service.ProviderStatuses)
        {
            report.AppendLine($"Provider: {item.ProviderId} {item.ProviderVersion}");
            report.AppendLine($"  State: {item.State}");
            report.AppendLine($"  Message: {item.Message}");
            report.AppendLine($"  Timestamp (UTC): {item.Timestamp:O}");
        }
        report.AppendLine($"Devices: {service.Devices.Count}");
        report.AppendLine($"Readings: {service.LatestReadings.Count}");
        report.AppendLine($"Available: {service.LatestReadings.Count(r => r.IsAvailable)}");
        report.AppendLine($"Unavailable: {service.LatestReadings.Count(r => !r.IsAvailable)}");
        report.AppendLine();
        report.AppendLine("== Devices ==");
        foreach (var device in service.Devices)
        {
            report.AppendLine($"[{device.Category}] {device.HardwareId} | {device.Name} | parent={device.ParentHardwareId ?? "-"}");
        }

        report.AppendLine();
        report.AppendLine("== Sensors ==");
        foreach (var reading in service.LatestReadings)
        {
            var value = reading.IsAvailable && reading.Value is { } numeric
                ? numeric.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + " " + reading.Unit
                : $"Unavailable ({reading.AvailabilityNote})";
            report.AppendLine($"{reading.SensorType} | {reading.Name} | {value} | {reading.HardwareId} | {reading.SensorId} | {reading.Timestamp:O}");
        }

        var inventory = await new WindowsInventoryProvider().ReadAsync(CancellationToken.None);
        report.AppendLine();
        report.AppendLine($"== Inventory ({inventory.Provider} {inventory.ProviderVersion}) ==");
        foreach (var section in inventory.Sections)
        {
            report.AppendLine($"[{section.Title}]");
            foreach (var item in section.Items)
            {
                report.AppendLine($"  {item.Label}: {item.Value}");
            }
        }

        var outputDirectory = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "docs", "local"));
        Directory.CreateDirectory(outputDirectory);
        var outputPath = Path.Combine(outputDirectory, "hardware-run.txt");
        await File.WriteAllTextAsync(outputPath, report.ToString());
        output.WriteLine($"Wrote hardware run report to {outputPath}");

        Assert.Equal(ProviderState.Ready, status.State);
        Assert.Equal(ProviderState.Ready, memoryStatus.State);
        Assert.Equal(ProviderState.Ready, cpuStatus.State);
        Assert.Equal(ProviderState.Ready, thermalStatus.State);
        Assert.Contains(
            service.LatestReadings,
            reading => reading.Provider == WindowsThermalProvider.Id
                && reading.SensorType == SensorTypes.Temperature
                && reading.IsAvailable
                && reading.Value is > -60 and < 150);
        Assert.NotEmpty(service.Devices);
        Assert.NotEmpty(service.LatestReadings);
        Assert.Contains(service.LatestReadings, reading => reading.IsAvailable);
        Assert.Contains(
            service.LatestReadings,
            reading => reading.Provider == WindowsCpuProvider.Id
                && reading.Name == "CPU Average Clock"
                && reading.IsAvailable);
        Assert.Contains(
            service.LatestReadings,
            reading => reading.Provider == WindowsMemoryProvider.Id
                && reading.Name == "Physical Memory Total"
                && reading.IsAvailable);
        Assert.Contains(
            inventory.Sections,
            section => section.Title == "System & OS" && section.Items.Count > 0);
        Assert.Contains(
            inventory.Sections,
            section => section.Title == "Processor" && section.Items.Count > 0);
        Assert.Contains(
            inventory.Sections,
            section => section.Title == "Storage health" && section.Items.Count > 0);

        var cpuDeviceIds = service.Devices
            .Where(device => device.Category == HardwareCategory.Cpu)
            .Select(device => device.HardwareId)
            .ToHashSet(StringComparer.Ordinal);
        Assert.All(
            service.LatestReadings.Where(reading =>
                cpuDeviceIds.Contains(reading.HardwareId)
                && reading.SensorType == SensorTypes.Power
                && reading.Value == 0),
            reading => Assert.Equal(ReadingQuality.SuspectZero, reading.Quality));
        Assert.Equal(
            service.LatestReadings.Count,
            service.LatestReadings.Select(reading => reading.SensorId).Distinct(StringComparer.Ordinal).Count());
    }
}
