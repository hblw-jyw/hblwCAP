using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using QuickRecord.App.Localization;
using QuickRecord.Capture;
using QuickRecord.Encoder;

namespace QuickRecord.App.ViewModels;

/// <summary>
/// 主窗口视图模型：负责录制范围、音频开关、画质与主操作交互。
/// 当前阶段只实现 UI 交互与状态流转，不接入真实采集与编码（由 M1/M2 实现）。
/// </summary>
public sealed class MainViewModel : ViewModelBase
{
    private readonly LocalizationService _loc;
    private RecordState _state = RecordState.Idle;
    private string _scope = "Full";
    private bool _systemSound = true;
    private bool _microphone = true;
    private bool _mouseEffect = true;
    private string _resolution = "1080P";
    private string _fps = "30 FPS";
    private int _countdown = 3;
    private string _status = "";

    public MainViewModel(LocalizationService localization)
    {
        _loc = localization;
        _status = _loc["Idle"];
        StartCommand = new RelayCommand(OnStart, () => State == RecordState.Idle);
        StopCommand = new RelayCommand(Stop, () => State is RecordState.Recording or RecordState.Paused);
        ToggleLanguageCommand = new RelayCommand(() => _loc.ToggleLanguage());
        OpenSettingsCommand = new RelayCommand(() => OpenSettings?.Invoke());
        OpenHistoryCommand = new RelayCommand(() => OpenHistory?.Invoke());
        OpenFolderCommand = new RelayCommand(() => RecordingService.OpenFolder());
        OpenEditorCommand = new RelayCommand(() => OpenEditor?.Invoke());
        OpenLastCommand = new RelayCommand(() =>
        {
            if (LastRecording is null) return;
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(LastRecording.Path) { UseShellExecute = true }); }
            catch { /* 文件可能已被移动 */ }
        });
        EditLastCommand = new RelayCommand(() =>
        {
            if (LastRecording is null) return;
            OpenEditorForFile?.Invoke(LastRecording.Path);
        });
        DismissLastCommand = new RelayCommand(() => LastRecording = null);
    }

    public LocalizationService Loc => _loc;

    public RecordState State
    {
        get => _state;
        private set
        {
            SetProperty(ref _state, value);
            OnPropertyChanged(nameof(CanStart));
            OnPropertyChanged(nameof(CanStartRecording));
            OnPropertyChanged(nameof(MainButtonText));
            OnPropertyChanged(nameof(MainButtonIsStop));
            OnPropertyChanged(nameof(MainCommand));
        }
    }

    public bool CanStart => State == RecordState.Idle;
    public bool MainButtonIsStop => State is RecordState.Recording or RecordState.Paused;
    public string MainButtonText => MainButtonIsStop ? _loc["Stop"] : _loc["StartRecording"];

    /// <summary>主按钮根据状态在"开始录制"与"停止录制"间切换命令</summary>
    public ICommand MainCommand => MainButtonIsStop ? StopCommand : StartCommand;

    public string Scope
    {
        get => _scope;
        set => SetProperty(ref _scope, value);
    }

    public bool SystemSound
    {
        get => _systemSound;
        set => SetProperty(ref _systemSound, value);
    }

    public bool Microphone
    {
        get => _microphone;
        set => SetProperty(ref _microphone, value);
    }

    public bool MouseEffect
    {
        get => _mouseEffect;
        set => SetProperty(ref _mouseEffect, value);
    }

    public string[] Resolutions { get; } = { "720P", "1080P", "1440P" };
    public string[] FpsList { get; } = { "30 FPS", "60 FPS" };

    public string Resolution
    {
        get => _resolution;
        set => SetProperty(ref _resolution, value);
    }

    public string Fps
    {
        get => _fps;
        set => SetProperty(ref _fps, value);
    }

    public int Countdown
    {
        get => _countdown;
        private set => SetProperty(ref _countdown, value);
    }

    public string Status
    {
        get => _status;
        private set => SetProperty(ref _status, value);
    }

    private string _captureInfo = "WGC 未检测";
    public string CaptureInfo
    {
        get => _captureInfo;
        private set => SetProperty(ref _captureInfo, value);
    }

    private IReadOnlyList<CapabilityResult> _capabilities = Array.Empty<CapabilityResult>();
    public IReadOnlyList<CapabilityResult> Capabilities => _capabilities;

    // 各功能是否可用（用于灰掉控件）
    // 屏幕采集以 GDI 保底，任何 Windows 电脑都可用；WGC 硬件加速是扩展。
    public bool ScreenCaptureEnabled => IsEnabled("gdi");
    public bool SystemSoundEnabled => IsEnabled("audio-system");
    public bool MicrophoneEnabled => IsEnabled("audio-mic");
    public bool EncodingEnabled => IsEnabled("ffmpeg");
    // 按钮可点条件：能力支持且不在倒计时中（录制中可点=停止）
    public bool CanStartRecording => ScreenCaptureEnabled && State != RecordState.Countdown;

    // 灰掉原因（用于 ToolTip）
    public string ScreenCaptureReason => Reason("gdi");
    public string SystemSoundReason => Reason("audio-system");
    public string MicrophoneReason => Reason("audio-mic");
    public string EncodingReason => Reason("ffmpeg");

    private bool IsEnabled(string key)
    {
        var c = _capabilities.FirstOrDefault(x => x.Key == key);
        return c?.Enabled ?? false;
    }

    private string Reason(params string[] keys)
    {
        var reasons = keys.Select(k => _capabilities.FirstOrDefault(x => x.Key == k))
            .Where(c => c is { Enabled: false })
            .Select(c => $"{c!.DisplayName}：{c.Detail}");
        var text = string.Join("\n", reasons);
        return string.IsNullOrEmpty(text) ? "当前设备支持此功能" : text;
    }

    /// <summary>
    /// 设备能力探测：检测本机支持哪些功能，不支持的在 UI 上灰掉。
    /// 核心原则：普通 Windows 电脑必须能用核心录屏；高要求功能作为扩展。
    /// </summary>
    public void RunCaptureDiagnostics()
    {
        try
        {
            _capabilities = CapabilityDetector.DetectAll();
            var disabled = _capabilities.Where(c => !c.Enabled).ToList();
            CaptureInfo = disabled.Count == 0
                ? $"设备检查通过 · {_capabilities.Count} 项能力可用"
                : $"设备检查：{_capabilities.Count - disabled.Count}/{_capabilities.Count} 项可用 · {string.Join("、", disabled.Select(c => c.DisplayName))} 不可用（已在界面灰掉）";

            // 通知所有派生的能力属性刷新
            foreach (var name in new[]
            {
                nameof(ScreenCaptureEnabled), nameof(SystemSoundEnabled), nameof(MicrophoneEnabled),
                nameof(EncodingEnabled), nameof(CanStartRecording), nameof(ScreenCaptureReason),
                nameof(SystemSoundReason), nameof(MicrophoneReason), nameof(EncodingReason),
                nameof(Capabilities)
            }) OnPropertyChanged(name);
        }
        catch (Exception ex)
        {
            CaptureInfo = $"设备检查失败: {ex.Message}";
        }
    }

    public ICommand StartCommand { get; }
    public ICommand StopCommand { get; }
    public ICommand ToggleLanguageCommand { get; }
    public ICommand OpenSettingsCommand { get; }
    public ICommand OpenHistoryCommand { get; }
    public ICommand OpenFolderCommand { get; }
    public ICommand OpenEditorCommand { get; }

    // ---- 录制完成闭环 ----
    private RecordingResult? _lastRecording;
    public RecordingResult? LastRecording
    {
        get => _lastRecording;
        private set { SetProperty(ref _lastRecording, value); OnPropertyChanged(nameof(HasLastRecording)); }
    }
    public bool HasLastRecording => _lastRecording is not null;

    public ICommand OpenLastCommand { get; }
    public ICommand EditLastCommand { get; }
    public ICommand DismissLastCommand { get; }

    /// <summary>由窗口层注入：打开历史记录窗口</summary>
    public Action? OpenHistory { get; set; }
    /// <summary>由窗口层注入：打开视频剪辑窗口</summary>
    public Action? OpenEditor { get; set; }
    /// <summary>由窗口层注入：打开剪辑窗口并载入指定文件</summary>
    public Action<string>? OpenEditorForFile { get; set; }

    /// <summary>由窗口层注入，用于打开设置窗口，避免 ViewModel 依赖具体窗口类型。</summary>
    public Action? OpenSettings { get; set; }
    /// <summary>录制开始后由窗口层显示悬浮栏。</summary>
    public Action? OnRecordingStarted { get; set; }

    private IScreenCapture? _capture;
    private MjpegAviWriter? _aviWriter;
    private FfmpegMp4Writer? _ffmpegWriter;
    private string? _currentRecordingPath;
    private string _encoderName = "";
    public double CurrentFps { get; private set; }
    public int CapturedFrames { get; private set; }

    private async void OnStart()
    {
        State = RecordState.Countdown;
        for (var i = 3; i >= 1; i--)
        {
            Countdown = i;
            Status = $"{_loc["Countdown"]} {i}";
            await Task.Delay(1000);
        }

        // 启动真实采集（GDI 兼容路径，任何 Windows 电脑可用）
        try
        {
            var monitor = DisplayEnumerator.EnumerateMonitors().FirstOrDefault(m => m.IsPrimary);
            if (monitor is null) throw new InvalidOperationException("未找到可录制的显示器");

            // 按用户选择的录制范围构造目标
            CaptureTarget target = Scope switch
            {
                "Window" => DisplayEnumerator.EnumerateWindows().FirstOrDefault() ?? monitor,
                "Region" => new CaptureTarget
                {
                    Kind = CaptureTargetKind.Region,
                    Name = "自定义区域",
                    Handle = IntPtr.Zero,
                    Left = monitor.Left + monitor.Width / 10,
                    Top = monitor.Top + monitor.Height / 10,
                    Width = monitor.Width * 8 / 10,
                    Height = monitor.Height * 8 / 10
                },
                _ => monitor
            };
            _capture = ScreenCaptureFactory.Create();
            _capture.Initialize(target);

            // 编码器选择：优先随包 FFmpeg（H.264 MP4，效果好），
            // 缺失时回退纯 C# MJPEG AVI（始终可用，保证核心录屏不中断）。
            var ffmpeg = FfmpegMp4Writer.FindBundledFFmpeg();
            if (!string.IsNullOrEmpty(ffmpeg))
            {
                _currentRecordingPath = RecordingService.GeneratePath(Scope, "mp4");
                _ffmpegWriter = new FfmpegMp4Writer(ffmpeg, _currentRecordingPath, _capture.Width, _capture.Height, 30);
                _encoderName = "H.264 MP4 (FFmpeg)";
            }
            else
            {
                _currentRecordingPath = RecordingService.GeneratePath(Scope, "avi");
                _aviWriter = new MjpegAviWriter(_currentRecordingPath, _capture.Width, _capture.Height, 30);
                _encoderName = "MJPEG AVI (内置回退)";
            }

            _capture.FrameArrived += (_, frame) =>
            {
                CapturedFrames = frame.FrameNumber;
                CurrentFps = _capture.FramesPerSecond;
                try
                {
                    if (_ffmpegWriter is not null) _ffmpegWriter.WriteFrame(frame.Data);
                    else _aviWriter?.WriteFrame(frame.Data, frame.Width, frame.Height);
                }
                catch { /* 写帧失败不阻断采集，继续下一帧 */ }
            };
            _capture.Start();
            CaptureInfo = $"采集中 · {_capture.ImplementationName} · {_encoderName} · {Path.GetFileName(_currentRecordingPath)}";
        }
        catch (Exception ex)
        {
            CaptureInfo = $"采集启动失败: {ex.Message}";
            State = RecordState.Idle;
            Status = _loc["Idle"];
            return;
        }

        State = RecordState.Recording;
        Countdown = 0;
        Status = _loc["Recording"];
        OnRecordingStarted?.Invoke();
    }

    public void Pause()
    {
        if (State == RecordState.Recording) { State = RecordState.Paused; Status = _loc["Paused"]; }
        else if (State == RecordState.Paused) { State = RecordState.Recording; Status = _loc["Recording"]; }
    }

    public void Stop()
    {
        // 先停采集，避免停止后仍有帧写入编码器
        try { _capture?.Stop(); _capture?.Dispose(); }
        catch { /* 停止时忽略资源释放异常 */ }
        _capture = null;

        // 关键：必须关闭对应的编码器，否则 FFmpeg 进程不会写入 MP4 尾部的 moov 索引，
        // 文件会损坏打不开。AVI writer 同理需要回填索引。
        var savedPath = _currentRecordingPath;
        try
        {
            if (_ffmpegWriter is not null)
            {
                _ffmpegWriter.Dispose(); // 关闭 stdin，等待 ffmpeg 写完 moov
                _ffmpegWriter = null;
            }
            if (_aviWriter is not null)
            {
                _aviWriter.Dispose();    // 回填 AVI 索引
                _aviWriter = null;
            }
        }
        catch (Exception ex)
        {
            CaptureInfo = $"保存文件时出错: {ex.Message}";
        }

        State = RecordState.Idle;
        Status = _loc["Idle"];
        Countdown = 3;
        if (!string.IsNullOrEmpty(savedPath) && File.Exists(savedPath))
        {
            var size = new FileInfo(savedPath).Length;
            if (size > 0)
            {
                // 录制完成闭环：记录结果，UI 显示内联操作条（打开/剪辑/文件夹）
                LastRecording = new RecordingResult
                {
                    Path = savedPath,
                    FileName = Path.GetFileName(savedPath),
                    SizeText = $"{size / 1024 / 1024.0:F1} MB"
                };
                Status = "✓ 已保存";
            }
            else
            {
                Status = "保存失败";
                CaptureInfo = $"保存失败 · {Path.GetFileName(savedPath)} 为空";
            }
        }
        RunCaptureDiagnostics();
    }
}

/// <summary>录制完成结果，用于主界面内联操作条</summary>
public sealed class RecordingResult
{
    public required string Path { get; init; }
    public required string FileName { get; init; }
    public required string SizeText { get; init; }
}

public enum RecordState { Idle, Countdown, Recording, Paused }

public sealed class RelayCommand : ICommand
{
    private readonly Action _execute;
    private readonly Func<bool>? _canExecute;

    public RelayCommand(Action execute, Func<bool>? canExecute = null)
    {
        _execute = execute;
        _canExecute = canExecute;
    }

    public event EventHandler? CanExecuteChanged;

    public bool CanExecute(object? parameter) => _canExecute?.Invoke() ?? true;

    public void Execute(object? parameter) => _execute();

    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}
