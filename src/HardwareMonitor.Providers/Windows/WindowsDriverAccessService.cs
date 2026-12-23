using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using HardwareMonitor.Core.Abstractions;

namespace HardwareMonitor.Providers.Windows;

[SupportedOSPlatform("windows")]
public sealed class WindowsDriverAccessService : IDriverAccessService
{
    private readonly Func<(bool IsInstalled, string? Version)> _probe;
    private readonly Func<bool> _accessProbe;

    public WindowsDriverAccessService(
        Func<(bool IsInstalled, string? Version)>? probe = null,
        Func<bool>? accessProbe = null)
    {
        _probe = probe ?? FallbackProbe;
        _accessProbe = accessProbe ?? ProbePawnIoDeviceAccess;
        Refresh();
    }

    public bool IsPawnIoInstalled { get; private set; }

    public bool IsPawnIoAccessible { get; private set; }

    public string? PawnIoVersion { get; private set; }

    public void Refresh()
    {
        try
        {
            (IsPawnIoInstalled, PawnIoVersion) = _probe();
            IsPawnIoAccessible = IsPawnIoInstalled && SafeAccessProbe();
        }
        catch
        {
            IsPawnIoInstalled = false;
            IsPawnIoAccessible = false;
            PawnIoVersion = null;
        }
    }

    private bool SafeAccessProbe()
    {
        try
        {
            return _accessProbe();
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Read-only device probe: PawnIO's CPU MSR interface is ACL-restricted to
    /// administrators, so a standard-user process receives ERROR_ACCESS_DENIED.
    /// </summary>
    public static bool ProbePawnIoDeviceAccess()
    {
        if (!OperatingSystem.IsWindows())
        {
            return false;
        }

        var handle = CreateFileW(
            @"\\.\PawnIO",
            0x80000000,
            0x00000001 | 0x00000002,
            IntPtr.Zero,
            3,
            0,
            IntPtr.Zero);
        if (handle == new IntPtr(-1))
        {
            return false;
        }

        CloseHandle(handle);
        return true;
    }

    private static (bool IsInstalled, string? Version) FallbackProbe()
    {
        var driverPath = Path.Combine(Environment.SystemDirectory, "drivers", "PawnIO.sys");
        return File.Exists(driverPath) ? (true, null) : (false, null);
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateFileW(
        string lpFileName,
        uint dwDesiredAccess,
        uint dwShareMode,
        IntPtr lpSecurityAttributes,
        uint dwCreationDisposition,
        uint dwFlagsAndAttributes,
        IntPtr hTemplateFile);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr hObject);
}
