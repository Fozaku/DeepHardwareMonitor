namespace HardwareMonitor.Core.Domain;

/// <summary>
/// Product-facing provider labels. App-owned provider IDs are used for
/// provenance, history keys and diagnostics, while the UI and reports always
/// present the application's own brand. Legacy provider IDs from earlier local
/// data are mapped to the same labels so old history never shows third-party
/// product names.
/// </summary>
public static class ProviderNames
{
    public const string Brand = "Deep Hardware Monitor";
    public const string CoreProviderId = "deep-hardware-monitor";
    public const string LegacyCoreProviderId = "librehardwaremonitor";
    public const string WindowsMemoryProviderId = "windows-memory";
    public const string WindowsCpuProviderId = "windows-cpu";
    public const string WindowsThermalProviderId = "windows-thermal";
    public const string WindowsInventoryProviderId = "windows-inventory";
    public const string WindowsStorageProviderId = "windows-storage";

    public static string Display(string? providerId)
    {
        var id = providerId?.Trim();
        return id switch
        {
            CoreProviderId or LegacyCoreProviderId => Brand,
            WindowsMemoryProviderId => "Deep Hardware Monitor · Memory",
            WindowsCpuProviderId => "Deep Hardware Monitor · CPU Clock",
            WindowsThermalProviderId => "Deep Hardware Monitor · Thermal Zone",
            WindowsInventoryProviderId => "Deep Hardware Monitor · System Inventory",
            WindowsStorageProviderId => "Deep Hardware Monitor · Storage Health",
            _ => string.IsNullOrEmpty(id) ? Brand : id,
        };
    }

    /// <summary>
    /// Brand-only display for tight spaces such as overview provenance lines.
    /// Unknown provider IDs are preserved for honest attribution.
    /// </summary>
    public static string CompactDisplay(string? providerId)
    {
        var id = providerId?.Trim();
        return id switch
        {
            CoreProviderId
                or LegacyCoreProviderId
                or WindowsMemoryProviderId
                or WindowsCpuProviderId
                or WindowsThermalProviderId
                or WindowsInventoryProviderId
                or WindowsStorageProviderId => Brand,
            _ => Display(id),
        };
    }
}
