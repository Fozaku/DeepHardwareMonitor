using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using HardwareMonitor.Core.Abstractions;
using HardwareMonitor.Core.Domain;
using HardwareMonitor.Engine.Reporting;

namespace HardwareMonitor.Engine.Tests;

public sealed class ReportExporterTests
{
    [Fact]
    public async Task ExportJson_WritesSnapshotAndKeepsUnavailableAsNull()
    {
        var directory = CreateTempDirectory();
        try
        {
            var snapshot = Snapshot();
            var result = await new ReportExporter(directory).ExportJsonAsync(snapshot);

            Assert.True(File.Exists(result.Path));
            Assert.Equal(2, result.ReadingCount);

            using var document = JsonDocument.Parse(await File.ReadAllTextAsync(result.Path));
            var root = document.RootElement;
            Assert.Equal("Deep Hardware Monitor", root.GetProperty("application").GetString());
            Assert.Equal(2, root.GetProperty("readings").GetArrayLength());
            Assert.Equal(1, root.GetProperty("diagnostics").GetArrayLength());
            Assert.Equal(1, root.GetProperty("inventory").GetProperty("sections").GetArrayLength());

            var unavailable = root.GetProperty("readings")[1];
            Assert.Equal(JsonValueKind.Null, unavailable.GetProperty("value").ValueKind);
            Assert.False(unavailable.GetProperty("isAvailable").GetBoolean());
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task ExportCsv_WritesHeaderAndEscapedRows()
    {
        var directory = CreateTempDirectory();
        try
        {
            var result = await new ReportExporter(directory).ExportCsvAsync(Snapshot());
            var lines = await File.ReadAllLinesAsync(result.Path);

            Assert.Equal(3, lines.Length);
            Assert.StartsWith("GeneratedAtUtc,Provider", lines[0], StringComparison.Ordinal);
            Assert.Contains("\"Sensor, with comma\"", lines[1], StringComparison.Ordinal);
            Assert.Contains(",false,", lines[2], StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task ExportPdf_WritesValidMultiPageDocument()
    {
        var directory = CreateTempDirectory();
        try
        {
            var snapshot = Snapshot();
            var template = snapshot.Readings[0];
            var many = snapshot with
            {
                Readings = Enumerable.Range(0, 160)
                    .Select(index => template with
                    {
                        SensorId = $"test:sensor/{index}",
                        Name = $"Synthetic sensor {index} (test name)",
                    })
                    .ToList(),
            };

            var result = await new ReportExporter(directory).ExportPdfAsync(many);
            var bytes = await File.ReadAllBytesAsync(result.Path);
            var text = Encoding.Latin1.GetString(bytes);

            Assert.Equal(160, result.ReadingCount);
            Assert.StartsWith("%PDF-1.4", text, StringComparison.Ordinal);
            Assert.Contains("%%EOF", text, StringComparison.Ordinal);
            Assert.Contains("/Type /Page", text, StringComparison.Ordinal);
            Assert.Contains("Deep Hardware Monitor Report", text, StringComparison.Ordinal);

            var countMatch = Regex.Match(text, @"/Count (\d+)");
            Assert.True(countMatch.Success);
            Assert.True(int.Parse(countMatch.Groups[1].Value) > 1);

            var startXref = Regex.Match(text, @"startxref\n(\d+)\n%%EOF");
            Assert.True(startXref.Success);
            var offset = int.Parse(startXref.Groups[1].Value);
            Assert.Equal("xref", text.Substring(offset, 4));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task ExportHtml_WritesSelfContainedReportWithEscapedContent()
    {
        var directory = CreateTempDirectory();
        try
        {
            var result = await new ReportExporter(directory).ExportHtmlAsync(Snapshot());
            var html = await File.ReadAllTextAsync(result.Path);

            Assert.True(File.Exists(result.Path));
            Assert.Equal(2, result.ReadingCount);
            Assert.Contains("<!DOCTYPE html>", html, StringComparison.Ordinal);
            Assert.Contains("Deep Hardware Monitor Report", html, StringComparison.Ordinal);
            Assert.Contains("Sensor, with comma", html, StringComparison.Ordinal);
            Assert.Contains("Unavailable", html, StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
    private static MonitoringSnapshot Snapshot()
    {
        var timestamp = new DateTimeOffset(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);
        var device = new HardwareDevice
        {
            HardwareId = "windows-memory:physical",
            Name = "Physical Memory (Windows)",
            Category = HardwareCategory.Memory,
            Provider = "windows-memory",
            ProviderVersion = "1.0.0",
        };

        return new MonitoringSnapshot
        {
            Providers =
            [
                new ProviderStatus
                {
                    ProviderId = "windows-memory",
                    ProviderVersion = "1.0.0",
                    State = ProviderState.Ready,
                    Message = "ready",
                    Timestamp = timestamp,
                },
            ],
            Devices = [device],
            Readings =
            [
                new SensorReading
                {
                    SensorId = "windows-memory:memory/load",
                    HardwareId = device.HardwareId,
                    Name = "Sensor, with comma",
                    SensorType = SensorTypes.Load,
                    Value = 82,
                    Unit = Units.Percent,
                    Provider = "windows-memory",
                    ProviderVersion = "1.0.0",
                    Timestamp = timestamp,
                    IsAvailable = true,
                    Quality = ReadingQuality.OsReported,
                    ValueOrigin = ValueOrigin.OsReported,
                },
                new SensorReading
                {
                    SensorId = "windows-memory:memory/available",
                    HardwareId = device.HardwareId,
                    Name = "Physical Memory Available",
                    SensorType = SensorTypes.Data,
                    Value = null,
                    Unit = Units.Gigabyte,
                    Provider = "windows-memory",
                    ProviderVersion = "1.0.0",
                    Timestamp = timestamp,
                    IsAvailable = false,
                    Quality = ReadingQuality.OsReported,
                    AvailabilityNote = "not reported",
                    ValueOrigin = ValueOrigin.OsReported,
                },
            ],
            Inventory = new SystemInventory
            {
                Provider = "windows-inventory",
                ProviderVersion = "1.0.0",
                CollectedAt = timestamp,
                Sections =
                [
                    new InventorySection
                    {
                        Title = "System & OS",
                        Items = [new InventoryItem { Label = "OS", Value = "Test" }],
                    },
                ],
            },
            Diagnostics =
            [
                new DiagnosticFinding
                {
                    RuleId = "test-rule",
                    Title = "Test finding",
                    Severity = DiagnosticSeverity.Info,
                    Confidence = DiagnosticConfidence.Possible,
                    Evidence = "evidence",
                    DetectedAt = timestamp,
                },
            ],
            GeneratedAt = timestamp,
        };
    }

    private static string CreateTempDirectory()
    {
        var directory = Path.Combine(Path.GetTempPath(), "HardwareMonitor.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        return directory;
    }
}
