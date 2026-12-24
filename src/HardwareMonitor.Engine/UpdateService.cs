using System.Reflection;
using System.Text.Json;
using HardwareMonitor.Core.Abstractions;

namespace HardwareMonitor.Engine;

/// <summary>
/// Checks a small JSON release manifest for a newer application version.
/// Manifest shape: { "version": "0.1.1", "downloadUrl": "https://...", "notes": "...", "publishedAt": "2026-..." }.
/// No automatic download or install is performed; the user decides when to open the download.
/// </summary>
public sealed class UpdateService : IUpdateService, IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true,
    };

    private readonly string? _manifestUrl;
    private readonly HttpClient? _httpClient;
    private readonly bool _ownsClient;

    public UpdateService(string? manifestUrl = null, HttpClient? httpClient = null, string? currentVersion = null)
    {
        _manifestUrl = string.IsNullOrWhiteSpace(manifestUrl) ? null : manifestUrl.Trim();
        _httpClient = httpClient;
        _ownsClient = httpClient is null;
        CurrentVersion = string.IsNullOrWhiteSpace(currentVersion)
            ? ResolveCurrentVersion()
            : currentVersion.Trim();
    }

    public string CurrentVersion { get; }

    public async Task<UpdateCheckResult> CheckAsync(CancellationToken cancellationToken = default)
    {
        if (_manifestUrl is null)
        {
            return new UpdateCheckResult(
                UpdateCheckStatus.NotConfigured,
                null,
                "Update checks are not configured for this build. Download new versions from the official release page.");
        }

        if (!Uri.TryCreate(_manifestUrl, UriKind.Absolute, out var manifestUri)
            || (manifestUri.Scheme != Uri.UriSchemeHttps && manifestUri.Scheme != Uri.UriSchemeHttp))
        {
            return new UpdateCheckResult(
                UpdateCheckStatus.Failed,
                null,
                "The configured update feed URL is not a valid HTTP(S) address.");
        }

        using var client = _httpClient is null ? CreateClient() : null;
        var http = _httpClient ?? client!;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));

        try
        {
            using var response = await http.GetAsync(manifestUri, HttpCompletionOption.ResponseContentRead, timeout.Token)
                .ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return new UpdateCheckResult(
                    UpdateCheckStatus.Failed,
                    null,
                    $"Update feed returned HTTP {(int)response.StatusCode}.");
            }

            var json = await response.Content.ReadAsStringAsync(timeout.Token).ConfigureAwait(false);
            Manifest? manifest;
            try
            {
                manifest = JsonSerializer.Deserialize<Manifest>(json, JsonOptions);
            }
            catch (JsonException)
            {
                return new UpdateCheckResult(
                    UpdateCheckStatus.Failed,
                    null,
                    "Update feed returned an invalid manifest.");
            }

            if (manifest is null
                || string.IsNullOrWhiteSpace(manifest.Version)
                || !TryParseVersion(manifest.Version, out var latest))
            {
                return new UpdateCheckResult(
                    UpdateCheckStatus.Failed,
                    null,
                    "Update manifest is missing a valid version.");
            }

            if (string.IsNullOrWhiteSpace(manifest.DownloadUrl)
                || !Uri.TryCreate(manifest.DownloadUrl, UriKind.Absolute, out var downloadUri)
                || (downloadUri.Scheme != Uri.UriSchemeHttps && downloadUri.Scheme != Uri.UriSchemeHttp))
            {
                return new UpdateCheckResult(
                    UpdateCheckStatus.Failed,
                    null,
                    "Update manifest is missing a valid download URL.");
            }

            var current = TryParseVersion(CurrentVersion, out var parsedCurrent)
                ? parsedCurrent
                : new Version(0, 0);

            var versionText = FormatVersion(latest);
            var info = new UpdateInfo(
                latest,
                versionText,
                downloadUri.AbsoluteUri,
                string.IsNullOrWhiteSpace(manifest.Notes) ? null : manifest.Notes.Trim(),
                manifest.PublishedAt);

            if (latest > current)
            {
                return new UpdateCheckResult(
                    UpdateCheckStatus.UpdateAvailable,
                    info,
                    $"Version {versionText} is available (current {CurrentVersion}).");
            }

            return new UpdateCheckResult(
                UpdateCheckStatus.UpToDate,
                null,
                $"You are running the latest version ({CurrentVersion}).");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            return new UpdateCheckResult(
                UpdateCheckStatus.Failed,
                null,
                "The update check timed out. Check your connection and try again.");
        }
        catch (HttpRequestException ex)
        {
            return new UpdateCheckResult(
                UpdateCheckStatus.Failed,
                null,
                $"Could not reach the update feed: {ex.Message}");
        }
        catch (Exception ex)
        {
            return new UpdateCheckResult(
                UpdateCheckStatus.Failed,
                null,
                $"Update check failed: {ex.Message}");
        }
    }

    public void Dispose()
    {
        if (_ownsClient)
        {
            _httpClient?.Dispose();
        }
    }

    private static HttpClient CreateClient()
    {
        var client = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(10),
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("DeepHardwareMonitor-UpdateCheck/1.0");
        return client;
    }

    private static string ResolveCurrentVersion()
    {
        var assembly = typeof(UpdateService).Assembly;
        var version = assembly.GetName().Version?.ToString(3);
        return string.IsNullOrWhiteSpace(version) ? "0.1.0" : version;
    }

    private static bool TryParseVersion(string text, out Version version)
    {
        var trimmed = text.Trim();
        if (trimmed.StartsWith('v') || trimmed.StartsWith('V'))
        {
            trimmed = trimmed[1..];
        }

        var suffix = trimmed.IndexOfAny(['-', '+', ' ']);
        if (suffix >= 0)
        {
            trimmed = trimmed[..suffix];
        }

        return Version.TryParse(trimmed, out version!);
    }

    private static string FormatVersion(Version version) =>
        version.Revision > 0
            ? version.ToString(4)
            : version.Build >= 0
                ? version.ToString(3)
                : version.ToString(2);

    private sealed record Manifest(string? Version, string? DownloadUrl, string? Notes, DateTimeOffset? PublishedAt);
}
