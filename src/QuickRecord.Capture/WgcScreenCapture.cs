using System.Diagnostics;
using System.Runtime.InteropServices;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;
using QuickRecord.Capture.Interop;

namespace QuickRecord.Capture;

/// <summary>
/// 基于 Windows Graphics Capture 的真实屏幕/窗口采集器。
/// 实现 M0 验证：WGC + D3D11 帧采集、帧时间戳、帧率统计。
/// 帧数据保留为 D3D11 表面引用（GPU 零拷贝），不做 CPU 回读——
/// CPU 回读与编码留给 Encoder 模块，避免不必要的性能损耗。
/// </summary>
public sealed class WgcScreenCapture : IDisposable
{
    private IDirect3DDevice? _device;
    private Direct3D11CaptureFramePool? _framePool;
    private GraphicsCaptureSession? _session;
    private GraphicsCaptureItem? _item;
    private IntPtr _nativeDevice;
    private bool _disposed;

    private readonly Stopwatch _stopwatch = new();
    private int _frameCount;
    private long _lastFpsTick;
    private double _currentFps;

    /// <summary>捕获目标尺寸（物理像素）</summary>
    public int Width { get; private set; }
    public int Height { get; private set; }

    /// <summary>当前帧率（每秒更新）</summary>
    public double FramesPerSecond => _currentFps;

    /// <summary>累计采集帧数</summary>
    public int TotalFrames => _frameCount;

    /// <summary>新帧到达：参数为 D3D11 表面与 QPC 时间戳</summary>
    public event EventHandler<WgcFrameEventArgs>? FrameArrived;

    /// <summary>捕获目标关闭（窗口关闭/显示器断开）</summary>
    public event EventHandler<string>? CaptureItemClosed;

    public static bool IsSupported() => GraphicsCaptureSession.IsSupported();

    /// <summary>
    /// 初始化采集器并绑定目标。
    /// </summary>
    public void Initialize(CaptureTarget target)
    {
        if (!GraphicsCaptureSession.IsSupported())
            throw new PlatformNotSupportedException("当前系统不支持 Windows Graphics Capture（需要 Win10 1809+）");

        _item = target.Kind == CaptureTargetKind.Window
            ? CaptureItemInterop.CreateForWindow(target.Handle)
            : CaptureItemInterop.CreateForMonitor(target.Handle);

        if (_item is null)
            throw new InvalidOperationException($"无法为捕获目标创建 GraphicsCaptureItem: {target.Name}");

        _nativeDevice = Direct3D11Helper.CreateNativeDevice(out _);
        _device = Direct3D11Helper.CreateWinRtDevice(_nativeDevice);

        Width = _item.Size.Width;
        Height = _item.Size.Height;

        // 有界缓冲池：2 个缓冲，BGRA8 格式（WGC 标准）
        _framePool = Direct3D11CaptureFramePool.Create(
            _device,
            DirectXPixelFormat.B8G8R8A8UIntNormalized,
            2,
            _item.Size);

        _framePool.FrameArrived += OnFrameArrived;
        _session = _framePool.CreateCaptureSession(_item);

        // 关闭捕获光标由 WGC 自行处理；黄色边框在 19041 投影中无对应属性，
        // 需通过 IGraphicsCaptureSession3.IsBorderRequired 设置（M4 阶段处理）。
        try { _session.IsCursorCaptureEnabled = true; } catch { /* 旧系统可忽略 */ }

        _item.Closed += OnItemClosed;
    }

    public void Start()
    {
        if (_session is null) throw new InvalidOperationException("请先调用 Initialize");
        _frameCount = 0;
        _stopwatch.Restart();
        _lastFpsTick = 0;
        _session.StartCapture();
    }

    public void Stop()
    {
        // 19041 投影中 GraphicsCaptureSession 无 StopCapture，Dispose 即停止
        _session?.Dispose();
        _session = null;
        _stopwatch.Stop();
    }

    private void OnFrameArrived(Direct3D11CaptureFramePool sender, object args)
    {
        using var frame = sender.TryGetNextFrame();
        if (frame is null) return;

        // 尺寸变化时重建帧池（显示器分辨率调整/窗口缩放）
        if (frame.ContentSize.Width != Width || frame.ContentSize.Height != Height)
        {
            Width = frame.ContentSize.Width;
            Height = frame.ContentSize.Height;
            sender.Recreate(_device!, DirectXPixelFormat.B8G8R8A8UIntNormalized, 2, frame.ContentSize);
        }

        _frameCount++;
        var elapsed = _stopwatch.ElapsedMilliseconds;
        if (elapsed - _lastFpsTick >= 1000)
        {
            var delta = elapsed - _lastFpsTick;
            _currentFps = delta > 0 ? _frameCount * 1000.0 / delta : 0;
            // 用累计帧数与时间重新计算平均帧率，避免首秒跳变
            _currentFps = _stopwatch.Elapsed.TotalSeconds > 0
                ? _frameCount / _stopwatch.Elapsed.TotalSeconds
                : 0;
            _lastFpsTick = elapsed;
        }

        FrameArrived?.Invoke(this, new WgcFrameEventArgs
        {
            Surface = frame.Surface,
            SystemRelativeTime = frame.SystemRelativeTime.Ticks,
            ContentWidth = Width,
            ContentHeight = Height,
            FrameNumber = _frameCount
        });
    }

    private void OnItemClosed(GraphicsCaptureItem sender, object args) =>
        CaptureItemClosed?.Invoke(this, sender.DisplayName);

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_item is not null) _item.Closed -= OnItemClosed;
        if (_framePool is not null) _framePool.FrameArrived -= OnFrameArrived;
        _session?.Dispose();
        _framePool?.Dispose();
        _device?.Dispose();
        if (_nativeDevice != IntPtr.Zero) Marshal.Release(_nativeDevice);
    }
}
