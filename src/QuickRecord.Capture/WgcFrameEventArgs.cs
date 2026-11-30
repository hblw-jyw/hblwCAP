using Windows.Graphics.DirectX.Direct3D11;

namespace QuickRecord.Capture;

/// <summary>
/// WGC 帧事件参数。
/// Surface 是 D3D11 表面，生命周期仅限本次回调，不得长期持有。
/// SystemRelativeTime 为 QPC 时钟（100ns 单位），用于音视频同步基准。
/// </summary>
public sealed class WgcFrameEventArgs : EventArgs
{
    public required IDirect3DSurface Surface { get; init; }
    public long SystemRelativeTime { get; init; }
    public int ContentWidth { get; init; }
    public int ContentHeight { get; init; }
    public int FrameNumber { get; init; }
}
