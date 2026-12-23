using System.Runtime.Versioning;
using HardwareMonitor.Providers.Windows;

namespace HardwareMonitor.Providers.Windows.Tests;

[SupportedOSPlatform("windows")]
public sealed class WindowsDriverAccessServiceTests
{
    [Fact]
    public void InstalledAndDeviceAccessible_ReportsAccessibleWithVersion()
    {
        var service = new WindowsDriverAccessService(() => (true, "2.2.0.0"), () => true);

        Assert.True(service.IsPawnIoInstalled);
        Assert.True(service.IsPawnIoAccessible);
        Assert.Equal("2.2.0.0", service.PawnIoVersion);
    }

    [Fact]
    public void InstalledButAccessDenied_ReportsInstalledNotAccessible()
    {
        var service = new WindowsDriverAccessService(() => (true, "2.2.0.0"), () => false);

        Assert.True(service.IsPawnIoInstalled);
        Assert.False(service.IsPawnIoAccessible);
        Assert.Equal("2.2.0.0", service.PawnIoVersion);
    }

    [Fact]
    public void AccessProbeThrows_TreatedAsNotAccessible()
    {
        var service = new WindowsDriverAccessService(
            () => (true, "2.2.0.0"),
            () => throw new UnauthorizedAccessException("device denied"));

        Assert.True(service.IsPawnIoInstalled);
        Assert.False(service.IsPawnIoAccessible);
    }

    [Fact]
    public void NotInstalled_DoesNotRunAccessProbe()
    {
        var accessProbeCalls = 0;
        var service = new WindowsDriverAccessService(
            () => (false, null),
            () =>
            {
                accessProbeCalls++;
                return true;
            });

        Assert.False(service.IsPawnIoInstalled);
        Assert.False(service.IsPawnIoAccessible);
        Assert.Equal(0, accessProbeCalls);
    }
}
