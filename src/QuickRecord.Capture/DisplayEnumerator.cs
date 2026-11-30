using System.Runtime.InteropServices;
using System.Text;

namespace QuickRecord.Capture;

/// <summary>
/// 枚举显示器与顶层窗口，供采集目标选择使用。
/// 使用物理像素，正确处理多显示器负坐标。
/// </summary>
public static class DisplayEnumerator
{
    private delegate bool EnumMonitorProc(IntPtr hmon, IntPtr hdc, ref RECT rect, IntPtr data);
    private delegate bool EnumWindowProc(IntPtr hwnd, IntPtr lparam);

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MONITORINFOEX
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public int dwFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string szDevice;
    }

    [DllImport("user32.dll")] private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, EnumMonitorProc proc, IntPtr data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool GetMonitorInfo(IntPtr hmon, ref MONITORINFOEX info);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowProc proc, IntPtr lparam);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern int GetWindowTextLength(IntPtr hwnd);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr hwnd, StringBuilder text, int count);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);

    private const int MONITORINFOF_PRIMARY = 0x1;
    private const uint GA_ROOT = 2;

    public static IReadOnlyList<CaptureTarget> EnumerateMonitors()
    {
        var result = new List<CaptureTarget>();
        EnumMonitorProc proc = (IntPtr hmon, IntPtr hdc, ref RECT rect, IntPtr data) =>
        {
            var info = new MONITORINFOEX { cbSize = Marshal.SizeOf<MONITORINFOEX>() };
            if (GetMonitorInfo(hmon, ref info))
            {
                result.Add(new CaptureTarget
                {
                    Kind = CaptureTargetKind.Monitor,
                    Name = info.szDevice,
                    Handle = hmon,
                    Width = info.rcMonitor.Right - info.rcMonitor.Left,
                    Height = info.rcMonitor.Bottom - info.rcMonitor.Top,
                    Left = info.rcMonitor.Left,
                    Top = info.rcMonitor.Top,
                    IsPrimary = (info.dwFlags & MONITORINFOF_PRIMARY) != 0
                });
            }
            return true;
        };
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, proc, IntPtr.Zero);
        return result;
    }

    public static IReadOnlyList<CaptureTarget> EnumerateWindows()
    {
        var result = new List<CaptureTarget>();
        EnumWindowProc proc = (hwnd, _) =>
        {
            if (!IsWindowVisible(hwnd) || IsIconic(hwnd)) return true;
            if (GetAncestor(hwnd, GA_ROOT) != hwnd) return true;

            var len = GetWindowTextLength(hwnd);
            if (len == 0) return true;

            var sb = new StringBuilder(len + 1);
            GetWindowText(hwnd, sb, sb.Capacity);
            var title = sb.ToString();
            if (string.IsNullOrWhiteSpace(title)) return true;

            GetWindowThreadProcessId(hwnd, out var pid);
            if (pid == 0) return true;

            // 用窗口矩形做尺寸记录（WGC 实际尺寸由 Item.Size 决定）
            GetWindowRect(hwnd, out var rect);
            result.Add(new CaptureTarget
            {
                Kind = CaptureTargetKind.Window,
                Name = title,
                Handle = hwnd,
                Width = rect.Right - rect.Left,
                Height = rect.Bottom - rect.Top,
                Left = rect.Left,
                Top = rect.Top
            });
            return true;
        };
        EnumWindows(proc, IntPtr.Zero);
        return result;
    }

    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);
}
