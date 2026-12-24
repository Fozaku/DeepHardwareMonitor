using HardwareMonitor.Core.Domain;

namespace HardwareMonitor.Engine.Tests;

public sealed class ProviderNamesTests
{
    [Theory]
    [InlineData("deep-hardware-monitor", "Deep Hardware Monitor")]
    [InlineData("librehardwaremonitor", "Deep Hardware Monitor")]
    [InlineData("windows-memory", "Deep Hardware Monitor · Memory")]
    [InlineData("windows-cpu", "Deep Hardware Monitor · CPU Clock")]
    [InlineData("windows-thermal", "Deep Hardware Monitor · Thermal Zone")]
    [InlineData("windows-inventory", "Deep Hardware Monitor · System Inventory")]
    [InlineData("windows-storage", "Deep Hardware Monitor · Storage Health")]
    public void Display_MapsProviderIdsToProductBrand(string providerId, string expected)
    {
        Assert.Equal(expected, ProviderNames.Display(providerId));
    }

    [Fact]
    public void Display_UnknownProviderIsPreservedForHonestAttribution()
    {
        Assert.Equal("custom-device", ProviderNames.Display("custom-device"));
    }

    [Theory]
    [InlineData("deep-hardware-monitor")]
    [InlineData("librehardwaremonitor")]
    [InlineData("windows-memory")]
    [InlineData("windows-cpu")]
    [InlineData("windows-thermal")]
    [InlineData("windows-inventory")]
    [InlineData("windows-storage")]
    public void CompactDisplay_UsesBrandOnlyForKnownProviders(string providerId)
    {
        Assert.Equal("Deep Hardware Monitor", ProviderNames.CompactDisplay(providerId));
    }

    [Fact]
    public void CompactDisplay_PreservesUnknownProvider()
    {
        Assert.Equal("custom-device", ProviderNames.CompactDisplay("custom-device"));
    }
}
