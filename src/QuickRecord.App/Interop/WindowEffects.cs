using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace QuickRecord.App.Interop;

/// <summary>
/// Windows DWM 窗口效果：为 WPF 窗口启用系统级 Acrylic 毛玻璃。
/// Windows 11 上效果最佳；Windows 10 1903+ 部分支持（会退化为近似效果）。
/// 不支持的系统自动回退到纯色背景，不影响功能。
/// </summary>
public static class WindowEffects
{
    [StructLayout(LayoutKind.Sequential)]
    private struct ACCENT_POLICY
    {
        public int AccentState;
        public int AccentFlags;
        public int GradientColor;
        public int AnimationId;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WINDOWCOMPOSITIONATTRIBDATA
    {
        public int Attribute;
        public IntPtr Data;
        public int SizeOfData;
    }

    private const int WCA_ACCENT_POLICY = 19;
    private const int ACCENT_ENABLE_ACRYLICBLURBEHIND = 4;
    private const int ACCENT_ENABLE_HOSTBACKDROP = 6;

    [DllImport("user32.dll")]
    private static extern int SetWindowCompositionAttribute(IntPtr hwnd, ref WINDOWCOMPOSITIONATTRIBDATA data);

    /// <summary>
    /// 为窗口启用 Acrylic 毛玻璃。tintColor 为 ARGB 着色（A 控制不透明度）。
    /// </summary>
    public static bool EnableAcrylic(Window window, uint tintColor)
    {
        try
        {
            var hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero) return false;

            var policy = new ACCENT_POLICY
            {
                AccentState = ACCENT_ENABLE_ACRYLICBLURBEHIND,
                AccentFlags = 2,
                GradientColor = unchecked((int)tintColor),
                AnimationId = 0
            };

            var data = new WINDOWCOMPOSITIONATTRIBDATA
            {
                Attribute = WCA_ACCENT_POLICY,
                Data = Marshal.AllocHGlobal(Marshal.SizeOf(policy)),
                SizeOfData = Marshal.SizeOf(policy)
            };
            try
            {
                Marshal.StructureToPtr(policy, data.Data, false);
                return SetWindowCompositionAttribute(hwnd, ref data) != 0;
            }
            finally { Marshal.FreeHGlobal(data.Data); }
        }
        catch { return false; }
    }
}
