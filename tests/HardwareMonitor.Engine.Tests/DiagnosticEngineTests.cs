using HardwareMonitor.Core.Domain;
using HardwareMonitor.Engine.Diagnostics;

namespace HardwareMonitor.Engine.Tests;

public sealed class DiagnosticEngineTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);

    private static readonly SensorReading MemoryLoad = new()
    {
        SensorId = "windows-memory:memory/load",
        HardwareId = "windows-memory:physical",
        Name = "Physical Memory Load",
        SensorType = SensorTypes.Load,
        Value = 94,
        Unit = Units.Percent,
        Provider = "windows-memory",
        Timestamp = Now,
        IsAvailable = true,
        Quality = ReadingQuality.OsReported,
        ValueOrigin = ValueOrigin.OsReported,
    };

    private static readonly SensorReading MemoryAvailable = new()
    {
        SensorId = "windows-memory:memory/available",
        HardwareId = "windows-memory:physical",
        Name = "Physical Memory Available",
        SensorType = SensorTypes.Data,
        Value = 0.9,
        Unit = Units.Gigabyte,
        Provider = "windows-memory",
        Timestamp = Now,
        IsAvailable = true,
        Quality = ReadingQuality.OsReported,
        ValueOrigin = ValueOrigin.OsReported,
    };

    [Fact]
    public void ProviderFailure_IsCriticalConfirmed()
    {
        var context = Context(
            [],
            providers:
            [
                new ProviderStatus
                {
                    ProviderId = "broken",
                    State = ProviderState.Failed,
                    Message = "Access denied",
                    Timestamp = Now,
                },
            ]);

        var finding = Assert.Single(
            new DiagnosticEngine().Evaluate(context),
            item => item.RuleId == "provider-state");

        Assert.Equal("provider-state", finding.RuleId);
        Assert.Equal(DiagnosticSeverity.Critical, finding.Severity);
        Assert.Equal(DiagnosticConfidence.Confirmed, finding.Confidence);
        Assert.Contains("Access denied", finding.Evidence, StringComparison.Ordinal);
    }

    [Fact]
    public void StaleReadings_AreReportedAsWarning()
    {
        var stale = MemoryLoad with { IsStale = true };
        var context = Context([stale]);

        var findings = new DiagnosticEngine().Evaluate(context);

        var finding = Assert.Single(findings, item => item.RuleId == "stale-readings");
        Assert.Equal(DiagnosticSeverity.Warning, finding.Severity);
        Assert.Contains("1 of 1", finding.Evidence, StringComparison.Ordinal);
    }

    [Fact]
    public void HighMemoryLoad_ProducesStrongEvidenceFinding()
    {
        var context = Context([MemoryLoad, MemoryAvailable]);

        var findings = new DiagnosticEngine().Evaluate(context);

        var finding = Assert.Single(findings, item => item.RuleId == "memory-pressure");
        Assert.Equal(DiagnosticSeverity.Warning, finding.Severity);
        Assert.Equal(DiagnosticConfidence.StrongEvidence, finding.Confidence);
        Assert.Contains("94", finding.Evidence, StringComparison.Ordinal);
        Assert.Contains("0.9 GB", finding.Evidence, StringComparison.Ordinal);
    }

    [Fact]
    public void CpuWithoutTemperatures_ProducesInformationalFinding()
    {
        var cpu = new HardwareDevice
        {
            HardwareId = "deep-hardware-monitor:/intelcpu/0",
            Name = "Test CPU",
            Category = HardwareCategory.Cpu,
            Provider = "deep-hardware-monitor",
            ProviderVersion = "0.9.6",
        };
        var temperature = new SensorReading
        {
            SensorId = "deep-hardware-monitor:/intelcpu/0/temperature/10#24",
            HardwareId = cpu.HardwareId,
            Name = "CPU Package",
            SensorType = SensorTypes.Temperature,
            Unit = Units.Celsius,
            Provider = "deep-hardware-monitor",
            Timestamp = Now,
            IsAvailable = false,
            Quality = ReadingQuality.Measured,
        };

        var context = Context([MemoryLoad, temperature], devices: [cpu]);

        var finding = Assert.Single(
            new DiagnosticEngine().Evaluate(context),
            item => item.RuleId == "cpu-thermal-availability");
        Assert.Equal(DiagnosticSeverity.Info, finding.Severity);
        Assert.Equal(DiagnosticConfidence.Possible, finding.Confidence);
    }

    [Fact]
    public void NoReadings_ProducesCriticalFinding()
    {
        var context = Context([]);

        var finding = Assert.Single(new DiagnosticEngine().Evaluate(context));

        Assert.Equal("live-data-availability", finding.RuleId);
        Assert.Equal(DiagnosticSeverity.Critical, finding.Severity);
        Assert.Equal(DiagnosticConfidence.Confirmed, finding.Confidence);
    }

    [Fact]
    public void MemoryPressure_UsesConfiguredThreshold()
    {
        var context = Context(
            [MemoryLoad, MemoryAvailable],
            thresholds: new DiagnosticThresholds { MemoryLoadWarningPercent = 95 });

        var findings = new DiagnosticEngine().Evaluate(context);

        Assert.DoesNotContain(findings, item => item.RuleId == "memory-pressure");
    }

    [Fact]
    public void HighCpuTemperature_ProducesWarningWithConfiguredThreshold()
    {
        var (cpu, cpuTemp) = CpuWithTemperature(92);
        var context = Context([cpuTemp], devices: [cpu]);

        var finding = Assert.Single(
            new DiagnosticEngine().Evaluate(context),
            item => item.RuleId == "thermal-thresholds" && item.Title.Contains("CPU", StringComparison.Ordinal));

        Assert.Equal(DiagnosticSeverity.Warning, finding.Severity);
        Assert.Contains("92", finding.Evidence, StringComparison.Ordinal);
    }

    [Fact]
    public void CoreLoadImbalance_IsReportedWhenSpreadExceedsThreshold()
    {
        var (cpu, _) = CpuWithTemperature(50);
        var core1 = CoreLoad(cpu.HardwareId, 1, 85);
        var core2 = CoreLoad(cpu.HardwareId, 2, 10);
        var context = Context([core1, core2], devices: [cpu]);

        var finding = Assert.Single(
            new DiagnosticEngine().Evaluate(context),
            item => item.RuleId == "core-load-imbalance");

        Assert.Equal(DiagnosticSeverity.Info, finding.Severity);
        Assert.Contains("75", finding.Evidence, StringComparison.Ordinal);
    }

    [Fact]
    public void FanAnomaly_IsReportedWhenFanStallsUnderLoad()
    {
        var load = MemoryLoad with { SensorId = "cpu:load", Name = "CPU Total", Value = 80 };
        var fan = new SensorReading
        {
            SensorId = "core:fan/1",
            HardwareId = "core:fan",
            Name = "Fan #1",
            SensorType = SensorTypes.Fan,
            Value = 0,
            Unit = Units.Rpm,
            Provider = "deep-hardware-monitor",
            Timestamp = Now,
            IsAvailable = true,
            Quality = ReadingQuality.Measured,
        };
        var context = Context([load, fan]);

        var finding = Assert.Single(
            new DiagnosticEngine().Evaluate(context),
            item => item.RuleId == "fan-anomaly");

        Assert.Equal(DiagnosticSeverity.Warning, finding.Severity);
        Assert.Contains("0 RPM", finding.Evidence, StringComparison.Ordinal);
    }

    [Fact]
    public void StorageWear_IsReportedFromStorageProviderReadings()
    {
        var wear = new SensorReading
        {
            SensorId = "windows-storage:0:wear",
            HardwareId = "windows-storage:0",
            Name = "Drive Wear",
            SensorType = SensorTypes.Level,
            Value = 86,
            Unit = Units.Percent,
            Provider = ProviderNames.WindowsStorageProviderId,
            Timestamp = Now,
            IsAvailable = true,
            Quality = ReadingQuality.OsReported,
            ValueOrigin = ValueOrigin.FirmwareReported,
        };
        var context = Context([wear]);

        var finding = Assert.Single(
            new DiagnosticEngine().Evaluate(context),
            item => item.RuleId == "storage-health");

        Assert.Equal(DiagnosticSeverity.Warning, finding.Severity);
        Assert.Contains("86", finding.Evidence, StringComparison.Ordinal);
    }

    [Fact]
    public void MemoryConfiguration_DetectsRatedAboveConfiguredSpeed()
    {
        var inventory = new SystemInventory
        {
            Provider = ProviderNames.WindowsInventoryProviderId,
            ProviderVersion = "1.0.0",
            CollectedAt = Now,
            Sections =
            [
                new InventorySection
                {
                    Title = "Memory modules",
                    Items =
                    [
                        new InventoryItem
                        {
                            Label = "DIMM 0",
                            Value = "16 GB | DDR4 | DDR4-3600 | 2400 MT/s | 1.2 V | Vendor | Part",
                        },
                    ],
                },
            ],
        };
        var context = Context([MemoryLoad], inventory: inventory);

        var finding = Assert.Single(
            new DiagnosticEngine().Evaluate(context),
            item => item.RuleId == "memory-configuration");

        Assert.Equal(DiagnosticSeverity.Info, finding.Severity);
        Assert.Contains("3600", finding.Evidence, StringComparison.Ordinal);
    }

    [Fact]
    public void StorageInventoryWarning_ReportsUnhealthyDisk()
    {
        var inventory = new SystemInventory
        {
            Provider = ProviderNames.WindowsInventoryProviderId,
            ProviderVersion = "1.0.0",
            CollectedAt = Now,
            Sections =
            [
                new InventorySection
                {
                    Title = "Storage health",
                    Items =
                    [
                        new InventoryItem { Label = "Disk", Value = "Test NVMe" },
                        new InventoryItem { Label = "Health", Value = "Unhealthy" },
                        new InventoryItem { Label = "Operational status", Value = "Error" },
                    ],
                },
            ],
        };
        var context = Context([MemoryLoad], inventory: inventory);

        var finding = Assert.Single(
            new DiagnosticEngine().Evaluate(context),
            item => item.RuleId == "storage-health-status");

        Assert.Equal(DiagnosticSeverity.Critical, finding.Severity);
        Assert.Contains("Test NVMe", finding.Evidence, StringComparison.Ordinal);
    }

    private static (HardwareDevice Cpu, SensorReading Temperature) CpuWithTemperature(double value)
    {
        var cpu = new HardwareDevice
        {
            HardwareId = "deep-hardware-monitor:/intelcpu/0",
            Name = "Test CPU",
            Category = HardwareCategory.Cpu,
            Provider = ProviderNames.CoreProviderId,
            ProviderVersion = "0.9.6",
        };
        var temperature = new SensorReading
        {
            SensorId = "deep-hardware-monitor:/intelcpu/0/temperature/10#24",
            HardwareId = cpu.HardwareId,
            Name = "CPU Package",
            SensorType = SensorTypes.Temperature,
            Value = value,
            Unit = Units.Celsius,
            Provider = ProviderNames.CoreProviderId,
            Timestamp = Now,
            IsAvailable = true,
            Quality = ReadingQuality.Measured,
        };
        return (cpu, temperature);
    }

    private static SensorReading CoreLoad(string hardwareId, int core, double value) =>
        new()
        {
            SensorId = $"deep-hardware-monitor:/intelcpu/0/load/{core}",
            HardwareId = hardwareId,
            Name = $"CPU Core #{core}",
            SensorType = SensorTypes.Load,
            Value = value,
            Unit = Units.Percent,
            Provider = ProviderNames.CoreProviderId,
            Timestamp = Now,
            IsAvailable = true,
            Quality = ReadingQuality.Measured,
        };

    private static DiagnosticContext Context(
        IReadOnlyList<SensorReading> readings,
        IReadOnlyList<HardwareDevice>? devices = null,
        IReadOnlyList<ProviderStatus>? providers = null,
        DiagnosticThresholds? thresholds = null,
        SystemInventory? inventory = null) =>
        new()
        {
            Readings = readings,
            Devices = devices ?? [],
            Providers = providers ?? [],
            Now = Now,
            StaleAfter = TimeSpan.FromSeconds(5),
            Thresholds = thresholds ?? new DiagnosticThresholds(),
            Inventory = inventory,
        };
}
