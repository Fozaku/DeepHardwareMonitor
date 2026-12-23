using HardwareMonitor.Core.Domain;

namespace HardwareMonitor.Core.Abstractions;

public sealed record ReportExportResult(string Path, int ReadingCount, DateTimeOffset GeneratedAt);

/// <summary>
/// Point-in-time data used for export and diagnostics.
/// </summary>
public sealed record MonitoringSnapshot
{
    public required IReadOnlyList<ProviderStatus> Providers { get; init; }
    public required IReadOnlyList<HardwareDevice> Devices { get; init; }
    public required IReadOnlyList<SensorReading> Readings { get; init; }
    public SystemInventory? Inventory { get; init; }
    public IReadOnlyList<DiagnosticFinding> Diagnostics { get; init; } = [];
    public DateTimeOffset GeneratedAt { get; init; }
}

public interface IReportExporter
{
    string OutputDirectory { get; }

    Task<ReportExportResult> ExportJsonAsync(MonitoringSnapshot snapshot, CancellationToken cancellationToken = default);

    Task<ReportExportResult> ExportCsvAsync(MonitoringSnapshot snapshot, CancellationToken cancellationToken = default);

    Task<ReportExportResult> ExportPdfAsync(MonitoringSnapshot snapshot, CancellationToken cancellationToken = default);

    Task<ReportExportResult> ExportHtmlAsync(MonitoringSnapshot snapshot, CancellationToken cancellationToken = default);
}
