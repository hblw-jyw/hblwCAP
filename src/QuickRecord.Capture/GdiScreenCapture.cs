using System.Diagnostics;
using System.Runtime.InteropServices;

namespace QuickRecord.Capture;

/// <summary>
/// 基于 GDI BitBlt 的兼容性采集器。
/// 优点：任何 Windows 电脑可用，不依赖 GPU，远程桌面/虚拟机也能工作。
/// 缺点：CPU 开销高于 WGC，高帧率高分辨率下性能有限，无法采集受保护内容。
/// 作为"核心录屏"的保底实现，确保普通电脑一定能录屏。
/// </summary>
public sealed class GdiScreenCapture : IScreenCapture
{
    private Timer? _timer;
    private readonly Stopwatch _stopwatch = new();
    private int _frameCount;
    private long _lastFpsTick;
    private double _fps;
    private int _width;
    private int _height;
    private IntPtr _sourceDc;
    private IntPtr _memoryDc;
    private IntPtr _bitmap;
    private IntPtr _bitmapBits;
    private bool _disposed;
    private bool _ownsSourceDc;
    private IntPtr _sourceHwnd;
    private int _srcX, _srcY; // 区域裁剪偏移

    public string ImplementationName => "GDI 兼容采集";
    public int Width => _width;
    public int Height => _height;
    public int TotalFrames => _frameCount;
    public double FramesPerSecond => _fps;
    public event EventHandler<CapturedFrame>? FrameArrived;

    private const int SRCCOPY = 0x00CC0020;
    private const int DIB_RGB_COLORS = 0;
    private const int BI_RGB = 0;

    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPINFOHEADER
    {
        public uint biSize;
        public int biWidth;
        public int biHeight;
        public ushort biPlanes;
        public ushort biBitCount;
        public uint biCompression;
        public uint biSizeImage;
        public int biXPelsPerMeter;
        public int biYPelsPerMeter;
        public uint biClrUsed;
        public uint biClrImportant;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPINFO
    {
        public BITMAPINFOHEADER bmiHeader;
        // 32 位色不需要调色板，但结构预留 1 项以满足某些驱动要求
        public uint bmiColors;
    }

    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDc);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr hDc);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleBitmap(IntPtr hDc, int w, int h);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr hDc, IntPtr obj);
    [DllImport("gdi32.dll")] private static extern bool BitBlt(IntPtr dst, int x, int y, int w, int h, IntPtr src, int sx, int sy, int op);
    [DllImport("gdi32.dll")] private static extern int GetDIBits(IntPtr hDc, IntPtr hBmp, int start, int count, IntPtr bits, ref BITMAPINFO info, int usage);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr hDc);
    [DllImport("kernel32.dll")] private static extern long GetTickCount64();

    public void Initialize(CaptureTarget target)
    {
        _width = target.Width;
        _height = target.Height;

        // 显示器/区域用屏幕 DC，窗口用窗口 DC
        var hwnd = target.Kind == CaptureTargetKind.Window ? target.Handle : IntPtr.Zero;
        _sourceHwnd = hwnd;
        _sourceDc = GetDC(hwnd);
        if (_sourceDc == IntPtr.Zero) throw new InvalidOperationException("无法获取设备上下文");
        _ownsSourceDc = true;

        // 区域模式：从屏幕 DC 的指定坐标裁剪
        if (target.Kind == CaptureTargetKind.Region)
        {
            _srcX = target.Left;
            _srcY = target.Top;
        }
        else { _srcX = 0; _srcY = 0; }

        _memoryDc = CreateCompatibleDC(_sourceDc);
        _bitmap = CreateCompatibleBitmap(_sourceDc, _width, _height);
        if (_bitmap == IntPtr.Zero) throw new InvalidOperationException("无法创建兼容位图");
        SelectObject(_memoryDc, _bitmap);

        _bitmapBits = Marshal.AllocHGlobal(_width * _height * 4);
    }

    public void Start()
    {
        _frameCount = 0;
        _stopwatch.Restart();
        _lastFpsTick = 0;
        // 30 FPS 采集间隔；Timer 精度足够，M1 阶段先验证链路
        _timer = new Timer(_ => CaptureFrame(), null, 0, 33);
    }

    public void Stop()
    {
        _timer?.Dispose();
        _timer = null;
        _stopwatch.Stop();
    }

    private void CaptureFrame()
    {
        if (_disposed || _memoryDc == IntPtr.Zero) return;

        try
        {
            // 将屏幕内容拷贝到内存位图（区域模式按偏移裁剪）
            if (!BitBlt(_memoryDc, 0, 0, _width, _height, _sourceDc, _srcX, _srcY, SRCCOPY)) return;

            var info = new BITMAPINFO();
            info.bmiHeader.biSize = (uint)Marshal.SizeOf<BITMAPINFOHEADER>();
            info.bmiHeader.biWidth = _width;
            info.bmiHeader.biHeight = -_height; // 负数表示自顶向下，便于按行读取
            info.bmiHeader.biPlanes = 1;
            info.bmiHeader.biBitCount = 32;
            info.bmiHeader.biCompression = BI_RGB;

            if (GetDIBits(_memoryDc, _bitmap, 0, _height, _bitmapBits, ref info, DIB_RGB_COLORS) == 0) return;

            var bytes = new byte[_width * _height * 4];
            Marshal.Copy(_bitmapBits, bytes, 0, bytes.Length);

            _frameCount++;
            var elapsed = _stopwatch.ElapsedMilliseconds;
            if (elapsed - _lastFpsTick >= 1000)
            {
                _fps = _stopwatch.Elapsed.TotalSeconds > 0 ? _frameCount / _stopwatch.Elapsed.TotalSeconds : 0;
                _lastFpsTick = elapsed;
            }

            FrameArrived?.Invoke(this, new CapturedFrame
            {
                Data = bytes,
                Width = _width,
                Height = _height,
                SystemRelativeTime = GetTickCount64() * 10000,
                FrameNumber = _frameCount
            });
        }
        catch (ObjectDisposedException) { /* 停止时正常 */ }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Stop();
        if (_bitmapBits != IntPtr.Zero) Marshal.FreeHGlobal(_bitmapBits);
        if (_bitmap != IntPtr.Zero) DeleteObject(_bitmap);
        if (_memoryDc != IntPtr.Zero) DeleteDC(_memoryDc);
        if (_sourceDc != IntPtr.Zero && _ownsSourceDc) ReleaseDC(_sourceHwnd, _sourceDc);
    }
}
