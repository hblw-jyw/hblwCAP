using System.Runtime.InteropServices;
using Windows.Graphics.Capture;

namespace QuickRecord.Capture.Interop;

/// <summary>
/// 通过 COM interop 从 HWND / HMONITOR 创建 GraphicsCaptureItem。
/// WinRT 的 GraphicsCaptureItem 没有公开的 CreateFromHwnd 静态方法，
/// 需要使用 IGraphicsCaptureItemInterop 私有接口。
/// </summary>
internal static class CaptureItemInterop
{
    private static readonly Guid GraphicsCaptureItemIid =
        new("79C3F95B-31F7-4EC2-A464-632EF5D30760");

    [ComImport]
    [Guid("3628E81B-3CAC-4C60-B7F4-23CE0E0C3356")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IGraphicsCaptureItemInterop
    {
        IntPtr CreateForWindow(IntPtr window, in Guid iid);
        IntPtr CreateForMonitor(IntPtr monitor, in Guid iid);
    }

    private static IGraphicsCaptureItemInterop GetInterop()
    {
        // RoGetActivationFactory 要求 runtime class ID 为 HSTRING，
        // 不能直接用 StringBuilder/Unicode 字符串 marshalling。
        var hstring = CreateHstring("Windows.Graphics.Capture.GraphicsCaptureItem");
        try
        {
            var hr = RoGetActivationFactory(hstring, typeof(IGraphicsCaptureItemInterop).GUID, out var factory);
            if (hr < 0) Marshal.ThrowExceptionForHR(hr);
            try { return (IGraphicsCaptureItemInterop)Marshal.GetObjectForIUnknown(factory); }
            finally { Marshal.Release(factory); }
        }
        finally { DeleteHstring(hstring); }
    }

    [DllImport("api-ms-win-core-winrt-string-l1-1-0.dll", CharSet = CharSet.Unicode)]
    private static extern int WindowsCreateString(string sourceString, int length, out IntPtr hstring);

    [DllImport("api-ms-win-core-winrt-string-l1-1-0.dll")]
    private static extern void WindowsDeleteString(IntPtr hstring);

    private static IntPtr CreateHstring(string value)
    {
        var hr = WindowsCreateString(value, value.Length, out var hstring);
        if (hr < 0) Marshal.ThrowExceptionForHR(hr);
        return hstring;
    }

    private static void DeleteHstring(IntPtr hstring) => WindowsDeleteString(hstring);

    [DllImport("api-ms-win-core-winrt-l1-1-0.dll")]
    private static extern int RoGetActivationFactory(
        IntPtr activatableClassId,
        in Guid iid,
        out IntPtr factory);

    public static GraphicsCaptureItem? CreateForWindow(IntPtr hwnd)
    {
        try
        {
            var interop = GetInterop();
            var ptr = interop.CreateForWindow(hwnd, GraphicsCaptureItemIid);
            return FromAbi(ptr);
        }
        catch (Exception) { return null; }
    }

    public static GraphicsCaptureItem? CreateForMonitor(IntPtr hmon)
    {
        try
        {
            var interop = GetInterop();
            var ptr = interop.CreateForMonitor(hmon, GraphicsCaptureItemIid);
            return FromAbi(ptr);
        }
        catch (Exception) { return null; }
    }

    private static GraphicsCaptureItem? FromAbi(IntPtr ptr)
    {
        if (ptr == IntPtr.Zero) return null;
        try { return GraphicsCaptureItem.FromAbi(ptr); }
        finally { Marshal.Release(ptr); }
    }
}
