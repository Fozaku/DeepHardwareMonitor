using Avalonia;
using Avalonia.Media;
using Avalonia.Styling;

namespace HardwareMonitor.UI;

/// <summary>
/// Theme-aware brushes for values produced in view models (status colours, badges and chart accents).
/// XAML uses the matching resources from App.axaml; this keeps generated rows in sync with the active theme.
/// </summary>
public static class ThemePalette
{
    private static SolidColorBrush Brush(string color) => new(Color.Parse(color));

    private static readonly IBrush DarkLive = Brush("#22D3EE");
    private static readonly IBrush LightLive = Brush("#0E7490");
    private static readonly IBrush DarkPrimary = Brush("#EAF2FA");
    private static readonly IBrush LightPrimary = Brush("#17263A");
    private static readonly IBrush DarkMuted = Brush("#9AAEC3");
    private static readonly IBrush LightMuted = Brush("#5C7188");
    private static readonly IBrush DarkOk = Brush("#34D399");
    private static readonly IBrush LightOk = Brush("#047857");
    private static readonly IBrush DarkWarning = Brush("#F59E0B");
    private static readonly IBrush LightWarning = Brush("#B45309");
    private static readonly IBrush DarkError = Brush("#EF4444");
    private static readonly IBrush LightError = Brush("#DC2626");
    private static readonly IBrush DarkIndigo = Brush("#818CF8");
    private static readonly IBrush LightIndigo = Brush("#4F46E5");
    private static readonly IBrush DarkTrack = Brush("#223047");
    private static readonly IBrush LightTrack = Brush("#DCE7F3");

    private static readonly IBrush DarkPCoreBg = Brush("#123644");
    private static readonly IBrush LightPCoreBg = Brush("#D8EEF6");
    private static readonly IBrush DarkECoreBg = Brush("#1E2440");
    private static readonly IBrush LightECoreBg = Brush("#E9E8FF");
    private static readonly IBrush DarkLiveBg = Brush("#0D2F3A");
    private static readonly IBrush LightLiveBg = Brush("#DDF2F8");
    private static readonly IBrush DarkWarnBg = Brush("#36260B");
    private static readonly IBrush LightWarnBg = Brush("#FFF0D2");
    private static readonly IBrush DarkErrorBg = Brush("#3B1419");
    private static readonly IBrush LightErrorBg = Brush("#FDE5E3");
    private static readonly IBrush DarkMutedBg = Brush("#1B222E");
    private static readonly IBrush LightMutedBg = Brush("#E8EEF5");

    private static readonly IBrush DarkInfoBorder = Brush("#1B5E70");
    private static readonly IBrush LightInfoBorder = Brush("#8CCEDF");
    private static readonly IBrush DarkWarnBorder = Brush("#92400E");
    private static readonly IBrush LightWarnBorder = Brush("#E2B55C");
    private static readonly IBrush DarkNeutralBorder = Brush("#2A3548");
    private static readonly IBrush LightNeutralBorder = Brush("#C8D6E4");
    private static readonly IBrush DarkErrorBorder = Brush("#7F1D1D");
    private static readonly IBrush LightErrorBorder = Brush("#E8A29C");

    public static bool IsLight => ThemeManager.IsLight;

    public static IBrush LiveBrush => IsLight ? LightLive : DarkLive;
    public static IBrush LiveTextBrush => IsLight ? LightLive : DarkLive;
    public static IBrush PrimaryBrush => IsLight ? LightPrimary : DarkPrimary;
    public static IBrush MutedBrush => IsLight ? LightMuted : DarkMuted;
    public static IBrush OkGreenBrush => IsLight ? LightOk : DarkOk;
    public static IBrush WarningBrush => IsLight ? LightWarning : DarkWarning;
    public static IBrush WarningTextBrush => IsLight ? LightWarning : DarkWarning;
    public static IBrush ErrorBrush => IsLight ? LightError : DarkError;
    public static IBrush ErrorTextBrush => IsLight ? LightError : DarkError;
    public static IBrush IndigoBrush => IsLight ? LightIndigo : DarkIndigo;
    public static IBrush TrackBrush => IsLight ? LightTrack : DarkTrack;

    public static IBrush PCoreBadgeBg => IsLight ? LightPCoreBg : DarkPCoreBg;
    public static IBrush ECoreBadgeBg => IsLight ? LightECoreBg : DarkECoreBg;
    public static IBrush LiveBadgeBg => IsLight ? LightLiveBg : DarkLiveBg;
    public static IBrush WarnBadgeBg => IsLight ? LightWarnBg : DarkWarnBg;
    public static IBrush ErrorBadgeBg => IsLight ? LightErrorBg : DarkErrorBg;
    public static IBrush MutedBadgeBg => IsLight ? LightMutedBg : DarkMutedBg;

    public static IBrush InfoBadgeBorder => IsLight ? LightInfoBorder : DarkInfoBorder;
    public static IBrush WarnBadgeBorder => IsLight ? LightWarnBorder : DarkWarnBorder;
    public static IBrush NeutralBadgeBorder => IsLight ? LightNeutralBorder : DarkNeutralBorder;
    public static IBrush ErrorBadgeBorder => IsLight ? LightErrorBorder : DarkErrorBorder;
}
