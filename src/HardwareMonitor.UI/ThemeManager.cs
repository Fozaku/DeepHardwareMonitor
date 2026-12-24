using Avalonia;
using Avalonia.Styling;
using HardwareMonitor.Core.Domain;

namespace HardwareMonitor.UI;

/// <summary>
/// Applies the persisted appearance setting to the Avalonia application and exposes friendly labels.
/// </summary>
public static class ThemeManager
{
    public static bool IsLight =>
        Application.Current?.ActualThemeVariant == ThemeVariant.Light
        || string.Equals(CurrentTheme, MonitoringSettings.LightTheme, StringComparison.OrdinalIgnoreCase);

    public static string CurrentTheme { get; private set; } = MonitoringSettings.DarkTheme;

    public static string Normalize(string? theme) =>
        string.Equals(theme, MonitoringSettings.LightTheme, StringComparison.OrdinalIgnoreCase)
            ? MonitoringSettings.LightTheme
            : MonitoringSettings.DarkTheme;

    public static void Apply(string? theme)
    {
        CurrentTheme = Normalize(theme);
        if (Application.Current is { } application)
        {
            application.RequestedThemeVariant = CurrentTheme == MonitoringSettings.LightTheme
                ? ThemeVariant.Light
                : ThemeVariant.Dark;
        }
    }
}
