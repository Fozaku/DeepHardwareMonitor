using Avalonia.Media;
using HardwareMonitor.Core.Domain;

namespace HardwareMonitor.UI.ViewModels;

public sealed class ProviderStatusViewModel
{
    public ProviderStatusViewModel(ProviderStatus status)
    {
        ProviderId = status.ProviderId;
        ProviderName = ProviderNames.Display(status.ProviderId);
        VersionText = string.IsNullOrWhiteSpace(status.ProviderVersion) ? string.Empty : $"v{status.ProviderVersion}";
        StateText = status.State.ToString().ToUpperInvariant();
        Message = status.Message ?? string.Empty;
        StateBrush = status.State switch
        {
            ProviderState.Ready => ThemePalette.LiveBrush,
            ProviderState.Failed => ThemePalette.ErrorTextBrush,
            ProviderState.Initializing => ThemePalette.WarningBrush,
            _ => ThemePalette.MutedBrush,
        };
    }

    public string ProviderId { get; }
    public string ProviderName { get; }
    public string VersionText { get; }
    public string StateText { get; }
    public string Message { get; }
    public IBrush StateBrush { get; }
}
