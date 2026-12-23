using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using HardwareMonitor.Core.Abstractions;
using HardwareMonitor.Core.Domain;

namespace HardwareMonitor.Engine.Reporting;

/// <summary>
/// Writes local JSON/CSV snapshots. The exporter never uploads data and never
/// includes serial numbers or computer names.
/// </summary>
public sealed class ReportExporter : IReportExporter
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
    };

    private readonly string _outputDirectory;

    public ReportExporter(string? outputDirectory = null)
    {
        _outputDirectory = outputDirectory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "DeepHardwareMonitor",
            "reports");
    }

    public string OutputDirectory => _outputDirectory;

    public async Task<ReportExportResult> ExportJsonAsync(
        MonitoringSnapshot snapshot,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        Directory.CreateDirectory(_outputDirectory);

        var generatedAt = snapshot.GeneratedAt == default ? DateTimeOffset.UtcNow : snapshot.GeneratedAt;
        var path = Path.Combine(_outputDirectory, $"hardware-{generatedAt:yyyyMMdd-HHmmss-fff}.json");

        var payload = new
        {
            application = ProviderNames.Brand,
            formatVersion = 1,
            generatedAt,
            providers = snapshot.Providers.Select(provider => new
            {
                provider.ProviderId,
                providerName = ProviderNames.Display(provider.ProviderId),
                provider.ProviderVersion,
                state = provider.State.ToString(),
                provider.Message,
                provider.Timestamp,
            }),
            devices = snapshot.Devices.Select(device => new
            {
                device.HardwareId,
                device.Name,
                category = device.Category.ToString(),
                device.Provider,
                providerName = ProviderNames.Display(device.Provider),
                device.ProviderVersion,
                device.Manufacturer,
                device.Model,
                device.ParentHardwareId,
            }),
            inventory = snapshot.Inventory is null
                ? null
                : new
                {
                    snapshot.Inventory.Provider,
                    providerName = ProviderNames.Display(snapshot.Inventory.Provider),
                    snapshot.Inventory.ProviderVersion,
                    snapshot.Inventory.CollectedAt,
                    snapshot.Inventory.Message,
                    sections = snapshot.Inventory.Sections.Select(section => new
                    {
                        section.Title,
                        section.Note,
                        items = section.Items.Select(item => new { item.Label, item.Value }),
                    }),
                },
            readings = snapshot.Readings.Select(reading => new
            {
                reading.SensorId,
                reading.HardwareId,
                reading.Name,
                reading.SensorType,
                reading.Value,
                reading.Unit,
                reading.Provider,
                providerName = ProviderNames.Display(reading.Provider),
                reading.ProviderVersion,
                reading.NativeSensorId,
                reading.Timestamp,
                reading.IsAvailable,
                reading.IsStale,
                reading.Quality,
                origin = reading.ValueOrigin.ToString(),
                reading.AvailabilityNote,
            }),
            diagnostics = snapshot.Diagnostics.Select(finding => new
            {
                finding.RuleId,
                finding.Title,
                severity = finding.Severity.ToString(),
                confidence = finding.Confidence.ToString(),
                finding.HardwareId,
                finding.Evidence,
                finding.Recommendation,
                finding.DetectedAt,
            }),
        };

        await using (var stream = File.Create(path))
        {
            await JsonSerializer.SerializeAsync(stream, payload, JsonOptions, cancellationToken);
        }

        return new ReportExportResult(path, snapshot.Readings.Count, generatedAt);
    }

    public async Task<ReportExportResult> ExportCsvAsync(
        MonitoringSnapshot snapshot,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        Directory.CreateDirectory(_outputDirectory);

        var generatedAt = snapshot.GeneratedAt == default ? DateTimeOffset.UtcNow : snapshot.GeneratedAt;
        var path = Path.Combine(_outputDirectory, $"hardware-{generatedAt:yyyyMMdd-HHmmss-fff}.csv");

        var builder = new StringBuilder();
        builder.AppendLine("GeneratedAtUtc,Provider,ProviderName,ProviderVersion,HardwareId,SensorId,Name,SensorType,Value,Unit,IsAvailable,IsStale,Quality,ValueOrigin,TimestampUtc,Note");

        foreach (var reading in snapshot.Readings)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var value = reading.Value?.ToString("R", CultureInfo.InvariantCulture) ?? string.Empty;
            builder
                .Append(Csv(generatedAt.ToString("O", CultureInfo.InvariantCulture))).Append(',')
                .Append(Csv(reading.Provider)).Append(',')
                .Append(Csv(ProviderNames.Display(reading.Provider))).Append(',')
                .Append(Csv(reading.ProviderVersion)).Append(',')
                .Append(Csv(reading.HardwareId)).Append(',')
                .Append(Csv(reading.SensorId)).Append(',')
                .Append(Csv(reading.Name)).Append(',')
                .Append(Csv(reading.SensorType)).Append(',')
                .Append(Csv(value)).Append(',')
                .Append(Csv(reading.Unit)).Append(',')
                .Append(reading.IsAvailable ? "true" : "false").Append(',')
                .Append(reading.IsStale ? "true" : "false").Append(',')
                .Append(Csv(reading.Quality)).Append(',')
                .Append(Csv(reading.ValueOrigin.ToString())).Append(',')
                .Append(Csv(reading.Timestamp == default ? string.Empty : reading.Timestamp.ToString("O", CultureInfo.InvariantCulture))).Append(',')
                .Append(Csv(reading.AvailabilityNote))
                .AppendLine();
        }

        await File.WriteAllTextAsync(path, builder.ToString(), Encoding.UTF8, cancellationToken);
        return new ReportExportResult(path, snapshot.Readings.Count, generatedAt);
    }

    public async Task<ReportExportResult> ExportPdfAsync(
        MonitoringSnapshot snapshot,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        Directory.CreateDirectory(_outputDirectory);

        var generatedAt = snapshot.GeneratedAt == default ? DateTimeOffset.UtcNow : snapshot.GeneratedAt;
        var path = Path.Combine(_outputDirectory, $"hardware-{generatedAt:yyyyMMdd-HHmmss-fff}.pdf");
        var bytes = PdfReportWriter.Write(snapshot);
        await File.WriteAllBytesAsync(path, bytes, cancellationToken);
        return new ReportExportResult(path, snapshot.Readings.Count, generatedAt);
    }

    public async Task<ReportExportResult> ExportHtmlAsync(
        MonitoringSnapshot snapshot,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        Directory.CreateDirectory(_outputDirectory);

        var generatedAt = snapshot.GeneratedAt == default ? DateTimeOffset.UtcNow : snapshot.GeneratedAt;
        var path = Path.Combine(_outputDirectory, $"hardware-{generatedAt:yyyyMMdd-HHmmss-fff}.html");

        var sb = new StringBuilder();
        sb.AppendLine("<!DOCTYPE html><html lang=\"en\"><head><meta charset=\"utf-8\">");
        sb.AppendLine("<title>Deep Hardware Monitor Report</title>");
        sb.AppendLine("<style>");
        sb.AppendLine("body{font-family:'Segoe UI',system-ui,sans-serif;background:#0b0f14;color:#e6edf3;margin:28px;line-height:1.45}");
        sb.AppendLine("h1,h2{color:#22d3ee;margin:18px 0 8px}h1{font-size:24px}h2{font-size:16px;border-bottom:1px solid #232c3a;padding-bottom:4px}");
        sb.AppendLine(".muted{color:#8b98a9;font-size:12px}.card{background:#151b24;border:1px solid #232c3a;border-radius:8px;padding:14px;margin-bottom:14px}");
        sb.AppendLine("table{width:100%;border-collapse:collapse;font-size:12px}th,td{padding:6px 8px;border-bottom:1px solid #1e2736;text-align:left}");
        sb.AppendLine("th{color:#8b98a9;font-weight:600}.num{font-family:Consolas,monospace;text-align:right}.pill{display:inline-block;padding:2px 7px;border-radius:4px;font-size:11px;font-weight:600}");
        sb.AppendLine(".live{background:#0d333d;color:#22d3ee}.warn{background:#3a2a0b;color:#fbbf24}.unavail{background:#1e2633;color:#94a3b8}");
        sb.AppendLine("</style></head><body>");
        sb.AppendLine("<h1>Deep Hardware Monitor Report</h1>");
        sb.AppendLine($"<p class=\"muted\">Generated UTC: {H(generatedAt.ToString("O", CultureInfo.InvariantCulture))} · Local-only export · Serial numbers and computer names omitted</p>");

        sb.AppendLine("<h2>Providers</h2><div class=\"card\"><table><tr><th>Provider</th><th>Version</th><th>State</th><th>Message</th></tr>");
        foreach (var p in snapshot.Providers)
        {
            sb.AppendLine($"<tr><td>{H(ProviderNames.Display(p.ProviderId))}</td><td>{H(p.ProviderVersion)}</td><td>{H(p.State.ToString())}</td><td>{H(p.Message)}</td></tr>");
        }
        sb.AppendLine("</table></div>");

        if (snapshot.Inventory is { } inv)
        {
            sb.AppendLine($"<h2>System Inventory ({H(ProviderNames.Display(inv.Provider))} {H(inv.ProviderVersion)})</h2>");
            foreach (var sec in inv.Sections)
            {
                sb.AppendLine($"<div class=\"card\"><strong>{H(sec.Title)}</strong><table>");
                foreach (var item in sec.Items)
                {
                    sb.AppendLine($"<tr><td style=\"width:240px\" class=\"muted\">{H(item.Label)}</td><td>{H(item.Value)}</td></tr>");
                }
                sb.AppendLine("</table>");
                if (!string.IsNullOrWhiteSpace(sec.Note))
                {
                    sb.AppendLine($"<p class=\"muted\">{H(sec.Note)}</p>");
                }
                sb.AppendLine("</div>");
            }
        }

        if (snapshot.Diagnostics.Count > 0)
        {
            sb.AppendLine("<h2>Diagnostics</h2><div class=\"card\"><table><tr><th>Title</th><th>Severity</th><th>Confidence</th><th>Evidence</th></tr>");
            foreach (var d in snapshot.Diagnostics)
            {
                sb.AppendLine($"<tr><td>{H(d.Title)}</td><td>{H(d.Severity.ToString())}</td><td>{H(d.Confidence.ToString())}</td><td>{H(d.Evidence)}</td></tr>");
            }
            sb.AppendLine("</table></div>");
        }

        var hardwareMap = snapshot.Devices.ToDictionary(d => d.HardwareId, d => d.Name, StringComparer.Ordinal);
        sb.AppendLine($"<h2>Sensor Readings ({snapshot.Readings.Count})</h2><div class=\"card\"><table><tr><th>Sensor</th><th>Hardware</th><th>Type</th><th class=\"num\">Value</th><th>Unit</th><th>Status</th><th>Origin</th><th>Note</th></tr>");
        foreach (var r in snapshot.Readings)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var hwName = hardwareMap.TryGetValue(r.HardwareId, out var name) ? name : r.HardwareId;
            var valText = r.IsAvailable && r.Value is { } v ? v.ToString("0.###", CultureInfo.InvariantCulture) : "Unavailable";
            var pillClass = !r.IsAvailable ? "unavail" : (r.Quality == "suspect-zero" || r.IsStale ? "warn" : "live");
            var status = !r.IsAvailable ? "Unavailable" : (r.IsStale ? "Stale" : (r.Quality == "suspect-zero" ? "Check" : "Live"));
            sb.AppendLine($"<tr><td>{H(r.Name)}</td><td>{H(hwName)}</td><td>{H(r.SensorType)}</td><td class=\"num\">{H(valText)}</td><td>{H(r.Unit)}</td><td><span class=\"pill {pillClass}\">{status}</span></td><td>{H(r.ValueOrigin.ToString())}</td><td class=\"muted\">{H(r.AvailabilityNote)}</td></tr>");
        }
        sb.AppendLine("</table></div></body></html>");

        await File.WriteAllTextAsync(path, sb.ToString(), Encoding.UTF8, cancellationToken);
        return new ReportExportResult(path, snapshot.Readings.Count, generatedAt);
    }

    private static string H(string? text) => string.IsNullOrEmpty(text) ? string.Empty : WebUtility.HtmlEncode(text);
    private static string Csv(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        if (value.Contains(',', StringComparison.Ordinal)
            || value.Contains('"', StringComparison.Ordinal)
            || value.Contains('\n', StringComparison.Ordinal)
            || value.Contains('\r', StringComparison.Ordinal))
        {
            return $"\"{value.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
        }

        return value;
    }
}
