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
            DiagnosticSeverity.Critical => ThemePalette.ErrorTextBrush,
            DiagnosticSeverity.Warning => ThemePalette.WarningTextBrush,
            _ => ThemePalette.LiveBrush,
        };
        SeverityBadgeBg = finding.Severity switch
        {
            DiagnosticSeverity.Critical => ThemePalette.ErrorBadgeBg,
            DiagnosticSeverity.Warning => ThemePalette.WarnBadgeBg,
            _ => ThemePalette.LiveBadgeBg,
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
