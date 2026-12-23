using System.Runtime.Versioning;
using HardwareMonitor.Core.Domain;
using HardwareMonitor.Providers.Windows;

namespace HardwareMonitor.Providers.Windows.Tests;

[SupportedOSPlatform("windows")]
public sealed class CpuClockMapperTests
{
    private static readonly DateTimeOffset Timestamp = new(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void MapReadings_HybridTopology_ComputesPerCoreAndAverageClocks()
    {
        var identity = new CpuIdentitySnapshot
        {
            Vendor = "GenuineIntel",
            BrandName = "Test Hybrid CPU",
            Architecture = "x86-64 (Hybrid 1P + 1E)",
            Family = 6,
            Model = 186,
            Stepping = 2,
            ProcessorSignatureHex = "0x000B06A2",
            PhysicalCores = 2,
            LogicalProcessors = 3,
            PerformanceCoreCount = 1,
            EfficiencyCoreCount = 1,
            IsHybrid = true,
            Caches = [],
            InstructionSets = ["AVX2"],
            Cores =
            [
                new CpuCoreTopology
                {
                    CoreIndex = 1,
                    Label = "P-Core #1",
                    CoreClass = "P-Core",
                    LogicalProcessorIndices = [0, 1],
                },
                new CpuCoreTopology
                {
                    CoreIndex = 2,
                    Label = "E-Core #1",
                    CoreClass = "E-Core",
                    LogicalProcessorIndices = [2],
                },
            ],
        };

        var samples = new Dictionary<int, LogicalProcessorCounterSample>
        {
            [0] = new(0, 2100, 150), // 3150 MHz
            [1] = new(1, 2100, 80),  // 1680 MHz
            [2] = new(2, 1500, 120), // 1800 MHz
        };

        var readings = CpuClockMapper.MapReadings(
            WindowsCpuProvider.Id,
            "1.0.0",
            WindowsCpuProvider.HardwareId,
            identity,
            samples,
            Timestamp);

        var pCore = Assert.Single(readings, r => r.Name == "P-Core #1");
        Assert.Equal(3150d, pCore.Value);
        Assert.True(pCore.IsAvailable);
        Assert.Equal(Units.Megahertz, pCore.Unit);
        Assert.Equal(ValueOrigin.Derived, pCore.ValueOrigin);

        var eCore = Assert.Single(readings, r => r.Name == "E-Core #1");
        Assert.Equal(1800d, eCore.Value);

        var avg = Assert.Single(readings, r => r.Name == "CPU Average Clock");
        Assert.Equal(2475d, avg.Value);
    }

    [Fact]
    public void MapReadings_MissingCounter_RemainsUnavailable()
    {
        var identity = new CpuIdentitySnapshot
        {
            Vendor = "GenuineIntel",
            BrandName = "Test CPU",
            Architecture = "x86-64",
            Family = 6,
            Model = 186,
            Stepping = 2,
            ProcessorSignatureHex = "0x000B06A2",
            PhysicalCores = 1,
            LogicalProcessors = 1,
            Caches = [],
            InstructionSets = [],
            Cores =
            [
                new CpuCoreTopology
                {
                    CoreIndex = 1,
                    Label = "Core #1",
                    CoreClass = "Core",
                    LogicalProcessorIndices = [0],
                },
            ],
        };

        var readings = CpuClockMapper.MapReadings(
            WindowsCpuProvider.Id,
            "1.0.0",
            WindowsCpuProvider.HardwareId,
            identity,
            new Dictionary<int, LogicalProcessorCounterSample>(),
            Timestamp);

        var core = Assert.Single(readings, r => r.Name == "Core #1");
        Assert.False(core.IsAvailable);
        Assert.Null(core.Value);
    }

    [Fact]
    public void CpuIdReader_ReadsCurrentWindowsCpuWithoutThrowing()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var snapshot = new CpuIdReader().ReadIdentity();
        Assert.False(string.IsNullOrWhiteSpace(snapshot.BrandName));
        Assert.True(snapshot.PhysicalCores > 0);
        Assert.True(snapshot.LogicalProcessors >= snapshot.PhysicalCores);
    }
}
