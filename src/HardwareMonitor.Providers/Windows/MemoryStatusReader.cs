using System.ComponentModel;
using System.Runtime.InteropServices;

namespace HardwareMonitor.Providers.Windows;

/// <summary>
/// Reads physical/commit memory status through the documented Windows API.
/// No elevation is required.
/// </summary>
internal static class MemoryStatusReader
{
    public static MemoryStatusSnapshot Read()
    {
        var status = new MemoryStatusEx
        {
            Length = (uint)Marshal.SizeOf<MemoryStatusEx>(),
        };

        if (!GlobalMemoryStatusEx(ref status))
        {
            throw new Win32Exception(
                Marshal.GetLastWin32Error(),
                "GlobalMemoryStatusEx failed.");
        }

        if (status.TotalPhys == 0)
        {
            throw new InvalidOperationException("The system reported zero physical memory.");
        }

        return new MemoryStatusSnapshot(
            status.TotalPhys,
            status.AvailPhys,
            status.TotalPageFile,
            status.AvailPageFile,
            status.MemoryLoad);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatusEx
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhys;
        public ulong AvailPhys;
        public ulong TotalPageFile;
        public ulong AvailPageFile;
        public ulong TotalVirtual;
        public ulong AvailVirtual;
        public ulong AvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx buffer);
}
