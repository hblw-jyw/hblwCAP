using System.Runtime.InteropServices;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;

namespace QuickRecord.Capture.Interop;

/// <summary>
/// D3D11 设备创建与 WinRT 接口桥接。
/// WGC 需要一个 IDirect3DDevice（WinRT 接口），而原生 D3D11CreateDevice 返回的是
/// ID3D11Device（COM 接口），需要通过 QueryInterface 拿到 WinRT 投影可识别的接口。
/// </summary>
internal static class Direct3D11Helper
{
    private const int D3D11_CREATE_DEVICE_BGRA_SUPPORT = 0x40;
    private const uint D3D11_SDK_VERSION = 7;

    private enum D3D_DRIVER_TYPE { HARDWARE = 0, SOFTWARE = 1 }
    private enum D3D_FEATURE_LEVEL { LEVEL_11_0 = 0xB00 }

    [DllImport("d3d11.dll", EntryPoint = "D3D11CreateDevice")]
    private static extern int D3D11CreateDevice(
        IntPtr adapter,
        D3D_DRIVER_TYPE driverType,
        IntPtr software,
        uint flags,
        IntPtr featureLevels,
        uint numFeatureLevels,
        uint sdkVersion,
        out IntPtr device,
        out int featureLevel,
        out IntPtr immediateContext);

    /// <summary>
    /// 创建原生 D3D11 设备并返回其 IUnknown 指针。
    /// 调用方负责通过 WinRT 投影包装为 IDirect3DDevice。
    /// </summary>
    public static IntPtr CreateNativeDevice(out IntPtr immediateContext)
    {
        // 优先硬件设备（BGRA_SUPPORT 是 WGC 的硬性要求）。
        // 无 GPU / 远程桌面环境会返回 E_INVALIDARG 或驱动缺失，逐级回退以便验证流程。
        var attempts = new (D3D_DRIVER_TYPE type, uint flags)[]
        {
            (D3D_DRIVER_TYPE.HARDWARE, D3D11_CREATE_DEVICE_BGRA_SUPPORT),
            (D3D_DRIVER_TYPE.SOFTWARE, D3D11_CREATE_DEVICE_BGRA_SUPPORT),
            (D3D_DRIVER_TYPE.SOFTWARE, 0) // 仅用于无 DXGI 组件环境验证采集流程，无法用于真实 WGC 编码
        };

        int hr = -1;
        IntPtr device = IntPtr.Zero;
        immediateContext = IntPtr.Zero;
        foreach (var (type, flags) in attempts)
        {
            hr = D3D11CreateDevice(
                IntPtr.Zero, type, IntPtr.Zero, flags,
                IntPtr.Zero, 0, D3D11_SDK_VERSION,
                out device, out _, out immediateContext);
            if (hr >= 0) break;
        }

        if (hr < 0)
            throw new InvalidOperationException($"D3D11CreateDevice 失败，HRESULT=0x{hr:X8}");

        return device;
    }

    /// <summary>
    /// 探测硬件 D3D11 设备（带 BGRA_SUPPORT）是否可创建。
    /// WGC 采集依赖此能力；远程桌面/无 GPU 环境会失败。
    /// 探测只创建并立即释放设备，不持有资源。
    /// </summary>
    public static (bool ok, string detail) ProbeHardwareDevice()
    {
        var hr = D3D11CreateDevice(
            IntPtr.Zero, D3D_DRIVER_TYPE.HARDWARE, IntPtr.Zero,
            D3D11_CREATE_DEVICE_BGRA_SUPPORT,
            IntPtr.Zero, 0, D3D11_SDK_VERSION,
            out var device, out var level, out var ctx);
        if (hr < 0)
            return (false, $"硬件 D3D11 设备创建失败 (0x{hr:X8})，可能是远程会话、无 GPU 或驱动不支持");

        if (device != IntPtr.Zero) Marshal.Release(device);
        if (ctx != IntPtr.Zero) Marshal.Release(ctx);
        return (true, $"硬件 D3D11 可用 (Feature Level 0x{level:X})");
    }

    /// <summary>探测软件 WARP 设备（不带 BGRA）是否可创建，用于判断基础图形能力。</summary>
    public static (bool ok, string detail) ProbeSoftwareDevice()
    {
        var hr = D3D11CreateDevice(
            IntPtr.Zero, D3D_DRIVER_TYPE.SOFTWARE, IntPtr.Zero, 0,
            IntPtr.Zero, 0, D3D11_SDK_VERSION,
            out var device, out _, out var ctx);
        if (hr < 0) return (false, $"软件 WARP 设备创建失败 (0x{hr:X8})");

        if (device != IntPtr.Zero) Marshal.Release(device);
        if (ctx != IntPtr.Zero) Marshal.Release(ctx);
        return (true, "软件 WARP 设备可用");
    }

    // IDXGIDevice 的 IID
    private static readonly Guid IdxgiDeviceIid = new("54EC77FA-1377-44E6-8C32-88FD5DF44C03");

    [DllImport("d3d11.dll", EntryPoint = "CreateDirect3D11DeviceFromDXGIDevice")]
    private static extern uint CreateDirect3D11DeviceFromDXGIDevice(IntPtr dxgiDevice, out IntPtr graphicsDevice);

    /// <summary>
    /// 从原生 D3D11 设备指针获取 WinRT IDirect3DDevice 投影对象。
    /// 正确路径：D3D11Device -> QueryInterface(IDXGIDevice) -> CreateDirect3D11DeviceFromDXGIDevice
    /// -> MarshalInterface&lt;IDirect3DDevice&gt;.FromAbi。
    /// 不能直接用 QueryInterface(IDirect3DDevice IID)，那不是 D3D11 设备实现的接口。
    /// </summary>
    public static IDirect3DDevice CreateWinRtDevice(IntPtr nativeDevice)
    {
        var hr = Marshal.QueryInterface(nativeDevice, in IdxgiDeviceIid, out var dxgiDevice);
        if (hr < 0) throw new InvalidOperationException($"QueryInterface(IDXGIDevice) 失败: 0x{hr:X8}");

        try
        {
            var result = CreateDirect3D11DeviceFromDXGIDevice(dxgiDevice, out var pUnknown);
            if (result != 0)
                throw new InvalidOperationException($"CreateDirect3D11DeviceFromDXGIDevice 失败: 0x{result:X8}");
            try
            {
                // 标准做法：MarshalInterface<IDirect3DDevice>.FromAbi(pUnknown)（需 C#/WinRT runtime）。
                // 当前 SDK 投影模式下该 helper 未公开，退回到 COM 对象查询。
                var obj = Marshal.GetObjectForIUnknown(pUnknown);
                if (obj is IDirect3DDevice device) return device;
                throw new PlatformNotSupportedException(
                    "无法将 DXGI 设备包装为 WinRT IDirect3DDevice。" +
                    "若处于远程桌面会话（如 Todesk/RDP），硬件 D3D11 设备创建可能被系统拒绝；" +
                    "请在物理机本地会话下运行采集。");
            }
            finally { Marshal.Release(pUnknown); }
        }
        finally { Marshal.Release(dxgiDevice); }
    }
}
