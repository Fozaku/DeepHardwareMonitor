using System.Net;
using System.Text;
using HardwareMonitor.Core.Abstractions;
using HardwareMonitor.Engine;

namespace HardwareMonitor.Engine.Tests;

public sealed class UpdateServiceTests
{
    [Fact]
    public async Task CheckAsync_NewerVersion_ReportsUpdateAvailable()
    {
        const string json = """
            {
              "version": "0.2.0",
              "downloadUrl": "https://example.com/DeepHardwareMonitor-Setup-0.2.0.exe",
              "notes": "New diagnostics and history improvements.",
              "publishedAt": "2026-12-24T00:00:00Z"
            }
            """;
        var service = CreateService(json, currentVersion: "0.1.0");

        var result = await service.CheckAsync();

        Assert.Equal(UpdateCheckStatus.UpdateAvailable, result.Status);
        Assert.NotNull(result.Update);
        Assert.Equal("0.2.0", result.Update!.VersionText);
        Assert.Equal("https://example.com/DeepHardwareMonitor-Setup-0.2.0.exe", result.Update.DownloadUrl);
        Assert.Contains("New diagnostics", result.Update.Notes);
    }

    [Fact]
    public async Task CheckAsync_SameOrOlderVersion_ReportsUpToDate()
    {
        const string json = """{ "version": "v0.1.0", "downloadUrl": "https://example.com/setup.exe" }""";
        var service = CreateService(json, currentVersion: "0.1.0");

        var result = await service.CheckAsync();

        Assert.Equal(UpdateCheckStatus.UpToDate, result.Status);
        Assert.Null(result.Update);
    }

    [Fact]
    public async Task CheckAsync_NotConfigured_ReturnsNotConfigured()
    {
        var service = new UpdateService("", currentVersion: "0.1.0");

        var result = await service.CheckAsync();

        Assert.Equal(UpdateCheckStatus.NotConfigured, result.Status);
    }

    [Fact]
    public async Task CheckAsync_InvalidManifest_ReturnsFailed()
    {
        var service = CreateService("not json", currentVersion: "0.1.0");

        var result = await service.CheckAsync();

        Assert.Equal(UpdateCheckStatus.Failed, result.Status);
        Assert.Contains("invalid manifest", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task CheckAsync_UnsafeDownloadUrl_ReturnsFailed()
    {
        const string json = """{ "version": "0.2.0", "downloadUrl": "file:///C:/setup.exe" }""";
        var service = CreateService(json, currentVersion: "0.1.0");

        var result = await service.CheckAsync();

        Assert.Equal(UpdateCheckStatus.Failed, result.Status);
        Assert.Contains("download URL", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    private static UpdateService CreateService(string json, string currentVersion)
    {
        var handler = new StubHandler(json);
        var client = new HttpClient(handler);
        return new UpdateService("https://example.com/update.json", client, currentVersion);
    }

    private sealed class StubHandler(string json) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json"),
            });
    }
}
