using Avalonia.Media;

namespace HardwareMonitor.UI.ViewModels;

public sealed class QuickMetricViewModel
{
    public QuickMetricViewModel(
        string label,
        string valueText,
        string unitText,
        string subText,
        string tooltipText,
        IBrush valueBrush,
        double percent = 0,
        bool hasBar = false,
        IBrush? barBrush = null)
    {
        Label = label;
        ValueText = valueText;
        UnitText = unitText;
        SubText = subText;
        TooltipText = tooltipText;
        ValueBrush = valueBrush;
        Percent = Math.Clamp(percent, 0, 100);
        HasBar = hasBar;
        BarBrush = barBrush ?? ReadingDisplay.LiveBrush;
    }

    public string Label { get; }
    public string ValueText { get; }
    public string UnitText { get; }
    public bool HasUnit => !string.IsNullOrEmpty(UnitText);
    public string SubText { get; }
    public string TooltipText { get; }
    public IBrush ValueBrush { get; }
    public double Percent { get; }
    public bool HasBar { get; }
    public IBrush BarBrush { get; }
}
