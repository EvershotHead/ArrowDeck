using System.Runtime.InteropServices;

namespace Glyph.Win32.Windowing;

public static class MonitorHelper
{
    // MONITORINFO structure
    [StructLayout(LayoutKind.Sequential)]
    public struct MonitorInfo
    {
        public uint cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;

        public int Width => Right - Left;
        public int Height => Bottom - Top;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct POINT
    {
        public int X;
        public int Y;
    }

    private const uint MONITOR_DEFAULTTOPRIMARY = 1;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr MonitorFromPoint(POINT pt, uint dwFlags);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetCursorPos(out POINT lpPoint);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MonitorInfo lpmi);

    /// <summary>
    /// Gets the monitor handle that contains the specified window.
    /// Falls back to primary monitor if window is invalid or not found.
    /// </summary>
    public static IntPtr GetMonitorForWindow(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero)
        {
            return GetPrimaryMonitor();
        }

        var hMonitor = MonitorFromWindow(hwnd, MONITOR_DEFAULTTOPRIMARY);
        return hMonitor != IntPtr.Zero ? hMonitor : GetPrimaryMonitor();
    }

    /// <summary>
    /// Gets the monitor handle that contains the current cursor position.
    /// Falls back to primary monitor if cursor position cannot be determined.
    /// </summary>
    public static IntPtr GetMonitorForCursor()
    {
        try
        {
            if (GetCursorPos(out var pt))
            {
                var hMonitor = MonitorFromPoint(pt, MONITOR_DEFAULTTOPRIMARY);
                return hMonitor != IntPtr.Zero ? hMonitor : GetPrimaryMonitor();
            }
        }
        catch
        {
        }

        return GetPrimaryMonitor();
    }

    /// <summary>
    /// Gets the primary monitor handle.
    /// </summary>
    public static IntPtr GetPrimaryMonitor()
    {
        // Get the monitor for a point on the primary screen (0,0)
        return MonitorFromWindow(IntPtr.Zero, MONITOR_DEFAULTTOPRIMARY);
    }

    /// <summary>
    /// Gets the work area (usable screen space, excluding taskbars) for the specified monitor.
    /// Returns null if monitor info cannot be retrieved.
    /// </summary>
    public static RECT? GetMonitorWorkArea(IntPtr hMonitor)
    {
        if (hMonitor == IntPtr.Zero)
        {
            return null;
        }

        var info = new MonitorInfo { cbSize = (uint)Marshal.SizeOf<MonitorInfo>() };
        if (GetMonitorInfo(hMonitor, ref info))
        {
            return info.rcWork;
        }

        return null;
    }

    /// <summary>
    /// Gets the full bounds (including taskbars) for the specified monitor.
    /// Returns null if monitor info cannot be retrieved.
    /// </summary>
    public static RECT? GetMonitorBounds(IntPtr hMonitor)
    {
        if (hMonitor == IntPtr.Zero)
        {
            return null;
        }

        var info = new MonitorInfo { cbSize = (uint)Marshal.SizeOf<MonitorInfo>() };
        if (GetMonitorInfo(hMonitor, ref info))
        {
            return info.rcMonitor;
        }

        return null;
    }

    public sealed record MonitorDescriptor(
        int Index,
        IntPtr Handle,
        string DeviceName,
        bool IsPrimary,
        RECT Bounds,
        RECT WorkArea);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MonitorInfoEx
    {
        public uint cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string szDevice;
    }

    private delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdcMonitor, IntPtr lprcMonitor, IntPtr dwData);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr lprcClip, MonitorEnumProc lpfnEnum, IntPtr dwData);

    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfoUnicode(IntPtr hMonitor, ref MonitorInfoEx lpmi);

    private const uint MONITORINFOF_PRIMARY_FLAG = 1;

    /// <summary>
    /// Enumerates all connected monitors in physical pixels. Index 0 is always the primary monitor;
    /// remaining monitors are ordered deterministically by (Left, Top) so settings indices are stable.
    /// </summary>
    public static IReadOnlyList<MonitorDescriptor> GetAllMonitors()
    {
        var raw = new List<(IntPtr Handle, string DeviceName, bool IsPrimary, RECT Bounds, RECT WorkArea)>();
        try
        {
            MonitorEnumProc proc = (IntPtr hMonitor, IntPtr hdc, IntPtr lprc, IntPtr data) =>
            {
                try
                {
                    var info = new MonitorInfoEx { cbSize = (uint)Marshal.SizeOf<MonitorInfoEx>(), szDevice = string.Empty };
                    if (GetMonitorInfoUnicode(hMonitor, ref info))
                    {
                        raw.Add((hMonitor, info.szDevice ?? string.Empty, (info.dwFlags & MONITORINFOF_PRIMARY_FLAG) != 0, info.rcMonitor, info.rcWork));
                    }
                }
                catch { }
                return true;
            };

            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, proc, IntPtr.Zero);
            GC.KeepAlive(proc);
        }
        catch
        {
            // Fallback below if enumeration fails.
        }

        if (raw.Count == 0)
        {
            var hPrimary = GetPrimaryMonitor();
            var work = GetMonitorWorkArea(hPrimary) ?? new RECT { Left = 0, Top = 0, Right = 1920, Bottom = 1040 };
            var bounds = GetMonitorBounds(hPrimary) ?? new RECT { Left = 0, Top = 0, Right = 1920, Bottom = 1080 };
            raw.Add((hPrimary, "\\\\.\\DISPLAY1", true, bounds, work));
        }

        var ordered = raw
            .OrderByDescending(m => m.IsPrimary)
            .ThenBy(m => m.Bounds.Left)
            .ThenBy(m => m.Bounds.Top)
            .ToList();

        var result = new List<MonitorDescriptor>(ordered.Count);
        for (int i = 0; i < ordered.Count; i++)
        {
            var m = ordered[i];
            result.Add(new MonitorDescriptor(i, m.Handle, m.DeviceName, m.IsPrimary, m.Bounds, m.WorkArea));
        }
        return result;
    }
}
