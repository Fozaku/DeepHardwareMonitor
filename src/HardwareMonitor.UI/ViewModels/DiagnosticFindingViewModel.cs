using Avalonia.Media;
using HardwareMonitor.Core.Domain;

namespace HardwareMonitor.UI.ViewModels;

public sealed class DiagnosticFindingViewModel
{
    public DiagnosticFindingViewModel(DiagnosticFinding finding, string hardwareName)
    {
        Title = finding.Title;
        SeverityText = finding.Severity.ToString().ToUpperInvariant();
        SeverityBrush = finding.Severity switch
        {
            DiagnosticSeverity.Critical => new SolidColorBrush(Color.Parse("#F87171")),
            DiagnosticSeverity.Warning => new SolidColorBrush(Color.Parse("#FBBF24")),
            _ => new SolidColorBrush(Color.Parse("#22D3EE")),
        };
        SeverityBadgeBg = finding.Severity switch
        {
            DiagnosticSeverity.Critical => new SolidColorBrush(Color.Parse("#3B1419")),
            DiagnosticSeverity.Warning => new SolidColorBrush(Color.Parse("#36260B")),
            _ => new SolidColorBrush(Color.Parse("#0D2F3A")),
        };
        ConfidenceText = $"Confidence: {finding.Confidence}";
        HardwareName = hardwareName;
        Evidence = finding.Evidence;
        Recommendation = finding.Recommendation ?? string.Empty;
        HasRecommendation = !string.IsNullOrWhiteSpace(finding.Recommendation);
        RuleId = finding.RuleId;
    }

    public string Title { get; }
    public string SeverityText { get; }
    public IBrush SeverityBrush { get; }
    public IBrush SeverityBadgeBg { get; }
    public string ConfidenceText { get; }
    public string HardwareName { get; }
    public string Evidence { get; }
    public string Recommendation { get; }
    public bool HasRecommendation { get; }
    public string RuleId { get; }
}
