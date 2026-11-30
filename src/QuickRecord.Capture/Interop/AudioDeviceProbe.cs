using System.Runtime.InteropServices;

namespace QuickRecord.Capture.Interop;

/// <summary>
/// 音频设备探测：基于 Win32 waveOut/waveIn API，轻量无依赖。
/// 仅用于能力检测（判断有没有可用设备），不用于实际采集——
/// 实际采集由 WASAPI 实现（见架构文档）。
/// </summary>
public static class AudioDeviceProbe
{
    [DllImport("winmm.dll")]
    private static extern uint waveOutGetNumDevs();

    [DllImport("winmm.dll")]
    private static extern uint waveInGetNumDevs();

    public static (int count, string detail) EnumerateOutputDevices()
    {
        var count = (int)waveOutGetNumDevs();
        return (count, count == 0 ? "未检测到系统输出设备（播放设备）" : "");
    }

    public static (int count, string detail) EnumerateInputDevices()
    {
        var count = (int)waveInGetNumDevs();
        return (count, count == 0 ? "未检测到麦克风或输入设备" : "");
    }
}
