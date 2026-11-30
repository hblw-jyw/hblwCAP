using System.Diagnostics;
using System.Runtime.InteropServices;
using QuickRecord.Capture.Interop;

namespace QuickRecord.Capture;

/// <summary>功能支持状态</summary>
public enum CapabilityState
{
    /// <summary>当前设备支持，可正常使用</summary>
    Supported,
    /// <summary>部分支持或需要软件回退，功能可用但质量/性能有折扣</summary>
    Limited,
    /// <summary>当前设备不支持，功能应灰掉</summary>
    Unsupported
}

/// <summary>单项能力探测结果</summary>
public sealed class CapabilityResult
{
    public required string Key { get; init; }
    public required string DisplayName { get; init; }
    public CapabilityState State { get; init; }
    public required string Detail { get; init; }

    /// <summary>是否为扩展能力（高硬件要求，非 V1.0 核心）</summary>
    public bool IsExtension { get; init; }

    public bool Enabled => State != CapabilityState.Unsupported;
}

/// <summary>
/// 设备能力探测：识别安装 QuickRecord 的电脑支持哪些功能。
/// 核心原则：普通 Windows 电脑必须能用核心录屏；高硬件要求的功能是可选扩展，
/// 不支持时在 UI 上灰掉并说明原因，绝不让用户点了没反应。
/// </summary>
public static class CapabilityDetector
{
    /// <summary>执行全部能力探测（同步，耗时约 100ms）</summary>
    public static IReadOnlyList<CapabilityResult> DetectAll()
    {
        return new[]
        {
            DetectGdiCapture(),
            DetectWgcApi(),
            DetectD3D11Hardware(),
            DetectD3D11Software(),
            DetectDisplayCapture(),
            DetectSystemAudio(),
            DetectMicrophone(),
            DetectFfmpeg(),
            DetectHardwareEncoder()
        };
    }

    /// <summary>
    /// GDI 兼容采集：核心录屏的保底实现，任何 Windows 电脑都可用。
    /// 这是保证"普通电脑也能录屏"的关键能力。
    /// </summary>
    private static CapabilityResult DetectGdiCapture()
    {
        return new CapabilityResult
        {
            Key = "gdi",
            DisplayName = "基础屏幕采集（GDI）",
            State = CapabilityState.Supported,
            Detail = "可用 · 不依赖 GPU，适用于所有 Windows 电脑与远程桌面",
            IsExtension = false
        };
    }

    /// <summary>WGC API 是否存在（Win10 1809+）</summary>
    private static CapabilityResult DetectWgcApi()
    {
        var ok = WgcScreenCapture.IsSupported();
        return new CapabilityResult
        {
            Key = "wgc",
            DisplayName = "Windows Graphics Capture",
            State = ok ? CapabilityState.Supported : CapabilityState.Unsupported,
            Detail = ok ? "系统提供现代采集接口" : "系统版本过低，需 Windows 10 1809 或更高",
            IsExtension = false
        };
    }

    /// <summary>硬件 D3D11 设备：WGC 高质量采集依赖此能力</summary>
    private static CapabilityResult DetectD3D11Hardware()
    {
        var (ok, detail) = Direct3D11Helper.ProbeHardwareDevice();
        return new CapabilityResult
        {
            Key = "d3d11-hw",
            DisplayName = "硬件加速采集（WGC）",
            State = ok ? CapabilityState.Supported : CapabilityState.Unsupported,
            Detail = ok
                ? $"{detail}；可使用高质量 WGC 采集"
                : $"{detail}；已自动回退到 GDI 兼容采集，录屏仍可用",
            IsExtension = true
        };
    }

    /// <summary>软件 WARP 设备：基础图形能力，可作为诊断信息</summary>
    private static CapabilityResult DetectD3D11Software()
    {
        var (ok, detail) = Direct3D11Helper.ProbeSoftwareDevice();
        return new CapabilityResult
        {
            Key = "d3d11-sw",
            DisplayName = "软件渲染（WARP）",
            State = ok ? CapabilityState.Supported : CapabilityState.Unsupported,
            Detail = ok ? detail : "缺少 DXGI 软件组件，部分回退路径不可用",
            IsExtension = true
        };
    }

