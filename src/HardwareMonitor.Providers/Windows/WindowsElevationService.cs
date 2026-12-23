using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.Versioning;
using System.Security.Principal;
using HardwareMonitor.Core.Abstractions;

namespace HardwareMonitor.Providers.Windows;

[SupportedOSPlatform("windows")]
public sealed class WindowsElevationService : IElevationService
{
    private const int ErrorCancelled = 1223;
    private readonly Lazy<bool> _isElevated = new(CheckElevated);

    public bool IsElevated => _isElevated.Value;

    public Task<bool> TryRestartElevatedAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (IsElevated)
        {
            return Task.FromResult(false);
        }

        var executable = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(executable))
        {
            throw new InvalidOperationException("The application executable path could not be resolved.");
        }

        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = executable,
                UseShellExecute = true,
                Verb = "runas",
            };

            var process = Process.Start(startInfo);
            return Task.FromResult(process is not null);
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == ErrorCancelled)
        {
            return Task.FromResult(false);
        }
    }

    private static bool CheckElevated()
    {
        using var identity = WindowsIdentity.GetCurrent();
        var principal = new WindowsPrincipal(identity);
        return principal.IsInRole(WindowsBuiltInRole.Administrator);
    }
}
