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

    private static DiagnosticContext Context(
        IReadOnlyList<SensorReading> readings,
        IReadOnlyList<HardwareDevice>? devices = null,
        IReadOnlyList<ProviderStatus>? providers = null) =>
        new()
        {
            Readings = readings,
            Devices = devices ?? [],
            Providers = providers ?? [],
            Now = Now,
            StaleAfter = TimeSpan.FromSeconds(5),
        };
}
