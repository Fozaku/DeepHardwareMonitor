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
            ProviderState.Ready => new SolidColorBrush(Color.Parse("#22D3EE")),
            ProviderState.Failed => new SolidColorBrush(Color.Parse("#F87171")),
            ProviderState.Initializing => new SolidColorBrush(Color.Parse("#FBBF24")),
            _ => new SolidColorBrush(Color.Parse("#94A3B8")),
        };
    }

    public string ProviderId { get; }
    public string ProviderName { get; }
    public string VersionText { get; }
    public string StateText { get; }
    public string Message { get; }
    public IBrush StateBrush { get; }
}