    /// <summary>显示器/窗口枚举：录制范围选择依赖此能力</summary>
    private static CapabilityResult DetectDisplayCapture()
    {
        try
        {
            var monitors = DisplayEnumerator.EnumerateMonitors();
            var windows = DisplayEnumerator.EnumerateWindows();
            return new CapabilityResult
            {
                Key = "display",
                DisplayName = "录制范围选择",
                State = CapabilityState.Supported,
                Detail = $"检测到 {monitors.Count} 台显示器、{windows.Count} 个窗口",
                IsExtension = false
            };
        }
        catch (Exception ex)
        {
            return new CapabilityResult
            {
                Key = "display",
                DisplayName = "录制范围选择",
                State = CapabilityState.Unsupported,
                Detail = $"显示器枚举失败：{ex.Message}",
                IsExtension = false
            };
        }
    }

    /// <summary>系统声音采集：WASAPI Loopback 设备枚举</summary>
    private static CapabilityResult DetectSystemAudio()
    {
        var (count, detail) = AudioDeviceProbe.EnumerateOutputDevices();
        return new CapabilityResult
        {
            Key = "audio-system",
            DisplayName = "系统声音录制",
            State = count > 0 ? CapabilityState.Supported : CapabilityState.Unsupported,
            Detail = count > 0 ? $"检测到 {count} 个输出设备" : detail,
            IsExtension = false
        };
    }

    /// <summary>麦克风采集：WASAPI Capture 设备枚举</summary>
    private static CapabilityResult DetectMicrophone()
    {
        var (count, detail) = AudioDeviceProbe.EnumerateInputDevices();
        return new CapabilityResult
        {
            Key = "audio-mic",
            DisplayName = "麦克风录制",
            State = count > 0 ? CapabilityState.Supported : CapabilityState.Unsupported,
            Detail = count > 0 ? $"检测到 {count} 个输入设备" : detail,
            IsExtension = false
        };
    }

    /// <summary>FFmpeg：随 Portable 包分发，缺失时编码功能不可用</summary>
    private static CapabilityResult DetectFfmpeg()
    {
        try
        {
            var found = FindExecutable("ffmpeg.exe");
            return new CapabilityResult
            {
                Key = "ffmpeg",
                DisplayName = "视频编码（FFmpeg）",
                State = found is null ? CapabilityState.Unsupported : CapabilityState.Supported,
                Detail = found is null
                    ? "未找到随包 ffmpeg.exe；将使用内置 MJPEG AVI 回退编码（仍可录屏）"
                    : $"已找到随包 FFmpeg：{Path.GetFileName(found)} · H.264 MP4 可用",
                IsExtension = false
            };
        }
        catch (Exception ex)
        {
            return new CapabilityResult
            {
                Key = "ffmpeg",
                DisplayName = "视频编码（FFmpeg）",
                State = CapabilityState.Unsupported,
                Detail = $"检测失败：{ex.Message}",
                IsExtension = false
            };
        }
    }

    /// <summary>硬件编码器：扩展能力，不支持时用软件编码</summary>
    private static CapabilityResult DetectHardwareEncoder()
    {
        // M0 阶段尚未实现编码器探测，标记为"有限"：默认走软件编码，硬件编码作为扩展。
        return new CapabilityResult
        {
            Key = "hw-encoder",
            DisplayName = "硬件编码器（QSV/NVENC/AMF）",
            State = CapabilityState.Limited,
            Detail = "硬件编码为扩展能力，默认使用软件编码；M0 验证后开放自动选择",
            IsExtension = true
        };
    }

    private static string? FindExecutable(string name)
    {
        var appDir = AppContext.BaseDirectory;
        // 随包 FFmpeg 的标准位置（与 FfmpegMp4Writer.FindBundledFFmpeg 一致）
        var candidates = new[]
        {
            Path.Combine(appDir, "third_party", "ffmpeg", "bin", name),
            Path.Combine(appDir, "FFmpeg", name),
            Path.Combine(appDir, name)
        };
        foreach (var c in candidates) if (File.Exists(c)) return c;

        var path = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrEmpty(path)) return null;
        foreach (var dir in path.Split(Path.PathSeparator))
        {
            try
            {
                var candidate = Path.Combine(dir, name);
                if (File.Exists(candidate)) return candidate;
            }
            catch { /* 忽略无效路径 */ }
        }
        return null;
    }
}
