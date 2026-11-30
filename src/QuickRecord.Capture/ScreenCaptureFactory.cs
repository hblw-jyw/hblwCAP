using QuickRecord.Capture.Interop;

namespace QuickRecord.Capture;

/// <summary>
/// 采集器工厂：根据本机能力选择实现。
/// 默认使用 GDI 兼容采集（任何 Windows 电脑都能用，远程桌面也可）；
/// WGC 硬件采集作为高质量扩展，需硬件 D3D11 支持，当前版本尚未接入编码链路。
/// </summary>
public static class ScreenCaptureFactory
{
    /// <summary>创建当前环境下最合适的采集器</summary>
    public static IScreenCapture Create()
    {
        // GDI 是保底实现：不依赖 GPU、不依赖远程桌面会话类型、不需要额外组件。
        // 未来 M4 完成 WGC 编码链路后可在此切换为 WGC 优先。
        return new GdiScreenCapture();
    }

    /// <summary>当前推荐的采集实现名称（用于 UI 显示）</summary>
    public static string RecommendedImplementation => "GDI 兼容采集（适用于所有 Windows 电脑）";
}
