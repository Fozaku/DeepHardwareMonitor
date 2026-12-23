using System.Globalization;
using System.Text;
using HardwareMonitor.Core.Abstractions;
using HardwareMonitor.Core.Domain;

namespace HardwareMonitor.Engine.Reporting;

/// <summary>
/// Minimal dependency-free PDF 1.4 writer for the hardware report. Uses built-in
/// Helvetica fonts with WinAnsi encoding; characters outside Latin-1 are replaced
/// with '?' rather than silently mangled. Sensor rows are truncated to fit columns.
/// </summary>
internal sealed class PdfReportWriter
{
    private const double PageWidth = 595;
    private const double PageHeight = 842;
    private const double Margin = 40;
    private const double FooterY = 22;

    private readonly List<StringBuilder> _pages = [];
    private StringBuilder _current = new();
    private double _y;
    private string _footer = string.Empty;

    private PdfReportWriter(MonitoringSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var generatedAt = snapshot.GeneratedAt == default ? DateTimeOffset.UtcNow : snapshot.GeneratedAt;
        _footer = $"Deep Hardware Monitor - generated {generatedAt.ToLocalTime():yyyy-MM-dd HH:mm:ss}";

        AddPage();
        Compose(snapshot, generatedAt);
        for (var index = 0; index < _pages.Count; index++)
        {
            AppendText(_pages[index], $"{_footer} - page {index + 1} of {_pages.Count}", Margin, FooterY, 7.5, bold: false);
        }
    }

    public static byte[] Write(MonitoringSnapshot snapshot) => new PdfReportWriter(snapshot).Serialize();

    private void Compose(MonitoringSnapshot snapshot, DateTimeOffset generatedAt)
    {
        WriteLine("Deep Hardware Monitor Report", 18, bold: true, spacing: 6);
        WriteWrapped(
            $"Generated {generatedAt.ToLocalTime():yyyy-MM-dd HH:mm:ss zzz}. Read-only snapshot. Values are shown as reported; unavailable values are marked Unavailable and are never replaced with zero.",
            9);
        WriteBlank(8);

        WriteLine("Providers", 12, bold: true, spacing: 3);
        foreach (var provider in snapshot.Providers)
        {
            WriteWrapped($"{ProviderNames.Display(provider.ProviderId)} {provider.ProviderVersion} - {provider.State}: {provider.Message}", 9, indent: 8);
        }

        if (snapshot.Providers.Count == 0)
        {
            WriteWrapped("No providers were configured.", 9);
        }

        WriteBlank(6);
        WriteLine("Diagnostics", 12, bold: true, spacing: 3);
        if (snapshot.Diagnostics.Count == 0)
        {
            WriteWrapped("No findings from the active rules.", 9, indent: 8);
        }
        else
        {
            foreach (var finding in snapshot.Diagnostics)
            {
                WriteWrapped($"[{finding.Severity}] {finding.Title} (confidence: {finding.Confidence})", 9, bold: true, indent: 8);
                WriteWrapped($"Evidence: {finding.Evidence}", 9, indent: 16);
                if (!string.IsNullOrWhiteSpace(finding.Recommendation))
                {
                    WriteWrapped($"Recommendation: {finding.Recommendation}", 9, indent: 16);
                }
            }
        }

        if (snapshot.Inventory is { } inventory)
        {
            WriteBlank(6);
            WriteLine("Hardware inventory", 12, bold: true, spacing: 3);
            WriteWrapped($"Source: {ProviderNames.Display(inventory.Provider)} {inventory.ProviderVersion}, collected {inventory.CollectedAt.ToLocalTime():yyyy-MM-dd HH:mm:ss}.", 8, indent: 8);
            foreach (var section in inventory.Sections)
            {
                WriteWrapped(section.Title, 10, bold: true, indent: 8);
                foreach (var item in section.Items)
                {
                    WriteWrapped($"{item.Label}: {item.Value}", 8.5, indent: 16);
                }

                if (!string.IsNullOrWhiteSpace(section.Note))
                {
                    WriteWrapped($"Note: {section.Note}", 7.5, indent: 16);
                }
            }
        }

        WriteBlank(6);
        WriteLine("Devices", 12, bold: true, spacing: 3);
        foreach (var device in snapshot.Devices)
        {
            WriteWrapped($"[{device.Category}] {device.Name} - {device.HardwareId} ({ProviderNames.Display(device.Provider)})", 8.5, indent: 8);
        }

        WriteBlank(6);
        WriteLine("Sensor readings", 12, bold: true, spacing: 3);
        WriteTableRow(["Sensor", "Hardware", "Value", "Unit", "Status", "Origin"], bold: true, size: 8);
        WriteSeparator();
        foreach (var reading in snapshot.Readings)
        {
            EnsureSpace(11);
            var value = reading.IsAvailable && reading.Value is { } number
                ? number.ToString("0.###", CultureInfo.InvariantCulture)
                : "Unavailable";
            WriteTableRow(
                [
                    reading.Name,
                    ShortHardware(reading.HardwareId),
                    value,
                    reading.Unit,
                    Status(reading),
                    reading.ValueOrigin.ToString(),
                ],
                bold: false,
                size: 7.5,
                rowHeight: 11);
        }

        if (snapshot.Readings.Count == 0)
        {
            WriteWrapped("No sensor readings were recorded.", 9, indent: 8);
        }
    }

