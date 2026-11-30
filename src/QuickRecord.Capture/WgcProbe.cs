using Windows.Graphics.Capture;

namespace QuickRecord.Capture;

/// <summary>
/// 编译探针：确认 Windows SDK WinRT 投影可用。
/// 仅用于 M0 阶段验证，验证通过后由真实采集实现替代。
/// </summary>
internal static class WgcProbe
{
    public static bool IsSupported() => GraphicsCaptureSession.IsSupported();
}
