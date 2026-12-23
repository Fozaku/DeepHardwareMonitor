using HardwareMonitor.Core.Domain;

namespace HardwareMonitor.UI.ViewModels;

public sealed class HardwareDeviceViewModel
{
    public HardwareDeviceViewModel(HardwareDevice device)
    {
        Name = device.Name;
        CategoryText = device.Category.ToString().ToUpperInvariant();
        DetailText = device.ParentHardwareId is null
            ? ProviderNames.Display(device.Provider)
            : $"{ProviderNames.Display(device.Provider)} · component";
        HardwareId = device.HardwareId;
    }

    public string Name { get; }
    public string CategoryText { get; }
    public string DetailText { get; }
    public string HardwareId { get; }
}