    private static string ShortHardware(string hardwareId)
    {
        var last = hardwareId.TrimEnd('/').Split('/').LastOrDefault() ?? hardwareId;
        return last.Length > 26 ? last[..23] + "..." : last;
    }

    private static string Status(SensorReading reading)
    {
        if (!reading.IsAvailable || reading.Value is null)
        {
            return "Unavailable";
        }

        if (reading.IsStale)
        {
            return "Stale";
        }

        if (reading.Quality == ReadingQuality.SuspectZero)
        {
            return "Check";
        }

        return reading.Quality == ReadingQuality.ProviderError ? "Error" : "Live";
    }

    private void WriteTableRow(string[] cells, bool bold, double size, double rowHeight = 12)
    {
        double[] widths = [150, 118, 55, 40, 55, 57];
        EnsureSpace(rowHeight);
        _y -= rowHeight;
        var x = Margin;
        for (var index = 0; index < cells.Length && index < widths.Length; index++)
        {
            var text = Fit(cells[index], size, widths[index]);
            AppendText(_current, text, x, _y, size, bold);
            x += widths[index];
        }
    }

    private void WriteSeparator()
    {
        EnsureSpace(6);
        _y -= 2;
        _current.Append("0.5 w ").Append(Format(Margin)).Append(' ').Append(Format(_y))
            .Append(" m ").Append(Format(PageWidth - Margin)).Append(' ').Append(Format(_y)).Append(" l S\n");
        _y -= 4;
    }

    private void WriteLine(string text, double size, bool bold = false, double indent = 0, double spacing = 2)
    {
        EnsureSpace(size + spacing);
        _y -= size;
        AppendText(_current, Sanitize(text), Margin + indent, _y, size, bold);
        _y -= spacing;
    }

    private void WriteWrapped(string text, double size, bool bold = false, double indent = 0)
    {
        var maxWidth = PageWidth - 2 * Margin - indent;
        var maxChars = Math.Max(20, (int)(maxWidth / (size * 0.52)));
        var words = Sanitize(text).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var line = new StringBuilder();

        foreach (var word in words)
        {
            var pending = word;
            while (pending.Length > maxChars)
            {
                if (line.Length > 0)
                {
                    WriteLine(line.ToString(), size, bold, indent, 1.5);
                    line.Clear();
                }

                WriteLine(pending[..maxChars], size, bold, indent, 1.5);
                pending = pending[maxChars..];
            }

            if (pending.Length == 0)
            {
                continue;
            }

            if (line.Length > 0 && line.Length + 1 + pending.Length > maxChars)
            {
                WriteLine(line.ToString(), size, bold, indent, 1.5);
                line.Clear();
            }

            if (line.Length > 0)
            {
                line.Append(' ');
            }

            line.Append(pending);
        }

        if (line.Length > 0)
        {
            WriteLine(line.ToString(), size, bold, indent, 1.5);
        }
    }

    private void WriteBlank(double height)
    {
        EnsureSpace(height);
        _y -= height;
    }

    private void EnsureSpace(double height)
    {
        if (_y - height < Margin)
        {
            AddPage();
        }
    }

