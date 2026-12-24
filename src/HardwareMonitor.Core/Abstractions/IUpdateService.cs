namespace HardwareMonitor.Core.Abstractions;

public enum UpdateCheckStatus
{
    UpToDate = 0,
    UpdateAvailable,
    NotConfigured,
    Failed,
}

public sealed record UpdateInfo(
    Version Version,
    string VersionText,
    string DownloadUrl,
    string? Notes,
    DateTimeOffset? PublishedAt);

public sealed record UpdateCheckResult(
    UpdateCheckStatus Status,
    UpdateInfo? Update,
    string Message);

public interface IUpdateService
{
    string CurrentVersion { get; }

    Task<UpdateCheckResult> CheckAsync(CancellationToken cancellationToken = default);
}
