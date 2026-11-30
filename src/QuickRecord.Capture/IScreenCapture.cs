namespace QuickRecord.Capture;

/// <summary>
/// 统一屏幕采集接口。
/// 两种实现：WGC（高质量，需硬件 D3D11）与 GDI BitBlt（兼容性回退，任何 Windows 可用）。
/// 帧数据统一为 BGRA32 字节数组，便于编码模块消费。
/// </summary>
public interface IScreenCapture : IDisposable
{
    /// <summary>采集实现名称（用于 UI 显示与日志）</summary>
    string ImplementationName { get; }

    /// <summary>帧尺寸（物理像素）</summary>
    int Width { get; }
    int Height { get; }

    /// <summary>累计帧数</summary>
    int TotalFrames { get; }

    /// <summary>当前帧率</summary>
    double FramesPerSecond { get; }

    /// <summary>新帧事件：BGRA32 像素 + QPC 时间戳</summary>
    event EventHandler<CapturedFrame>? FrameArrived;

    void Initialize(CaptureTarget target);
    void Start();
    void Stop();
}

/// <summary>统一采集帧：BGRA32 像素数据</summary>
public sealed class CapturedFrame
{
    public required byte[] Data { get; init; }
    public int Width { get; init; }
    public int Height { get; init; }
    public long SystemRelativeTime { get; init; }
    public int FrameNumber { get; init; }
}