    private void AddPage()
    {
        _current = new StringBuilder();
        _pages.Add(_current);
        _y = PageHeight - Margin;
    }

    private static void AppendText(StringBuilder builder, string text, double x, double y, double size, bool bold)
    {
        builder.Append("BT /").Append(bold ? "F2" : "F1").Append(' ')
            .Append(Format(size)).Append(" Tf 1 0 0 1 ")
            .Append(Format(x)).Append(' ').Append(Format(y)).Append(" Tm (")
            .Append(Escape(text)).Append(") Tj ET\n");
    }

    private static string Fit(string text, double size, double width)
    {
        var clean = Sanitize(text);
        var maxChars = Math.Max(1, (int)(width / (size * 0.52)));
        return clean.Length <= maxChars ? clean : clean[..Math.Max(1, maxChars - 3)] + "...";
    }

    private static string Sanitize(string text)
    {
        var builder = new StringBuilder(text.Length);
        foreach (var character in text)
        {
            if (character is '\r' or '\n' or '\t')
            {
                builder.Append(' ');
            }
            else if (character >= 0x20)
            {
                builder.Append(character <= 0xFF ? character : '?');
            }
        }

        return builder.ToString().Trim();
    }

    private static string Escape(string text)
    {
        var builder = new StringBuilder(text.Length + 8);
        foreach (var character in text)
        {
            switch (character)
            {
                case '\\':
                    builder.Append("\\\\");
                    break;
                case '(':
                    builder.Append("\\(");
                    break;
                case ')':
                    builder.Append("\\)");
                    break;
                default:
                    builder.Append(character);
                    break;
            }
        }

        return builder.ToString();
    }

    private static string Format(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);

    private byte[] Serialize()
    {
        var latin1 = Encoding.Latin1;
        var objects = new List<byte[]>
        {
            latin1.GetBytes("<< /Type /Catalog /Pages 2 0 R >>"),
            latin1.GetBytes($"<< /Type /Pages /Kids [{string.Join(' ', Enumerable.Range(0, _pages.Count).Select(index => $"{5 + index * 2} 0 R"))}] /Count {_pages.Count} >>"),
            latin1.GetBytes("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>"),
            latin1.GetBytes("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>"),
        };

        for (var index = 0; index < _pages.Count; index++)
        {
            var pageObjectNumber = 5 + index * 2;
            var contentObjectNumber = pageObjectNumber + 1;
            objects.Add(latin1.GetBytes(
                $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {Format(PageWidth)} {Format(PageHeight)}] "
                + $"/Resources << /Font << /F1 3 0 R /F2 4 0 R >> >> /Contents {contentObjectNumber} 0 R >>"));

            var content = latin1.GetBytes(_pages[index].ToString());
            var stream = new MemoryStream();
            var header = latin1.GetBytes($"<< /Length {content.Length} >>\nstream\n");
            stream.Write(header);
            stream.Write(content);
            stream.Write(latin1.GetBytes("\nendstream"));
            objects.Add(stream.ToArray());
        }

        using var output = new MemoryStream();
        output.Write(latin1.GetBytes("%PDF-1.4\n%\u00e2\u00e3\u00cf\u00d3\n"));

        var offsets = new long[objects.Count + 1];
        for (var index = 0; index < objects.Count; index++)
        {
            offsets[index + 1] = output.Position;
            var header = latin1.GetBytes($"{index + 1} 0 obj\n");
            output.Write(header);
            output.Write(objects[index]);
            output.Write(latin1.GetBytes("\nendobj\n"));
        }

        var xrefPosition = output.Position;
        var xref = new StringBuilder();
        xref.Append("xref\n0 ").Append(objects.Count + 1).Append('\n');
        xref.Append("0000000000 65535 f \n");
        for (var index = 1; index <= objects.Count; index++)
        {
            xref.Append(offsets[index].ToString("D10", CultureInfo.InvariantCulture)).Append(" 00000 n \n");
        }

        xref.Append("trailer\n<< /Size ").Append(objects.Count + 1).Append(" /Root 1 0 R >>\nstartxref\n")
            .Append(xrefPosition.ToString(CultureInfo.InvariantCulture)).Append("\n%%EOF\n");
        output.Write(latin1.GetBytes(xref.ToString()));
        return output.ToArray();
    }
}
