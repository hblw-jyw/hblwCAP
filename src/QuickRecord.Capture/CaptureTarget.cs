namespace QuickRecord.Capture;

/// <summary>捕获目标类型</summary>
public enum CaptureTargetKind { Monitor, Window, Region }

/// <summary>
/// 可捕获目标：显示器或窗口。
/// 坐标均为物理像素，处理多显示器负坐标。
/// </summary>
public sealed class CaptureTarget
{
    public required string Name { get; init; }
    public CaptureTargetKind Kind { get; init; }
    public IntPtr Handle { get; init; }
    public int Width { get; init; }
    public int Height { get; init; }
    public int Left { get; init; }
    public int Top { get; init; }
    public bool IsPrimary { get; init; }

    public override string ToString() =>
        $"{Name} ({Width}x{Height})";
}
