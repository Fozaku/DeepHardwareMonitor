namespace HardwareMonitor.Core.Domain;

public sealed record CpuCacheInfo
{
    public required int Level { get; init; }
    public required string CacheType { get; init; }
    public required long SizeKilobytes { get; init; }
    public required int Ways { get; init; }
    public required int LineSizeBytes { get; init; }
    public required int SharedByThreads { get; init; }
}

public sealed record CpuCoreTopology
{
    public required int CoreIndex { get; init; }
    public required string Label { get; init; }
    public required string CoreClass { get; init; }
    public required IReadOnlyList<int> LogicalProcessorIndices { get; init; }
}

/// <summary>
/// Hardware CPU identification read directly from CPUID and Windows processor topology.
/// </summary>
public sealed record CpuIdentitySnapshot
{
    public required string Vendor { get; init; }
    public required string BrandName { get; init; }
    public required string Architecture { get; init; }
    public required int Family { get; init; }
    public required int Model { get; init; }
    public required int Stepping { get; init; }
    public required string ProcessorSignatureHex { get; init; }
    public required int PhysicalCores { get; init; }
    public required int LogicalProcessors { get; init; }
    public int PerformanceCoreCount { get; init; }
    public int EfficiencyCoreCount { get; init; }
    public bool IsHybrid { get; init; }
    public int? BaseClockMhz { get; init; }
    public int? MaxTurboClockMhz { get; init; }
    public int? BusClockMhz { get; init; }
    public bool VirtualizationSupported { get; init; }
    public required IReadOnlyList<CpuCacheInfo> Caches { get; init; }
    public required IReadOnlyList<string> InstructionSets { get; init; }
    public required IReadOnlyList<CpuCoreTopology> Cores { get; init; }
    public string? Note { get; init; }
}
